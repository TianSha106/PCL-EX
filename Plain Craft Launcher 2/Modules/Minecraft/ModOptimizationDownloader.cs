using System.IO;
using System.Text.Json.Nodes;
using PCL.Network;

namespace PCL;

/// <summary>
///     按 Minecraft 版本与加载器，从 Modrinth 下载对应的优化及辅助模组。
/// </summary>
public static class ModOptimizationDownloader
{
    /// <summary>
    ///     解析并下载适配该版本与加载器的优化及辅助模组。
    /// </summary>
    /// <param name="mcVersion">Minecraft 版本号，例如 1.20.1。</param>
    /// <param name="loaderName">加载器名称，例如 Forge、NeoForge、Fabric。</param>
    /// <param name="modsFolder">目标 mods 文件夹路径。</param>
    /// <returns>成功下载（或已存在）的模组数量。</returns>
    public static int ResolveAndDownload(string? mcVersion, string? loaderName, string modsFolder)
    {
        if (string.IsNullOrWhiteSpace(mcVersion) || string.IsNullOrWhiteSpace(loaderName))
            return 0;

        // 通用模组对所有加载器生效，因此分组里始终带上 Common
        ModLoaderGroup group;
        string[] loaderFacets;
        switch (loaderName)
        {
            case "Forge":
                group = ModLoaderGroup.Common | ModLoaderGroup.Forge;
                loaderFacets = new[] { "forge" };
                break;
            case "NeoForge":
                group = ModLoaderGroup.Common | ModLoaderGroup.NeoForge;
                loaderFacets = new[] { "neoforge", "forge" };
                break;
            case "Fabric":
                group = ModLoaderGroup.Common | ModLoaderGroup.Fabric;
                loaderFacets = new[] { "fabric" };
                break;
            case "Quilt":
                // Quilt 兼容 Fabric 模组
                group = ModLoaderGroup.Common | ModLoaderGroup.Fabric;
                loaderFacets = new[] { "fabric", "quilt" };
                break;
            case "LegacyFabric":
                // LegacyFabric 仅尝试通用模组
                group = ModLoaderGroup.Common;
                loaderFacets = new[] { "fabric", "legacy-fabric" };
                break;
            default:
                // Cleanroom、LabyMod、OptiFine、LiteLoader 等不处理
                return 0;
        }

        var count = 0;
        try
        {
            Directory.CreateDirectory(modsFolder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[OptimizationMods] 创建 mods 文件夹失败：{modsFolder}", ModBase.LogLevel.Debug);
            return 0;
        }

        foreach (var entry in ModOptimizationList.Mods)
        {
            if ((entry.Group & group) == 0)
                continue;

            var slug = loaderName == "NeoForge" && !string.IsNullOrWhiteSpace(entry.NeoForgeSlug)
                ? entry.NeoForgeSlug
                : entry.Slug;

            try
            {
                if (TryDownloadOne(slug, mcVersion, loaderFacets, modsFolder))
                {
                    count += 1;
                    ModBase.Log($"[OptimizationMods] 已获取优化模组：{entry.DisplayName}（{slug}）");
                }
                else
                {
                    ModBase.Log($"[OptimizationMods] 跳过无适配版本的模组：{entry.DisplayName}（{slug}）");
                }
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, $"[OptimizationMods] 下载优化模组失败：{entry.DisplayName}（{slug}）",
                    ModBase.LogLevel.Debug);
            }

            // 版本相关的前置模组（例如「附魔描述」需要 Bookshelf / Prickle）
            if (entry.Dependencies is null)
                continue;
            foreach (var dependency in entry.Dependencies)
            {
                if (!dependency.AppliesTo(mcVersion))
                    continue;
                try
                {
                    if (TryDownloadOne(dependency.Slug, mcVersion, loaderFacets, modsFolder))
                    {
                        count += 1;
                        ModBase.Log($"[OptimizationMods] 已获取前置模组：{dependency.DisplayName}（{dependency.Slug}）");
                    }
                    else
                    {
                        ModBase.Log($"[OptimizationMods] 跳过无适配版本的前置模组：{dependency.DisplayName}（{dependency.Slug}）");
                    }
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, $"[OptimizationMods] 下载前置模组失败：{dependency.DisplayName}（{dependency.Slug}）",
                        ModBase.LogLevel.Debug);
                }
            }
        }

