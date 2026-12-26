using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft;

namespace PCL;

/// <summary>一个由 PCL EX 开服功能管理的服务端实例，保存在 PCL\Servers\&lt;文件夹&gt;\server.json。</summary>
public class ServerInstance
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    /// <summary>Vanilla / Paper / Purpur / Folia / Fabric / Forge / NeoForge</summary>
    public string Type { get; set; } = ModServerHost.TypeVanilla;
    public string Folder { get; set; } = "";
    public string ServerJar { get; set; } = "server.jar";
    public int MemoryMB { get; set; } = 2048;
    public int Port { get; set; } = 25565;
    public int MaxPlayers { get; set; } = 20;
    public bool OnlineMode { get; set; }
    public bool Pvp { get; set; } = true;
    public string Difficulty { get; set; } = "easy";
    public string Motd { get; set; } = "A Minecraft Server";
    public string LevelName { get; set; } = "world";
}

/// <summary>
///     开服（本地服务端托管）：创建/下载/启动服务端核心所需的全部逻辑。
///     数据目录：%exe%\PCL\Servers\&lt;文件夹&gt;\，每个服务器一个 server.json。
/// </summary>
public static class ModServerHost
{
    public const string TypeVanilla = "Vanilla";
    public const string TypePaper = "Paper";
    public const string TypePurpur = "Purpur";
    public const string TypeFolia = "Folia";
    public const string TypeFabric = "Fabric";
    public const string TypeForge = "Forge";
    public const string TypeNeoForge = "NeoForge";

    public static readonly (string Id, string Name)[] TypeList =
    {
        (TypeVanilla, "原版"), (TypePaper, "Paper"), (TypePurpur, "Purpur"), (TypeFolia, "Folia"),
        (TypeFabric, "Fabric"), (TypeForge, "Forge"), (TypeNeoForge, "NeoForge")
    };

    public static string BaseDir => Path.Combine(ModBase.exePath, "PCL", "Servers");

    private static readonly HttpClient http = CreateHttp();

