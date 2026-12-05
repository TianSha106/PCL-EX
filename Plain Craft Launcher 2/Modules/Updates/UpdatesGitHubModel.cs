using System.IO;
using System.IO.Compression;
using System.Text.Json.Nodes;
using PCL.Core.App.Localization;
using PCL.Core.Utils;
using PCL.Network;

namespace PCL;

/// <summary>
///     GitHub Releases 更新源。
///     直接读取仓库的 Release 列表判断是否有新版本，不再依赖仓库里并不存在的 apiv2/*.json 静态文件，
///     因此也不会再因为静态文件 404 / raw.githubusercontent 无法访问而误报「无法获取最新版本信息」。
/// </summary>
public class UpdatesGitHubModel : IUpdateSource
{
    private readonly string _owner;
    private readonly string _repo;

    private List<GitHubRelease>? _releases;

    public UpdatesGitHubModel(string owner, string repo, string name = "GitHub Releases")
    {
        _owner = owner;
        _repo = repo;
        SourceName = name;
    }

    public string SourceName { get; set; }

    public bool IsAvailable()
    {
        return !string.IsNullOrWhiteSpace(_owner) && !string.IsNullOrWhiteSpace(_repo);
    }

    public bool RefreshCache()
    {
        var url = $"https://api.github.com/repos/{_owner}/{_repo}/releases?per_page=100";
        var body = Requester.FetchString(url, new RequestParam
        {
            Accept = "application/vnd.github+json",
            Timeout = 20000,
            Retries = 2,
            UseBrowserUserAgent = true
        });

        if (ModBase.GetJson(body) is not JsonArray array)
            throw new Exception("无法解析 GitHub Release 列表");

        var releases = new List<GitHubRelease>();
        foreach (var item in array)
        {
            if (item is not JsonObject obj) continue;
            if (obj["draft"]?.GetValue<bool>() == true) continue;
            var tag = (obj["tag_name"]?.GetValue<string>() ?? "").Trim();
            if (string.IsNullOrWhiteSpace(tag)) continue;
            var versionText = tag.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? tag[1..] : tag;
            if (!SemVer.TryParse(versionText, out var version) || version is null)
            {
                ModBase.Log($"[Update] 跳过无法解析版本号的 Release：{tag}");
                continue;
            }

            var release = new GitHubRelease
            {
                Tag = tag,
                Version = version,
                Name = obj["name"]?.GetValue<string>() ?? tag,
                Changelog = obj["body"]?.GetValue<string>() ?? "",
                PreRelease = obj["prerelease"]?.GetValue<bool>() == true
            };
            if (obj["assets"] is JsonArray assets)
                foreach (var assetNode in assets)
                {
                    if (assetNode is not JsonObject assetObj) continue;
                    var assetName = assetObj["name"]?.GetValue<string>();
                    var assetUrl = assetObj["browser_download_url"]?.GetValue<string>();
                    if (string.IsNullOrWhiteSpace(assetName) || string.IsNullOrWhiteSpace(assetUrl)) continue;
                    release.Assets.Add(new GitHubAsset
                    {
                        Name = assetName,
                        Url = assetUrl,
                        Size = assetObj["size"]?.GetValue<long>() ?? 0,
                        Sha256 = ParseDigest(assetObj["digest"]?.GetValue<string>())
                    });
                }

            releases.Add(release);
        }

        _releases = releases.OrderByDescending(release => release.Version).ToList();
        ModBase.Log($"[Update] GitHub Releases 共获取到 {_releases.Count} 个可用版本");
        return true;
    }

    public VersionDataModel GetLatestVersion(UpdateChannel channel, UpdateArch arch)
    {
        var release = GetLatestRelease(channel);
        if (release is null)
            // 仓库里还没有任何 Release 时，视为「当前已是最新」，避免抛出异常被上层当成网络错误
            return new VersionDataModel
            {
                VersionName = ModBase.versionBaseName,
                VersionCode = ModBase.versionCode,
                Source = SourceName,
                Changelog = "",
                Sha256 = ""
            };

        var asset = PickAsset(release, arch);
        return new VersionDataModel
        {
            VersionName = release.Version.ToString(),
            // GitHub Release 本身没有版本代码，这里用 Release 的发布时间当做序号，仅用于展示
            VersionCode = 0,
            Source = SourceName,
            Changelog = release.Changelog,
            Sha256 = asset?.Sha256 ?? ""
        };
    }

    public bool IsLatest(UpdateChannel channel, UpdateArch arch, SemVer currentVersion, int currentVersionCode)
    {
        var release = GetLatestRelease(channel);
        // 没有 Release 时不应该提示「有新版本」，更不应该报错
        return release is null || currentVersion >= release.Version;
    }

