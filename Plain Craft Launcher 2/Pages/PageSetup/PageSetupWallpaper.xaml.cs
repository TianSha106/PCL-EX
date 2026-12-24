using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PCL.Core.App.Localization;
using PCL.Network;

namespace PCL;

/// <summary>
///     哲风壁纸（haowallpaper.com）浏览页。
///     以网站式卡片网格展示壁纸，支持按名称搜索、按主题筛选、分页加载与点击下载。
/// </summary>
public partial class PageSetupWallpaper
{
    /// <summary>
    ///     首页推荐：站点根路径（分页加 ?page=N）。
    /// </summary>
    private const string HomeUrl = "https://haowallpaper.com/";

    /// <summary>
    ///     关键词搜索：?search=关键词，可带 &amp;page=N。
    /// </summary>
    private const string SearchUrl = "https://haowallpaper.com/homeView";

    private const string WebsiteUrl = "https://haowallpaper.com";

    private static readonly Regex ImageRegex =
        new(@"https://img\.haowallpaper\.com/cache_file/[^""'\s<>\\]+", RegexOptions.Compiled);

    /// <summary>
    ///     列表页 JSON-LD 里的条目，包含详情页地址、标题与缩略图。
    /// </summary>
    private static readonly Regex ItemRegex = new(
        "\"@type\":\"ListItem\"[^}]*?\"url\":\"(?<url>[^\"]*?)\",\"name\":\"(?<name>[^\"]*?)\",\"image\":\"(?<img>[^\"]*?)\"",
        RegexOptions.Compiled);

    private static readonly Regex ResolutionRegex =
        new(@"^\s*(\d{1,2}\s*k)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    ///     主题下拉框对应的站内搜索关键词（站点只支持关键词搜索，因此用主题词作为关键词）。
    /// </summary>
    private static readonly string[] ThemeKeywords =
    {
        "", "风景", "动漫", "游戏", "星空", "极简", "建筑", "动物", "城市", "花卉", "二次元", "汽车", "美食", "运动", "抽象"
    };

    private readonly HashSet<string> _loadedKeys = new();
    private string _keyword = "";
    private int _page = 1;
    private int _loadToken;
    private bool _isLoading;
    private bool _isFirstLoad = true;

    public PageSetupWallpaper()
    {
        InitializeComponent();
        BtnWebsite.Text = Lang.Text("Wallpaper.OpenWebsite");
        BtnMore.Text = Lang.Text("Wallpaper.LoadMore");
        SearchBox.HintText = Lang.Text("Wallpaper.Search.Hint");
        ComboTheme.SelectedIndex = 0;
        LabStatus.Text = Lang.Text("Wallpaper.Loading");
        Loaded += (_, _) =>
        {
            if (!_isFirstLoad)
                return;
            _isFirstLoad = false;
            _ = LoadPageAsync(true);
        };
    }

    private void SearchBox_Search(object sender, EventArgs e)
    {
        StartSearch();
    }

    private void ComboTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // 初始化阶段（SelectedIndex 由构造函数设置）不触发搜索
        if (!IsLoaded)
            return;
        StartSearch();
    }

    private void BtnMore_Click(object sender, MouseButtonEventArgs e)
    {
        _ = LoadPageAsync(false);
    }

    private void BtnWebsite_Click(object sender, MouseButtonEventArgs e)
    {
        ModBase.OpenWebsite(WebsiteUrl);
    }

    private void StartSearch()
    {
        var name = SearchBox.Text?.Trim() ?? "";
        var themeIndex = ComboTheme.SelectedIndex;
        var theme = themeIndex > 0 && themeIndex < ThemeKeywords.Length ? ThemeKeywords[themeIndex] : "";
        _keyword = string.Join(" ", new[] { name, theme }.Where(x => !string.IsNullOrWhiteSpace(x)));

        _page = 1;
        _loadedKeys.Clear();
        PanItems.Children.Clear();
        TextEmpty.Visibility = Visibility.Collapsed;
        LabStatus.Text = Lang.Text("Wallpaper.Loading");
        // 强制中断上一次尚未完成的加载，否则会被 _isLoading 拦下而出现「清空后一直空白」
        _isLoading = false;
        _ = LoadPageAsync(true);
    }

    private string BuildUrl(int page)
    {
        // 没有关键词时展示网站首页推荐（根路径），有关键词时走站内搜索接口
        if (string.IsNullOrWhiteSpace(_keyword))
            return page > 1 ? $"{HomeUrl}?page={page}" : HomeUrl;
        var url = $"{SearchUrl}?search={Uri.EscapeDataString(_keyword)}";
        if (page > 1)
            url += $"&page={page}";
        return url;
    }