    private static readonly JsonSerializerOptions jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static HttpClient CreateHttp()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "PCL-EX-ServerHost/1.0 (https://tiansha106.github.io/PCL-EX/)");
        return client;
    }

    public static bool IsModLoader(string type) => type is TypeFabric or TypeForge or TypeNeoForge;

    public static string TypeName(string type)
    {
        foreach (var (id, name) in TypeList)
            if (id == type)
                return name;
        return type;
    }

    // ---------------- 存储 ----------------

    public static List<ServerInstance> LoadAll()
    {
        var list = new List<ServerInstance>();
        try
        {
            if (!Directory.Exists(BaseDir)) return list;
            foreach (var dir in Directory.GetDirectories(BaseDir))
            {
                var file = Path.Combine(dir, "server.json");
                if (!File.Exists(file)) continue;
                try
                {
                    var item = JsonSerializer.Deserialize<ServerInstance>(File.ReadAllText(file, Encoding.UTF8), jsonOptions);
                    if (item is null) continue;
                    if (string.IsNullOrEmpty(item.Folder)) item.Folder = Path.GetFileName(dir);
                    list.Add(item);
                }
                catch
                {
                    // 忽略损坏的配置
                }
            }
        }
        catch
        {
            // ignore
        }
        return list.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string GetDir(ServerInstance s) => Path.Combine(BaseDir, s.Folder);

    // ---------------- 与下载页的联动 ----------------

    /// <summary>从开服器进入下载页时联动的服务器文件夹；为空表示未联动（走普通的下载对话框）。</summary>
    public static string DownloadLinkFolder;

    /// <summary>获取当前联动的服务器；服务器已被删除时清空联动并返回 null。</summary>
    public static ServerInstance GetDownloadLinkServer()
    {
        var folder = DownloadLinkFolder;
        if (string.IsNullOrEmpty(folder)) return null;
        var server = LoadAll().FirstOrDefault(s => string.Equals(s.Folder, folder, StringComparison.OrdinalIgnoreCase));
        if (server is null) DownloadLinkFolder = null;
        return server;
    }

    /// <summary>该服务端类型对应的资源类别：插件服 → 插件，模组服 → 模组，原版 → 无。</summary>
    public static ModComp.CompType? GetCompType(string type)
    {
        if (IsModLoader(type)) return ModComp.CompType.Mod;
        if (type is TypePaper or TypePurpur or TypeFolia) return ModComp.CompType.Plugin;
        return null;
    }

    /// <summary>该服务端类型在下载页中对应的加载器筛选值。</summary>
    public static ModComp.CompLoaderType GetCompLoader(string type)
    {
        return type switch
        {
            TypePaper => ModComp.CompLoaderType.Paper,
            TypePurpur => ModComp.CompLoaderType.Purpur,
            TypeFolia => ModComp.CompLoaderType.Folia,
            TypeNeoForge => ModComp.CompLoaderType.NeoForge,
            TypeForge => ModComp.CompLoaderType.Forge,
            _ => ModComp.CompLoaderType.Fabric
        };
    }

    /// <summary>服务端的模组（mods）或插件（plugins）文件夹，不存在时自动创建。</summary>
    public static string GetModsFolder(ServerInstance s)
    {
        var dir = Path.Combine(GetDir(s), IsModLoader(s.Type) ? "mods" : "plugins");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void Save(ServerInstance s)
    {
        var dir = GetDir(s);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "server.json"), JsonSerializer.Serialize(s, jsonOptions), Encoding.UTF8);
    }

    public static string MakeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (var c in name) sb.Append(invalid.Contains(c) ? '_' : c);
        var baseName = sb.ToString().Trim().TrimEnd('.');
        if (baseName.Length == 0) baseName = "server";
        var result = baseName;
        var i = 2;
        while (Directory.Exists(Path.Combine(BaseDir, result))) result = baseName + "-" + i++;
        return result;
    }

    // ---------------- 创建 ----------------

    public static async Task<ServerInstance> CreateAsync(string name, string version, string type, Action<string> report)
    {
        name = name.Trim();
        version = version.Trim();
        if (name.Length == 0) throw new Exception(Lang.Text("Server.Host.Create.Msg.NeedName"));
        if (version.Length == 0) throw new Exception("请选择游戏版本。");
        if (TypeList.All(t => t.Id != type)) throw new Exception("不支持的服务端类型：" + type);
        Directory.CreateDirectory(BaseDir);
        var instance = new ServerInstance
        {
            Name = name, Version = version, Type = type, Folder = MakeFolderName(name)
        };
        var dir = GetDir(instance);
        Directory.CreateDirectory(dir);
        try
        {
            await DownloadServerAsync(instance, report);
            File.WriteAllText(Path.Combine(dir, "eula.txt"), "#By changing the setting below to TRUE you are indicating your agreement to our EULA (https://aka.ms/MinecraftEULA).\neula=true\n", new UTF8Encoding(false));
            WriteProperties(instance);
            Save(instance);
            return instance;
        }
        catch
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
            throw;
        }
    }

    public static async Task<List<string>> GetMinecraftVersionsAsync()
    {
        var manifest = JsonNode.Parse(await http.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"));
        var versions = manifest?["versions"]?.AsArray();
        var list = new List<string>();
        if (versions is null) return list;
        foreach (var v in versions)
        {
            if (v?["type"]?.GetValue<string>() != "release") continue;
            var id = v["id"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(id)) list.Add(id);
        }
        return list;
    }

    private static async Task DownloadAsync(string url, string path, Action<string> report = null)
    {
        report?.Invoke("正在下载 " + Path.GetFileName(path) + " …");
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        await using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await resp.Content.CopyToAsync(fs);
    }

    public static async Task DownloadServerAsync(ServerInstance s, Action<string> report)
    {
        var dir = GetDir(s);
        Directory.CreateDirectory(dir);
        var version = s.Version;
        switch (s.Type)
        {
            case TypeVanilla:
                report?.Invoke($"正在获取原版 {version} 服务端…");
                await DownloadVanillaAsync(version, dir, report);
                s.ServerJar = "server.jar";
                break;
            case TypePaper:
            case TypeFolia:
                report?.Invoke($"正在获取 {s.Type} {version} 服务端…");
                await DownloadPaperAsync(s.Type.ToLowerInvariant(), version, dir, report);
                s.ServerJar = "server.jar";
                break;
            case TypePurpur:
                report?.Invoke($"正在获取 Purpur {version} 服务端…");
                await DownloadAsync($"https://api.purpurmc.org/v2/purpur/{version}/latest/download", Path.Combine(dir, "server.jar"), report);
                s.ServerJar = "server.jar";
                break;
            case TypeFabric:
                report?.Invoke("正在获取 Fabric 服务端加载器…");
                await DownloadFabricAsync(version, dir, report);
                s.ServerJar = "fabric-server-launch.jar";
                break;
            case TypeForge:
                await InstallMavenServerAsync(version, dir, false, report);
                break;
            case TypeNeoForge:
                await InstallMavenServerAsync(version, dir, true, report);
                break;
            default:
                throw new Exception("不支持的服务端类型：" + s.Type);
        }
    }

    private static async Task DownloadVanillaAsync(string version, string dir, Action<string> report)
    {
        var manifest = JsonNode.Parse(await http.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"));
        var versions = manifest?["versions"]?.AsArray();
        JsonNode entry = null;
        if (versions is not null)
            foreach (var v in versions)
                if (v?["id"]?.GetValue<string>() == version)
                {
                    entry = v;
                    break;
                }
        if (entry is null) throw new Exception($"Mojang 版本清单中没有 {version}。");
        var detail = JsonNode.Parse(await http.GetStringAsync(entry["url"].GetValue<string>()));
        var serverUrl = detail?["downloads"]?["server"]?["url"]?.GetValue<string>();
        if (string.IsNullOrEmpty(serverUrl)) throw new Exception($"{version} 没有原版服务端下载（版本可能太旧）。");
        await DownloadAsync(serverUrl, Path.Combine(dir, "server.jar"), report);
    }

    private static async Task DownloadPaperAsync(string project, string version, string dir, Action<string> report)
    {
        string text;
        try
        {
            text = await http.GetStringAsync($"https://fill.papermc.io/v3/projects/{project}/versions/{version}/builds");
        }
        catch (Exception ex)
        {
            throw new Exception($"{project} 没有 {version} 的可用服务端（{ex.Message}）。");
        }
        var arr = JsonNode.Parse(text)?.AsArray();
        if (arr is null || arr.Count == 0) throw new Exception($"{project} 没有 {version} 的可用服务端。");
        var url = arr[0]?["downloads"]?["server:default"]?["url"]?.GetValue<string>();
        if (string.IsNullOrEmpty(url)) throw new Exception($"{project} {version} 的下载地址为空。");
        await DownloadAsync(url, Path.Combine(dir, "server.jar"), report);
    }

    private static async Task DownloadFabricAsync(string version, string dir, Action<string> report)
    {
        var arr = JsonNode.Parse(await http.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{version}"))?.AsArray();
        if (arr is null || arr.Count == 0) throw new Exception($"Fabric 不支持 {version}。");
        string loader = null;
        foreach (var v in arr)
            if (v?["loader"]?["stable"]?.GetValue<bool>() == true)
            {
                loader = v?["loader"]?["version"]?.GetValue<string>();
                break;
            }
        loader ??= arr[0]?["loader"]?["version"]?.GetValue<string>();
        if (string.IsNullOrEmpty(loader)) throw new Exception("未找到 Fabric 加载器版本。");
        var installer = "1.0.1";
        try
        {
            var ins = JsonNode.Parse(await http.GetStringAsync("https://meta.fabricmc.net/v2/versions/installer"))?.AsArray();
            if (ins is not null)
                foreach (var i in ins)
                    if (i?["stable"]?.GetValue<bool>() == true)
                    {
                        installer = i?["version"]?.GetValue<string>() ?? installer;
                        break;
                    }
        }
        catch
        {
            // 用默认安装器版本
        }
        await DownloadAsync($"https://meta.fabricmc.net/v2/versions/loader/{version}/{loader}/{installer}/server/jar", Path.Combine(dir, "fabric-server-launch.jar"), report);
        await DownloadVanillaAsync(version, dir, report);
    }

    private static async Task InstallMavenServerAsync(string version, string dir, bool neo, Action<string> report)
    {
        string url;
        if (!neo)
        {
            report?.Invoke("正在查询 Forge 版本列表…");
            var xml = await http.GetStringAsync("https://maven.minecraftforge.net/net/minecraftforge/forge/maven-metadata.xml");
            var prefix = version + "-";
            var candidates = Regex.Matches(xml, "<version>([^<]+)</version>").Select(m => m.Groups[1].Value).Where(v => v.StartsWith(prefix)).ToList();
            if (candidates.Count == 0) throw new Exception($"Forge 不支持 {version}。");
            var fv = candidates[^1];
            url = $"https://maven.minecraftforge.net/net/minecraftforge/forge/{fv}/forge-{fv}-installer.jar";
        }
        else
        {
            report?.Invoke("正在查询 NeoForge 版本列表…");
            string group, artifact, prefix;
            if (version == "1.20.1")
            {
                group = "net/neoforged/forge";
                artifact = "forge";
                prefix = "1.20.1-";
            }
            else if (version.StartsWith("1."))
            {
                group = "net/neoforged/neoforge";
                artifact = "neoforge";
                prefix = version.Substring(2) + ".";
            }
            else
            {
                group = "net/neoforged/neoforge";
                artifact = "neoforge";
                prefix = version + ".";
            }
            string xml;
            try
            {
                xml = await http.GetStringAsync($"https://maven.neoforged.net/releases/{group}/maven-metadata.xml");
            }
            catch (Exception ex)
            {
                throw new Exception("无法获取 NeoForge 版本列表：" + ex.Message);
            }
            var candidates = Regex.Matches(xml, "<version>([^<]+)</version>").Select(m => m.Groups[1].Value).Where(v => v.StartsWith(prefix)).ToList();
            if (candidates.Count == 0) throw new Exception($"NeoForge 不支持 {version}。");
            var nv = candidates[candidates.Count - 1];
            url = $"https://maven.neoforged.net/releases/{group}/{nv}/{artifact}-{nv}-installer.jar";
        }
        var installer = Path.Combine(dir, "installer.jar");
        await DownloadAsync(url, installer, report);
        report?.Invoke("正在安装服务端（需要 Java，可能要一会）…");
        var java = ResolveJava();
        var result = await RunProcessAsync(java, "-jar \"installer.jar\" --installServer", dir, line => { if (!string.IsNullOrWhiteSpace(line)) report?.Invoke(line); });
        if (result.Code != 0) throw new Exception($"服务端安装器运行失败（退出码 {result.Code}）。\n{result.Output}");
        try { File.Delete(installer); } catch { /* ignore */ }
    }

    public static async Task<(int Code, string Output)> RunProcessAsync(string fileName, string args, string workingDir, Action<string> onLine = null)
    {
        var psi = new ProcessStartInfo(fileName, args)
        {
            WorkingDirectory = workingDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        using var p = new Process { StartInfo = psi };
        var sb = new StringBuilder();
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (sb) sb.AppendLine(e.Data); onLine?.Invoke(e.Data); } };
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (sb) sb.AppendLine(e.Data); onLine?.Invoke(e.Data); } };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        await p.WaitForExitAsync();
        return (p.ExitCode, sb.ToString());
    }

    public static string ResolveJava()
    {
        try
        {
            var list = ModJava.Javas.GetSortedJavaList();
            if (list is not null)
                foreach (var entry in list)
                {
                    if (!entry.IsEnabled) continue;
                    var path = entry.Installation.JavaExePath;
                    if (File.Exists(path)) return path;
                }
        }
        catch
        {
            // 忽略
        }
        var home = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(home))
        {
            var p = Path.Combine(home, "bin", "java.exe");
            if (File.Exists(p)) return p;
        }
        return "java";
    }

    // ---------------- server.properties ----------------

    public static Dictionary<string, string> ReadProperties(ServerInstance s)
    {
        var dict = new Dictionary<string, string>();
        var file = Path.Combine(GetDir(s), "server.properties");
        if (!File.Exists(file)) return dict;
        foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
        {
            if (line.StartsWith("#") || string.IsNullOrWhiteSpace(line)) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) continue;
            dict[line.Substring(0, idx).Trim()] = line.Substring(idx + 1);
        }
        return dict;
    }

    public static void WriteProperties(ServerInstance s)
    {
        var dir = GetDir(s);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "server.properties");
        var dict = ReadProperties(s);
        dict["server-port"] = s.Port.ToString();
        dict["max-players"] = s.MaxPlayers.ToString();
        dict["online-mode"] = s.OnlineMode ? "true" : "false";
        dict["difficulty"] = s.Difficulty;
        dict["motd"] = s.Motd;
        dict["level-name"] = s.LevelName;
        dict["pvp"] = s.Pvp ? "true" : "false";
        if (!dict.ContainsKey("gamemode")) dict["gamemode"] = "survival";
        if (!dict.ContainsKey("allow-nether")) dict["allow-nether"] = "true";
        if (!dict.ContainsKey("enable-command-block")) dict["enable-command-block"] = "true";
        if (!dict.ContainsKey("spawn-protection")) dict["spawn-protection"] = "16";
        if (!dict.ContainsKey("white-list")) dict["white-list"] = "false";
        if (!dict.ContainsKey("enforce-whitelist")) dict["enforce-whitelist"] = "true";
        if (!dict.ContainsKey("generate-structures")) dict["generate-structures"] = "true";
        if (!dict.ContainsKey("view-distance")) dict["view-distance"] = "10";
        if (!dict.ContainsKey("simulation-distance")) dict["simulation-distance"] = "10";
        if (!dict.ContainsKey("level-type")) dict["level-type"] = "minecraft:normal";
        if (!dict.ContainsKey("hardcore")) dict["hardcore"] = "false";
        if (!dict.ContainsKey("enable-rcon")) dict["enable-rcon"] = "false";
        var sb = new StringBuilder();
        sb.AppendLine("#Minecraft server properties");
        sb.AppendLine("#Generated by PCL EX");
        foreach (var kv in dict) sb.AppendLine(kv.Key + "=" + kv.Value);
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
    }

    // ---------------- 启动命令 ----------------

    public static (string FileName, string Args) BuildLaunchCommand(ServerInstance s)
    {
        var dir = GetDir(s);
        var java = ResolveJava();
        var mem = Math.Max(256, s.MemoryMB);
        if (s.Type is TypeForge or TypeNeoForge)
        {
            var libDir = Path.Combine(dir, "libraries");
            if (Directory.Exists(libDir))
            {
                string argsFile = null;
                try
                {
                    argsFile = Directory.EnumerateFiles(libDir, "win_args.txt", SearchOption.AllDirectories).FirstOrDefault()
                               ?? Directory.EnumerateFiles(libDir, "unix_args.txt", SearchOption.AllDirectories).FirstOrDefault();
                }
                catch
                {
                    // ignore
                }
                if (argsFile is not null)
                {
                    var userArgs = Path.Combine(dir, "user_jvm_args.txt");
                    if (!File.Exists(userArgs)) File.WriteAllText(userArgs, "# 在这里添加 JVM 参数，每行一个\n", new UTF8Encoding(false));
                    var rel = Path.GetRelativePath(dir, argsFile).Replace('\\', '/');
                    return (java, $"-Xmx{mem}M @user_jvm_args.txt @{rel} nogui");
                }
                var jar = Directory.GetFiles(dir, "*.jar").Select(Path.GetFileName)
                    .FirstOrDefault(f => f is not null && f.Contains("forge", StringComparison.OrdinalIgnoreCase) && !f.Contains("installer", StringComparison.OrdinalIgnoreCase));
                if (jar is not null) return (java, $"-Xmx{mem}M -jar \"{jar}\" nogui");
                throw new Exception("没有找到 Forge/NeoForge 的启动参数文件，可能安装还没有完成，请重新创建服务器。");
            }
            throw new Exception("没有找到 libraries 目录，Forge/NeoForge 服务端可能没有安装成功。");
        }
        var serverJar = string.IsNullOrEmpty(s.ServerJar) ? "server.jar" : s.ServerJar;
        if (!File.Exists(Path.Combine(dir, serverJar))) throw new Exception($"找不到服务端核心 {serverJar}，请重新创建服务器。");
        return (java, $"-Xmx{mem}M -jar \"{serverJar}\" nogui");
    }
}
