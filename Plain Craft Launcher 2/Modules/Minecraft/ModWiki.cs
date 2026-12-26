using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace PCL;

/// <summary>
///     从 MC百科（mcmod.cn）抓取模组介绍正文，供模组详情页直接展示。
/// </summary>
public static class ModWiki
{
    private static readonly HttpClient Client = CreateClient();
    private static readonly object CacheLock = new();
    private const int MaxLength = 2500;

    private static string CacheFolder => Path.Combine(ModBase.pathTemp, "Cache", "Wiki");

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9");
        return client;
    }

    /// <summary>
    ///     获取 MC百科 上该模组的介绍正文（纯文本）。失败或不存在时返回 null。
    /// </summary>
    public static async Task<string?> GetIntroductionAsync(int wikiId)
    {
        if (wikiId <= 0) return null;
        try
        {
            string cache = Path.Combine(CacheFolder, wikiId + ".intro.txt");
            if (File.Exists(cache))
            {
                string cached = File.ReadAllText(cache);
                if (!string.IsNullOrWhiteSpace(cached)) return cached;
            }
            string html = await Client.GetStringAsync("https://www.mcmod.cn/class/" + wikiId + ".html")
                .ConfigureAwait(false);
            string? text = ParseIntroduction(html);
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (text.Length > MaxLength) text = text.Substring(0, MaxLength) + "\n……";
            Directory.CreateDirectory(CacheFolder);
            lock (CacheLock) File.WriteAllText(cache, text, Encoding.UTF8);
            return text;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[ModWiki] 获取 MC百科 模组介绍失败（WikiId={wikiId}）", ModBase.LogLevel.Debug);
            return null;
        }
    }

    /// <summary>
    ///     从 MC百科 的 class 页面 HTML 中提取「Mod介绍」正文并转换为纯文本。
    /// </summary>
    public static string? ParseIntroduction(string? html)
    {
        if (string.IsNullOrEmpty(html)) return null;
        int marker = html.IndexOf("class=\"text-area common-text font14\"", StringComparison.Ordinal);
        if (marker < 0) return null;
        int start = html.LastIndexOf("<li", marker, StringComparison.Ordinal);
        if (start < 0) return null;
        int openEnd = html.IndexOf('>', start);
        if (openEnd < 0) return null;
        int end = html.IndexOf("</li></ul>", openEnd, StringComparison.Ordinal);
        if (end < 0) return null;
        string body = html.Substring(openEnd + 1, end - openEnd - 1);

        // 只取第一小节（MC百科 的「概述」/「简介」），后面的教程、控制说明等整篇介绍不要
        var titles = Regex.Matches(body, "<span[^>]*common-text-title-1[^>]*>[\\s\\S]*?</span>");
        if (titles.Count > 0)
        {
            int sectionStart = titles[0].Index + titles[0].Length;
            int sectionEnd = titles.Count > 1 ? titles[1].Index : body.Length;
            if (sectionEnd > sectionStart) body = body.Substring(sectionStart, sectionEnd - sectionStart);
        }
        // 去掉标题菜单（目录）表格
        int menu = body.IndexOf("data-type=\"title-menu\"", StringComparison.Ordinal);
        if (menu > 0)
        {
            int table = body.LastIndexOf("<table", menu, StringComparison.OrdinalIgnoreCase);
            if (table >= 0) body = body.Substring(0, table);
        }
        string text = HtmlToText(body);
        if (text.Length > MaxLength) text = text.Substring(0, MaxLength) + "\n……";
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
    private static string HtmlToText(string html)
    {
        string s = Regex.Replace(html, "<(script|style|svg)[^>]*>[\\s\\S]*?</\\1>", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<img[^>]*>", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "</(p|div|li|tr|h[1-6]|ul|ol|table)>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<li[^>]*>", "· ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<(td|th)[^>]*>", "  ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", "");
        s = WebUtility.HtmlDecode(s);
        s = s.Replace('\u00a0', ' ').Replace("\r", "");
        var lines = new List<string>();
        foreach (string raw in s.Split('\n'))
        {
            string line = Regex.Replace(raw, "[ \t]+", " ").Trim();
            if (line.Length == 0)
            {
                if (lines.Count > 0 && lines[^1].Length != 0) lines.Add("");
            }
            else
            {
                lines.Add(line);
            }
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines);
    }
}
