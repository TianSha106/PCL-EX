using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using NAudio.Wave;
using PCL.Core.App.Localization;
using PCL.Network;

namespace PCL;

/// <summary>
///     网易云音乐在线模块：搜索、歌曲信息、歌词、试听与下载。
///     使用网易云公开的 Web 接口，不需要登录；无版权或需要会员的歌曲会返回不可播放。
/// </summary>
public static class ModMusicOnline
{
    private const string ApiBase = "https://music.163.com/api";
    private const string OuterUrlFormat = "https://music.163.com/song/media/outer/url?id={0}.mp3";

    private static readonly Regex InvalidFileNameChars = new("[\\\\/:*?\"<>|]", RegexOptions.Compiled);

    #region 数据模型

    public sealed class NeteaseSong
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
        public string Artists { get; set; } = "";
        public string Album { get; set; } = "";
        public string AlbumPic { get; set; } = "";
        public int Duration { get; set; }
        public int Fee { get; set; }

        public string DisplayName => string.IsNullOrWhiteSpace(Artists) ? Name : $"{Name} - {Artists}";

        /// <summary>
        ///     作为文件名使用的安全名称。
        ///     末尾带上网易云歌曲 ID，这样播放时可以直接按 ID 精确取歌词，不必再靠歌名模糊搜索。
        /// </summary>
        public string FileName => SanitizeFileName((string.IsNullOrWhiteSpace(Artists)
            ? Name
            : $"{Name} - {Artists}") + $" [{Id}]");
    }

    public sealed class LyricLine
    {
        public LyricLine(TimeSpan time, string text)
        {
            Time = time;
            Text = text;
        }

        public TimeSpan Time { get; }
        public string Text { get; }
    }

    #endregion

    #region 搜索与歌曲信息

    /// <summary>
    ///     按关键词搜索歌曲。
    /// </summary>
    public static async Task<List<NeteaseSong>> SearchAsync(string keyword, int limit = 8)
    {
        var result = new List<NeteaseSong>();
        if (string.IsNullOrWhiteSpace(keyword))
            return result;
        try
        {
            var url = $"{ApiBase}/search/get/web?s={Uri.EscapeDataString(keyword.Trim())}&type=1&limit={limit}";
            var body = await Requester.FetchStringAsync(url, CreateParam());
            var root = ModBase.GetJson(body);
            var songs = root?["result"]?["songs"]?.AsArray();
            if (songs is null)
                return result;
            foreach (var song in songs)
            {
                var item = ParseSong(song);
                if (item is not null)
                    result.Add(item);
            }

            // 搜索接口只返回 picId，不返回 picUrl，需要再用详情接口补齐封面
            await FillAlbumPicsAsync(result);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"搜索网易云音乐失败（{keyword}）", ModBase.LogLevel.Debug);
        }

        return result;
    }

    /// <summary>
    ///     搜索结果的 album 里只有 picId，没有 picUrl，这里用歌曲详情接口补全封面地址。
    /// </summary>
    private static async Task FillAlbumPicsAsync(List<NeteaseSong> songs)
    {
        var targets = songs.Where(s => string.IsNullOrWhiteSpace(s.AlbumPic)).ToList();
        if (targets.Count == 0)
            return;
        try
        {
            var ids = string.Join(",", targets.Select(s => s.Id));
            var url = $"{ApiBase}/song/detail/?ids=%5B{ids}%5D";
            var body = await Requester.FetchStringAsync(url, CreateParam());
            var root = ModBase.GetJson(body);
            var detailSongs = root?["songs"]?.AsArray();
            if (detailSongs is null)
                return;
            var pics = new Dictionary<long, string>();
            foreach (var node in detailSongs)
            {
                var id = node?["id"]?.GetValue<long>() ?? 0;
                if (id <= 0)
                    continue;
                var album = node?["album"] ?? node?["al"];
                var pic = (string?)album?["picUrl"] ?? (string?)album?["img1v1Url"] ?? "";
                if (!string.IsNullOrWhiteSpace(pic))
                    pics[id] = pic;
            }

            foreach (var song in targets)
            {
                if (pics.TryGetValue(song.Id, out var pic))
                    song.AlbumPic = pic;
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "补全网易云专辑封面失败", ModBase.LogLevel.Debug);
        }
    }

    /// <summary>
    ///     根据歌曲 ID 获取歌曲信息。
    /// </summary>
    public static async Task<NeteaseSong?> GetSongAsync(long id)
    {
        try
        {
            var url = $"{ApiBase}/song/detail/?id={id}&ids=%5B{id}%5D";
            var body = await Requester.FetchStringAsync(url, CreateParam());
            var root = ModBase.GetJson(body);
            var songs = root?["songs"]?.AsArray();
            if (songs is null || songs.Count == 0)
                return null;
            return ParseSong(songs[0]);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"获取网易云歌曲信息失败（{id}）", ModBase.LogLevel.Debug);
            return null;
        }
    }

    private static NeteaseSong? ParseSong(JsonNode? node)
    {
        if (node is null) return null;
        try
        {
            var song = new NeteaseSong
            {
                Id = (long?)node["id"] ?? 0,
                Name = (string?)node["name"] ?? "",
                Duration = (int?)node["duration"] ?? 0,
                Fee = (int?)node["fee"] ?? 0
            };
            if (song.Id <= 0 || string.IsNullOrWhiteSpace(song.Name))
                return null;

            // 旧接口用 artists，新接口用 ar
            var artists = node["artists"]?.AsArray() ?? node["ar"]?.AsArray();
            if (artists is not null)
                song.Artists = string.Join(" / ", artists.Select(a => (string?)a?["name"] ?? "").Where(n => n.Length > 0));

            var album = node["album"] ?? node["al"];
            song.Album = (string?)album?["name"] ?? "";
            song.AlbumPic = (string?)album?["picUrl"] ?? (string?)album?["img1v1Url"] ?? "";
            return song;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "解析网易云歌曲信息失败", ModBase.LogLevel.Debug);
            return null;
        }
    }

    #endregion

    #region 歌词

    /// <summary>
    ///     获取并解析歌词（优先使用带翻译的歌词）。
    /// </summary>
    public static async Task<List<LyricLine>> GetLyricAsync(long id)
    {
        try
        {
            var url = $"{ApiBase}/song/lyric?id={id}&lv=1&kv=1&tv=-1";
            var body = await Requester.FetchStringAsync(url, CreateParam());
            var root = ModBase.GetJson(body);
            var lrc = (string?)root?["lrc"]?["lyric"] ?? "";
            var translated = (string?)root?["tlyric"]?["lyric"] ?? "";
            return MergeLyric(lrc, translated);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"获取网易云歌词失败（{id}）", ModBase.LogLevel.Debug);
            return [];
        }
    }

    private static readonly Regex LrcTimeRegex = new(@"\[(\d{1,2}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);

    /// <summary>
    ///     按时间戳解析 LRC，并把翻译合并到同一行。
    /// </summary>
    public static List<LyricLine> MergeLyric(string lrc, string translated)
    {
        var main = ParseLrc(lrc);
        var trans = ParseLrc(translated);
        var result = new List<LyricLine>(main.Count);
        foreach (var line in main)
        {
            var translation = trans.FirstOrDefault(t => Math.Abs((t.Time - line.Time).TotalMilliseconds) < 300d)?.Text;
            var text = string.IsNullOrWhiteSpace(translation) ? line.Text : $"{line.Text}\n{translation}";
            result.Add(new LyricLine(line.Time, text));
        }

        return result;
    }

    private static List<LyricLine> ParseLrc(string lrc)
    {
        var lines = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(lrc))
            return lines;
        foreach (var raw in lrc.Replace("\r", "").Split('\n'))
        {
            var text = raw;
            var matches = LrcTimeRegex.Matches(raw);
            if (matches.Count == 0)
                continue;
            text = LrcTimeRegex.Replace(raw, "").Trim();
            if (string.IsNullOrWhiteSpace(text))
                continue;
            foreach (Match match in matches)
            {
                var minute = int.Parse(match.Groups[1].Value);
                var second = int.Parse(match.Groups[2].Value);
                var fraction = 0;
                if (match.Groups[3].Success)
                {
                    var part = match.Groups[3].Value;
                    // [00:12.57] → 570ms；[00:12.5] → 500ms；[00:12.570] → 570ms
                    fraction = part.Length switch
                    {
                        1 => int.Parse(part) * 100,
                        2 => int.Parse(part) * 10,
                        _ => int.Parse(part)
                    };
                }

                lines.Add(new LyricLine(new TimeSpan(0, 0, minute, second, fraction), text));
            }
        }

        return lines.OrderBy(l => l.Time).ToList();
    }

    #endregion

    #region 试听与下载

    /// <summary>
    ///     解析外链播放地址。返回 null 表示该歌曲无版权 / 需要会员。
    /// </summary>
    public static async Task<string?> GetPlayUrlAsync(long id)
    {
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            using var request = new HttpRequestMessage(HttpMethod.Get, string.Format(OuterUrlFormat, id));
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            request.Headers.TryAddWithoutValidation("Referer", "https://music.163.com/");
            using var response = await client.SendAsync(request);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))
                return (int)response.StatusCode == 200 ? string.Format(OuterUrlFormat, id) : null;
            var location = response.Headers.Location?.ToString();
            if (string.IsNullOrWhiteSpace(location) || location.Contains("/404", StringComparison.Ordinal))
                return null;
            if (location.StartsWith("//", StringComparison.Ordinal))
                location = "https:" + location;
            return location;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"解析网易云播放地址失败（{id}）", ModBase.LogLevel.Debug);
            return null;
        }
    }

    /// <summary>
    ///     下载到音乐文件夹（或指定目录），文件名自动改为“歌曲名 - 歌手”。
    /// </summary>
    public static async Task<string> DownloadAsync(NeteaseSong song, string? targetFolder = null)
    {
        var folder = targetFolder ?? Path.Combine(ModBase.exePath, "PCL", "Musics");
        Directory.CreateDirectory(folder);
        var url = await GetPlayUrlAsync(song.Id);
        if (url is null)
            throw new InvalidOperationException(Lang.Text("Music.Online.Unavailable"));

        var path = Path.Combine(folder, song.FileName + ".mp3");
        path = GetUniquePath(path);
        ModBase.Log("[Music] 开始下载网易云歌曲：" + song.DisplayName);
        await ModNet.NetDownloadByClient(url, path, true);
        if (!File.Exists(path) || new FileInfo(path).Length < 16 * 1024)
        {
            var invalid = path + ".invalid";
            try
            {
                if (File.Exists(path)) File.Move(path, invalid, true);
                if (File.Exists(invalid)) File.Delete(invalid);
            }
            catch
            {
                // 忽略清理失败
            }

            throw new IOException(Lang.Text("Music.Online.DownloadFailed"));
        }

        return path;
    }

    #endregion

    #region 试听播放

    private static readonly object PreviewLock = new();
    private static WaveOutEvent? _previewOut;
    private static AudioFileReader? _previewReader;

    /// <summary>
    ///     当前是否正在试听。
    /// </summary>
    public static bool IsPreviewing
    {
        get
        {
            lock (PreviewLock)
            {
                return _previewOut is not null && _previewOut.PlaybackState == PlaybackState.Playing;
            }
        }
    }

    /// <summary>
    ///     播放本地文件作为试听，会先停止上一次试听（不影响背景音乐）。
    /// </summary>
    public static void PlayPreview(string path)
    {
        StopPreview();
        var task = new Thread(() =>
        {
            try
            {
                var reader = new AudioFileReader(path);
                var wave = new WaveOutEvent();
                wave.Init(reader);
                lock (PreviewLock)
                {
                    _previewOut = wave;
                    _previewReader = reader;
                }

                wave.Play();
                wave.PlaybackStopped += (_, _) => StopPreview();
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "试听网易云歌曲失败", ModBase.LogLevel.Debug);
                HintService.Hint(Lang.Text("Music.Online.PreviewFailed"), HintType.Error);
                StopPreview();
            }
        }) { IsBackground = true };
        task.Start();
    }

    /// <summary>
    ///     停止试听。
    /// </summary>
    public static void StopPreview()
    {
        lock (PreviewLock)
        {
            try
            {
                _previewOut?.Stop();
                _previewOut?.Dispose();
            }
            catch
            {
                // 忽略
            }

            try
            {
                _previewReader?.Dispose();
            }
            catch
            {
                // 忽略
            }

            _previewOut = null;
            _previewReader = null;
        }
    }

    #endregion

    #region 辅助

    private static RequestParam CreateParam()
    {
        return new RequestParam { Timeout = 20000, Retries = 2, UseBrowserUserAgent = true };
    }

    /// <summary>
    ///     若文件已存在则追加序号，避免覆盖已有歌曲。
    /// </summary>
    private static string GetUniquePath(string path)
    {
        if (!File.Exists(path))
            return path;
        var folder = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(folder, $"{name} ({i}){ext}");
            if (!File.Exists(candidate))
                return candidate;
        }

        return Path.Combine(folder, $"{name} ({Guid.NewGuid():N}){ext}");
    }

    /// <summary>
    ///     生成合法文件名。
    /// </summary>
    public static string SanitizeFileName(string name)
    {
        var result = InvalidFileNameChars.Replace(name, "_").Trim().TrimEnd('.');
        var chars = result.ToCharArray();
        chars = chars.Where(c => !char.IsControl(c)).ToArray();
        result = new string(chars);
        if (result.Length == 0)
            result = "netease-" + DateTime.Now.ToString("yyyyMMddHHmmss");
        if (result.Length > 80)
            result = result[..80];
        return result;
    }

    /// <summary>
    ///     从用户输入中提取歌曲 ID：支持纯数字、完整链接与分享文本。
    /// </summary>
    public static bool TryParseSongId(string? input, out long id)
    {
        id = 0;
        if (string.IsNullOrWhiteSpace(input))
            return false;
        var match = Regex.Match(input, @"(?:id=)?(\d{4,20})");
        return match.Success && long.TryParse(match.Groups[1].Value, out id) && id > 0;
    }

    /// <summary>
    ///     从本地文件名中取出下载时写入的歌曲 ID（形如「歌名 - 歌手 [123456]」）。
    /// </summary>
    public static bool TryParseIdFromTitle(string? title, out long id)
    {
        id = 0;
        if (string.IsNullOrWhiteSpace(title))
            return false;
        var match = Regex.Match(title, @"\[(\d{4,20})\]");
        return match.Success && long.TryParse(match.Groups[1].Value, out id) && id > 0;
    }

    /// <summary>
    ///     去掉文件名里的歌曲 ID 标记，用于界面显示。
    /// </summary>
    public static string GetDisplayTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return string.Empty;
        return Regex.Replace(title, @"\s*\[\d{4,20}\]$", string.Empty).Trim();
    }

    #endregion
}
