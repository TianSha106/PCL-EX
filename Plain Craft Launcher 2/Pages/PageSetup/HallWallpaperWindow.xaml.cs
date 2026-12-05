using System.IO;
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
///     哲风壁纸（haowallpaper.com）浏览窗口。
///     以网站式卡片网格展示壁纸，支持按名称搜索、按主题筛选，并支持分页加载更多。
/// </summary>
public partial class HallWallpaperWindow : Window
{
    private const string ListUrl = "https://haowallpaper.com/homeView";
    private const string WebsiteUrl = "https://haowallpaper.com";

    private static readonly Regex ImageRegex =
        new(@"https://img\.haowallpaper\.com/cache_file/[^""'\s<>\\]+", RegexOptions.Compiled);

    /// <summary>
    ///     列表页 JSON-LD 里的条目，包含详情页地址、标题与缩略图。
    /// </summary>
    private static readonly Regex ItemRegex = new(
        "\"@type\":\"ListItem\"[^}]*?\"url\":\"(?<url>[^\"]*?)\",\"name\":\"(?<name>[^\"]*?)\",\"image\":\"(?<img>[^\"]*?)\"",
        RegexOptions.Compiled);

    private static readonly Regex ResolutionRegex = new(@"^\s*(\d{1,2}\s*k)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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

    public HallWallpaperWindow()
    {
        InitializeComponent();
        Title = Lang.Text("Wallpaper.Window.Title");
        BtnWebsite.Text = Lang.Text("Wallpaper.OpenWebsite");
        BtnMore.Text = Lang.Text("Wallpaper.LoadMore");
        SearchBox.HintText = Lang.Text("Wallpaper.Search.Hint");
        ComboTheme.SelectedIndex = 0;
        LabStatus.Text = Lang.Text("Wallpaper.Loading");
        Loaded += (_, _) => _ = LoadPageAsync(true);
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
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(_keyword))
            parts.Add("search=" + Uri.EscapeDataString(_keyword));
        if (page > 1)
            parts.Add("page=" + page);
        return parts.Count == 0 ? ListUrl : $"{ListUrl}?{string.Join("&", parts)}";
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
            var html = await Task.Run(() => ModNet.NetGetCodeByRequestRetry(url, Encoding.UTF8, useBrowserUserAgent: true) as string ?? "");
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
            var name = match.Groups["name"].Value.Replace("\\/", "/");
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

        card.MouseEnter += (_, _) =>
        {
            card.SetResourceReference(Border.BorderBrushProperty, "ColorBrush3");
        };
        card.MouseLeave += (_, _) =>
        {
            card.SetResourceReference(Border.BorderBrushProperty, "ColorBrushTransparent");
        };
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
            var key = Convert.ToHexString(
                System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(item.ImageUrl)))[..16];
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
            // cache_file 是压缩过的预览图，pre_cache_file 才是原图
            var fullUrl = item.ImageUrl.Replace("/cache_file/", "/pre_cache_file/");
            var fileName = Path.GetFileName(new Uri(fullUrl).AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = $"HallWallpaper_{DateTime.Now:yyyyMMddHHmmss}.png";
            var target = Path.Combine(folder, fileName);

            LabStatus.Text = Lang.Text("Wallpaper.Downloading");
            try
            {
                await ModNet.NetDownloadByClient(fullUrl, target, true);
            }
            catch (Exception ex)
            {
                // 原图下载失败时退回预览图
                ModBase.Log(ex, $"[Wallpaper] 原图下载失败，尝试预览图：{fullUrl}", ModBase.LogLevel.Debug);
                await ModNet.NetDownloadByClient(item.ImageUrl, target, true);
            }

            LabStatus.Text = "";

            // 刷新背景列表，使新壁纸立即可用
            PageSetupUI.BackgroundRefresh(true, true);
            ModMain.MyMsgBox(Lang.Text("Wallpaper.Downloaded"), Lang.Text("Wallpaper.Window.Title"));
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[Wallpaper] 下载壁纸失败：{item.ImageUrl}", ModBase.LogLevel.Debug);
            LabStatus.Text = "";
            ModMain.MyMsgBox(Lang.Text("Wallpaper.DownloadFailed"), Lang.Text("Wallpaper.Window.Title"));
            ModBase.OpenWebsite(item.DetailUrl ?? WebsiteUrl);
        }
    }

    private sealed class WallpaperItem
    {
        public string DetailUrl { get; init; } = "";
        public string ImageUrl { get; init; } = "";
        public string Name { get; init; } = "";
    }
}