    public VersionAnnouncementDataModel GetAnnouncementList()
    {
        // GitHub Releases 没有公告数据，返回空列表即可
        return new VersionAnnouncementDataModel { Content = new List<VersionAnnouncementContentModel>() };
    }

    public List<ModLoader.LoaderBase> GetDownloadLoader(UpdateChannel channel, UpdateArch arch, string output)
    {
        var release = GetLatestRelease(channel) ?? throw new Exception(Lang.Text("Update.Error.UnableToGetUpdate"));
        var asset = PickAsset(release, arch) ?? throw new Exception(Lang.Text("Update.Error.FileNotFound"));

        var loaders = new List<ModLoader.LoaderBase>();
        loaders.Add(new ModLoader.LoaderTask<int, int>(Lang.Text("Update.Task.DownloadFile"), _ =>
        {
            var localFile = DownloadAsset(asset);
            if (localFile.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var fs = new FileStream(localFile, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var zip = new ZipArchive(fs);
                var entry = zip.Entries.FirstOrDefault(x => x.Name.Contains("PCL EX.exe"))
                            ?? zip.Entries.FirstOrDefault(x => x.Name.Contains("Plain Craft Launcher"))
                            ?? zip.Entries.FirstOrDefault(x => x.Name.Contains("Launcher"))
                            ?? zip.Entries.FirstOrDefault(x =>
                                x.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                    throw new Exception(Lang.Text("Update.Error.FileNotFound"));
                entry.ExtractToFile(output, true);
            }
            else
            {
                var outputDir = Path.GetDirectoryName(output);
                if (!string.IsNullOrWhiteSpace(outputDir))
                    Directory.CreateDirectory(outputDir);
                File.Copy(localFile, output, true);
            }
        }));
        return loaders;
    }

    private GitHubRelease? GetLatestRelease(UpdateChannel channel)
    {
        if (_releases is null)
            RefreshCache();
        if (_releases is null || _releases.Count == 0)
            return null;
        // beta 通道接收 Pre-release，正式通道只接收正式版
        return channel == UpdateChannel.beta
            ? _releases[0]
            : _releases.FirstOrDefault(release => !release.PreRelease);
    }

    private static GitHubAsset? PickAsset(GitHubRelease release, UpdateArch arch)
    {
        var candidates = release.Assets
            .Where(asset => asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                            asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (candidates.Count == 0)
            candidates = release.Assets;

        var isArm = arch == UpdateArch.arm64;
        var archMatched = candidates
            .Where(asset => isArm
                ? asset.Name.Contains("arm64", StringComparison.OrdinalIgnoreCase)
                : !asset.Name.Contains("arm64", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var pool = archMatched.Count > 0 ? archMatched : candidates;

        // 优先单文件 exe，其次是压缩包
        return pool.FirstOrDefault(asset => asset.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
               ?? pool.FirstOrDefault()
               ?? release.Assets.FirstOrDefault();
    }

    private static string ParseDigest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest))
            return "";
        // GitHub 的 digest 形如 "sha256:0123abcd..."
        const string prefix = "sha256:";
        return digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? digest[prefix.Length..].Trim()
            : digest.Trim();
    }

    private static string DownloadAsset(GitHubAsset asset)
    {
        var dir = Path.Combine(ModBase.pathTemp, "Cache", "Update", "GitHub");
        Directory.CreateDirectory(dir);
        var safeName = string.Join("_", asset.Name.Split(Path.GetInvalidFileNameChars()));
        var localFile = Path.Combine(dir, safeName);
        if (File.Exists(localFile) && (asset.Size <= 0 || new FileInfo(localFile).Length == asset.Size))
            return localFile;

        ModBase.Log($"[Update] 正在从 GitHub 下载更新文件：{asset.Name}");
        if (File.Exists(localFile))
            File.Delete(localFile);
        ModNet.NetDownloadByClient(asset.Url, localFile, true).GetAwaiter().GetResult();
        if (!File.Exists(localFile))
            throw new Exception(Lang.Text("Update.Error.FileNotFound"));
        return localFile;
    }

    private sealed class GitHubRelease
    {
        public List<GitHubAsset> Assets { get; } = new();
        public string Changelog { get; init; }
        public string Name { get; init; }
        public bool PreRelease { get; init; }
        public string Tag { get; init; }
        public SemVer Version { get; init; }
    }

    private sealed class GitHubAsset
    {
        public string Name { get; init; }
        public string Sha256 { get; init; }
        public long Size { get; init; }
        public string Url { get; init; }
    }
}