    private async Task LoadPageAsync(bool isFirstPage)
    {
        if (_isLoading)
            return;
        _isLoading = true;
        var token = ++_loadToken;
        BtnMore.IsEnabled = false;
        if (isFirstPage)
            LabStatus.Text = Lang.Text("Wallpaper.Loading");

        try
        {
            var page = _page;
            var url = BuildUrl(page);
            var html = await Task.Run(() =>
                ModNet.NetGetCodeByRequestRetry(url, Encoding.UTF8, useBrowserUserAgent: true) as string ?? "");
            if (token != _loadToken)
                return;

            var items = ParseItems(html);
            if (items.Count == 0)
            {
                if (isFirstPage)
                {
                    LabStatus.Text = Lang.Text("Wallpaper.LoadFailed");
                    TextEmpty.Visibility = Visibility.Visible;
                }
                else
                {
                    LabStatus.Text = Lang.Text("Wallpaper.NoMore");
                }

                BtnMore.IsEnabled = false;
                return;
            }

            foreach (var item in items)
            {
                if (!_loadedKeys.Add(item.ImageUrl))
                    continue;
                PanItems.Children.Add(CreateCard(item));
            }

            _page = page + 1;
            TextEmpty.Visibility = Visibility.Collapsed;
            LabStatus.Text = Lang.Text("Wallpaper.Count", PanItems.Children.Count);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Wallpaper] 加载哲风壁纸失败", ModBase.LogLevel.Debug);
            LabStatus.Text = Lang.Text("Wallpaper.LoadFailed");
            if (isFirstPage)
                TextEmpty.Visibility = Visibility.Visible;
        }
        finally
        {
            if (token == _loadToken)
            {
                _isLoading = false;
                BtnMore.IsEnabled = true;
            }
        }
    }

    private static List<WallpaperItem> ParseItems(string html)
    {
        var items = new List<WallpaperItem>();
        foreach (Match match in ItemRegex.Matches(html))
        {
            var imageUrl = match.Groups["img"].Value.Replace("\\/", "/");
            if (string.IsNullOrWhiteSpace(imageUrl))
                continue;
            var name = WebUtility.HtmlDecode(match.Groups["name"].Value.Replace("\\/", "/"));
            items.Add(new WallpaperItem
            {
                DetailUrl = match.Groups["url"].Value.Replace("\\/", "/"),
                Name = name,
                ImageUrl = imageUrl
            });
        }

        // 兜底：JSON-LD 结构变化时，至少还能把图片按原样列出来
        if (items.Count == 0)
            items.AddRange(ImageRegex.Matches(html)
                .Select(match => match.Value)
                .Distinct()
                .Select(imageUrl => new WallpaperItem { ImageUrl = imageUrl, Name = "" }));

        // 动态壁纸：首页推荐和搜索结果里的 <video> 卡片，title 与 JSON-LD 条目的 name 完全相同。
        // src 是压缩后的预览视频（video_reduce_file），下载原视频时换成 pre_cache_file 同名 .mp4。
        var videos = new Dictionary<string, string>();
        foreach (Match video in Regex.Matches(html, "<video\\b[^>]*>", RegexOptions.Singleline))
        {
            var tag = video.Value;
            var titleMatch = Regex.Match(tag, "title=\"([^\"]*)\"");
            var srcMatch = Regex.Match(tag, "src=\"([^\"]*)\"");
            if (!titleMatch.Success || !srcMatch.Success)
                continue;
            var title = WebUtility.HtmlDecode(titleMatch.Groups[1].Value).Replace("\\/", "/");
            var src = WebUtility.HtmlDecode(srcMatch.Groups[1].Value).Replace("\\/", "/");
            if (string.IsNullOrWhiteSpace(src))
                continue;
            videos[title] = src;
        }

        if (videos.Count > 0)
            foreach (var item in items)
                if (videos.TryGetValue(item.Name, out var videoUrl))
                    item.VideoUrl = videoUrl;

        return items;
    }

    private FrameworkElement CreateCard(WallpaperItem item)
    {
        var title = FormatTitle(item.Name);
        var resolution = ResolutionRegex.Match(item.Name).Groups[1].Value.Replace(" ", "").ToUpperInvariant();

        // 底部渐变遮罩 + 标题
        var titleText = new TextBlock
        {
            Text = title,
            Foreground = Brushes.White,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 10, 0)
        };
        var mask = new Border
        {
            Height = 44,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0),
                EndPoint = new Point(0.5, 1),
                GradientStops = new GradientStopCollection
                {
                    new(Color.FromArgb(0, 0, 0, 0), 0d),
                    new(Color.FromArgb(200, 0, 0, 0), 1d)
                }
            },
            Child = titleText
        };

        var cardGrid = new Grid();
        cardGrid.Children.Add(mask);

        if (!string.IsNullOrWhiteSpace(resolution))
            cardGrid.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8),
                Padding = new Thickness(6, 1, 6, 2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
                Child = new TextBlock
                {
                    Text = resolution,
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold
                }
            });

        if (item.IsVideo)
            cardGrid.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8),
                Padding = new Thickness(6, 1, 6, 2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(200, 0, 122, 204)),
                Child = new TextBlock
                {
                    Text = Lang.Text("Wallpaper.VideoBadge"),
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold
                }
            });

        var card = new Border
        {
            Width = 300,
            Height = 200,
            Margin = new Thickness(0, 0, 16, 16),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1.5),
            ClipToBounds = true,
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromArgb(26, 0, 0, 0)),
            Child = cardGrid,
            ToolTip = string.IsNullOrWhiteSpace(title)
                ? Lang.Text("Wallpaper.ClickToDownload")
                : $"{title} — {Lang.Text("Wallpaper.ClickToDownload")}"
        };
        card.SetResourceReference(Border.BorderBrushProperty, "ColorBrushTransparent");

        card.MouseEnter += (_, _) => card.SetResourceReference(Border.BorderBrushProperty, "ColorBrush3");
        card.MouseLeave += (_, _) => card.SetResourceReference(Border.BorderBrushProperty, "ColorBrushTransparent");
        card.MouseLeftButtonUp += async (_, _) => await DownloadAsync(item);

        _ = LoadThumbnailAsync(item, card);
        return card;
    }

    /// <summary>
    ///     精简站点标题：「4k星空壁纸-黑 - 宇宙星空-星空背景「哲风壁纸」」→「4k星空壁纸-黑」。
    /// </summary>
    private static string FormatTitle(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";
        var text = name;
        var quote = text.IndexOf('「');
        if (quote > 0)
            text = text[..quote];
        var dash = text.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0)
            text = text[..dash];
        return text.Trim();
    }

    private async Task LoadThumbnailAsync(WallpaperItem item, Border card)
    {
        try
        {
            var ext = Path.GetExtension(item.ImageUrl);
            if (string.IsNullOrWhiteSpace(ext))
                ext = ".png";
            var key = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(item.ImageUrl)))[..16];
            var fileName = key + ext;
            var folder = Path.Combine(ModBase.pathTemp, "Cache", "Wallpaper");
            Directory.CreateDirectory(folder);
            var localFile = Path.Combine(folder, fileName);

            if (!File.Exists(localFile))
                await ModNet.NetDownloadByClient(item.ImageUrl, localFile, true);

            if (!File.Exists(localFile))
                return;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.DecodePixelWidth = 320;
            bitmap.UriSource = new Uri(localFile);
            bitmap.EndInit();
            bitmap.Freeze();

            card.Background = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[Wallpaper] 加载缩略图失败：{item.ImageUrl}", ModBase.LogLevel.Debug);
        }
    }

    private async Task DownloadAsync(WallpaperItem item)
    {
        var folder = ModBase.exePath + @"PCL\Pictures\";
        try
        {
            Directory.CreateDirectory(folder);
            // 静态壁纸：cache_file 是压缩过的预览图，pre_cache_file 才是原图；
            // 动态壁纸：video_reduce_file 是压缩预览，pre_cache_file 里是同名的原视频。
            var fullUrl = item.IsVideo
                ? item.VideoUrl.Replace("/video_reduce_file/", "/pre_cache_file/")
                : item.ImageUrl.Replace("/cache_file/", "/pre_cache_file/");
            var previewUrl = item.IsVideo ? item.VideoUrl : item.ImageUrl;
            var fileName = Path.GetFileName(new Uri(fullUrl).AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = item.IsVideo
                    ? $"HallWallpaper_{DateTime.Now:yyyyMMddHHmmss}.mp4"
                    : $"HallWallpaper_{DateTime.Now:yyyyMMddHHmmss}.png";
            var target = Path.Combine(folder, fileName);

            LabStatus.Text = Lang.Text("Wallpaper.Downloading");
            try
            {
                await ModNet.NetDownloadByClient(fullUrl, target, true);
            }
            catch (Exception ex)
            {
                // 原图 / 原视频下载失败时退回预览
                ModBase.Log(ex, $"[Wallpaper] 原文件下载失败，尝试预览：{fullUrl}", ModBase.LogLevel.Debug);
                await ModNet.NetDownloadByClient(previewUrl, target, true);
            }

            LabStatus.Text = "";

            // 刷新背景列表，使新壁纸立即可用
            PageSetupUI.BackgroundRefresh(true, true);
            HintService.Hint(Lang.Text("Wallpaper.Downloaded"));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[Wallpaper] 下载壁纸失败：{item.ImageUrl}", ModBase.LogLevel.Debug);
            LabStatus.Text = "";
            HintService.Hint(Lang.Text("Wallpaper.DownloadFailed"), HintType.Error);
            ModBase.OpenWebsite(item.DetailUrl ?? WebsiteUrl);
        }
    }

    private sealed class WallpaperItem
    {
        public string DetailUrl { get; init; } = "";
        public string ImageUrl { get; init; } = "";
        public string Name { get; init; } = "";

        /// <summary>
        ///     动态壁纸的预览视频地址（.../video_reduce_file/xxx.mp4），为空表示静态壁纸。
        /// </summary>
        public string VideoUrl { get; set; } = "";

        public bool IsVideo => !string.IsNullOrWhiteSpace(VideoUrl);
    }
}