        return count;
    }

    private static readonly string[] ModrinthBases =
    {
        "https://mod.mcimirror.top/modrinth", // 国内镜像优先
        "https://api.modrinth.com" // 官方源兜底
    };

    private static readonly string[] ModrinthFileBases =
    {
        "https://mod.mcimirror.top/modrinth", // 镜像可代理 cdn.modrinth.com 资源
        "" // 原始地址
    };

    /// <summary>
    ///     依次尝试镜像与官方源拉取模组版本列表。
    /// </summary>
    private static JsonArray? RequestVersions(string slug, string mcVersion, string loaderParam)
    {
        foreach (var baseUrl in ModrinthBases)
        {
            var url = $"{baseUrl}/v2/project/{slug}/version?game_versions=[\"{mcVersion}\"]&loaders=[{loaderParam}]";
            try
            {
                var body = Requester.FetchString(url, new RequestParam
                {
                    Timeout = 15000,
                    Retries = 2,
                    UseBrowserUserAgent = true
                });
                if (ModBase.GetJson(body) is JsonArray array)
                    return array;
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, $"[OptimizationMods] 获取模组版本失败，尝试下一个源：{url}", ModBase.LogLevel.Debug);
            }
        }

        return null;
    }

    private static bool TryDownloadOne(string slug, string mcVersion, string[] loaderFacets, string modsFolder)
    {
        var loaderParam = string.Join(",", loaderFacets.Select(facet => $"\"{facet}\""));
        var versions = RequestVersions(slug, mcVersion, loaderParam);
        if (versions is null || versions.Count == 0)
            return false;

        foreach (var versionNode in versions)
        {
            if (versionNode is not JsonObject version)
                continue;
            if (version["files"] is not JsonArray files || files.Count == 0)
                continue;

            JsonObject? chosen = null;
            foreach (var fileNode in files)
            {
                if (fileNode is not JsonObject file)
                    continue;
                if (file["primary"] is JsonValue primary && primary.TryGetValue<bool>(out var isPrimary) && isPrimary)
                {
                    chosen = file;
                    break;
                }
            }

            chosen ??= files.OfType<JsonObject>().FirstOrDefault();
            if (chosen is null)
                continue;

            var fileUrl = chosen["url"]?.ToString();
            var fileName = chosen["filename"]?.ToString();
            if (string.IsNullOrWhiteSpace(fileUrl))
                continue;
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = Path.GetFileName(new Uri(fileUrl).AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = slug + ".jar";

            var target = Path.Combine(modsFolder, fileName);
            if (File.Exists(target))
                return true;

            foreach (var fileBase in ModrinthFileBases)
            {
                var downloadUrl = string.IsNullOrEmpty(fileBase)
                    ? fileUrl
                    : fileBase + new Uri(fileUrl).AbsolutePath + new Uri(fileUrl).Query;
                try
                {
                    ModNet.NetDownloadByClient(downloadUrl, target, true).GetAwaiter().GetResult();
                    if (File.Exists(target))
                        return true;
                }
                catch (Exception ex)
                {
                    ModBase.Log(ex, $"[OptimizationMods] 下载模组文件失败，尝试下一个源：{downloadUrl}",
                        ModBase.LogLevel.Debug);
                    try
                    {
                        if (File.Exists(target))
                            File.Delete(target);
                    }
                    catch
                    {
                        // 忽略清理失败
                    }
                }
            }
        }

        return false;
    }
}
