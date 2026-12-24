using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PCL.Core.App.Localization;
using PCL.Network;

namespace PCL;

/// <summary>
///     主页「音乐主页」视图：读取当前背景音乐的歌曲名，从网易云音乐拉取歌词，
///     以伪 3D 歌词墙（近远缩放 + 渐隐 + 高亮光晕）的形式随播放进度滚动。
/// </summary>
public partial class PageHomepageMusicView
{
    private const double LineGap = 44d;
    private const double MaxVisibleDistance = 420d;

    private static readonly Brush NormalBrush =
        new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));

    private static readonly Brush CurrentBrush =
        new SolidColorBrush(Color.FromArgb(0xFF, 0x7F, 0xE3, 0xC4));

    private static readonly Brush DimBrush =
        new SolidColorBrush(Color.FromArgb(0xA6, 0xFF, 0xFF, 0xFF));

    // Software rendering (old Windows 10 machines / hardware acceleration off): drop heavy effects.
    private static readonly bool IsLowEnd = RenderCapability.Tier >> 16 == 0;

    private readonly DispatcherTimer _timer;
    private readonly List<TextBlock> _elements = [];
    private readonly List<ModMusicOnline.LyricLine> _lines = [];
    private double _position;
    private string _loadedTitle = "";
    private string _loadingTitle = "";
    private bool _isLoading;

    public PageHomepageMusicView()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(IsLowEnd ? 160 : 50) };
        if (IsLowEnd) ImgBackdrop.Effect = null;
        _timer.Tick += Timer_Tick;
        Loaded += (_, _) =>
        {
            UpdateSongHeader();
            RenderPlaceholder();
            _timer.Start();
            _ = TryReloadAsync(force: true);
        };
        Unloaded += (_, _) => _timer.Stop();
        SizeChanged += (_, _) => LayoutLines(0d);
    }

    #region 歌词加载

    private async void Timer_Tick(object? sender, EventArgs e)
    {
        try
        {
            var title = ModMusic.CurrentMusicTitle;
            if (!string.Equals(title, _loadedTitle, StringComparison.Ordinal) && !_isLoading)
                await TryReloadAsync(false);

            // 播放进度 → 目标行（用实际的播放秒数，暂停时不再滚动）
            var lines = _lines;
            if (lines.Count == 0)
                return;
            var seconds = ModMusic.MusicPositionSeconds;
            var target = FindIndex(seconds);
            _position += (target - _position) * 0.16d;
            LayoutLines(_position);

            var width = PanRoot.ActualWidth;
            var progress = Math.Clamp(ModMusic.MusicProgress, 0d, 1d);
            BarProgress.Width = Math.Max(0d, width * progress - 0d);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Homepage] 音乐主页刷新失败", ModBase.LogLevel.Debug);
        }
    }

    private int FindIndex(double seconds)
    {
        var result = 0;
        for (var i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].Time.TotalSeconds > seconds)
                break;
            result = i;
        }

        return result;
    }

    private async Task TryReloadAsync(bool force)
    {
        var title = ModMusic.CurrentMusicTitle;
        UpdateSongHeader();
        if (string.IsNullOrWhiteSpace(title))
        {
            if (force)
            {
                ClearLyrics();
                LabStatus.Text = Lang.Text("Music.Homepage.NoMusic");
                LabSongName.Text = Lang.Text("Music.Homepage.Title");
                ImgBackdrop.Source = null;
                _loadedTitle = "";
            }

            return;
        }

        if (!force && string.Equals(title, _loadedTitle, StringComparison.Ordinal))
            return;
        if (_isLoading && string.Equals(title, _loadingTitle, StringComparison.Ordinal))
            return;

        _isLoading = true;
        _loadingTitle = title;
        LabStatus.Text = Lang.Text("Music.Homepage.Loading");
        try
        {
            // 下载时文件名末尾写入了网易云歌曲 ID，这里优先按 ID 精确取歌与歌词
            if (ModMusicOnline.TryParseIdFromTitle(title, out var directId))
            {
                var directSong = await ModMusicOnline.GetSongAsync(directId);
                var directLyrics = directSong is null
                    ? []
                    : await ModMusicOnline.GetLyricAsync(directId);
                if (directSong is not null && directLyrics.Count > 0)
                {
                    ModBase.Log($"[Homepage] 按文件内的歌曲 ID {directId} 命中「{directSong.DisplayName}」，共 {directLyrics.Count} 行歌词",
                        ModBase.LogLevel.Normal);
                    LabSongArtist.Text = string.IsNullOrWhiteSpace(directSong.Artists)
                        ? directSong.Album
                        : directSong.Artists;
                    if (!string.IsNullOrWhiteSpace(directSong.AlbumPic))
                        _ = LoadBackdropAsync(directSong);
                    BuildLyrics(directLyrics);
                    LabStatus.Text = Lang.Text("Music.Homepage.Loaded", directSong.DisplayName, directLyrics.Count);
                    _loadedTitle = title;
                    return;
                }

                ModBase.Log($"[Homepage] 歌曲 ID {directId} 没有可用歌词，回退到按歌名搜索",
                    ModBase.LogLevel.Normal);
            }

            // 本地文件名常见「歌名 - 歌手」格式，直接用整串去搜命中率很低，先拆出歌名再搜
            var searchTitle = ModMusicOnline.GetDisplayTitle(title);
            var keyword = searchTitle;
            var splitIndex = searchTitle.LastIndexOf(" - ", StringComparison.Ordinal);
            if (splitIndex > 0)
                keyword = searchTitle[..splitIndex].Trim();
            var songs = await ModMusicOnline.SearchAsync(keyword, 5);
            if (songs.Count == 0 && !string.Equals(keyword, searchTitle, StringComparison.Ordinal))
                songs = await ModMusicOnline.SearchAsync(searchTitle, 5);
            // 优先选择名字完全匹配的搜索结果，否则退到第一条
            var preferred = songs.FirstOrDefault(s =>
                                string.Equals(s.Name, keyword, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(s.Name, searchTitle, StringComparison.OrdinalIgnoreCase)) ??
                            songs.FirstOrDefault();
            ModBase.Log($"[Homepage] 歌词关键词「{keyword}」命中 {songs.Count} 首，首选「{preferred?.DisplayName ?? "无"}」",
                ModBase.LogLevel.Normal);
            if (preferred is null)
            {
                ClearLyrics();
                LabStatus.Text = Lang.Text("Music.Homepage.NotFound", title);
                _loadedTitle = title;
                return;
            }

            // 同名的翻唱版本经常没有歌词，逐个试到有歌词的那一版
            ModMusicOnline.NeteaseSong? song = null;
            List<ModMusicOnline.LyricLine> lyrics = [];
            foreach (var candidate in songs.Prepend(preferred).DistinctBy(s => s.Id))
            {
                var candidateLyrics = await ModMusicOnline.GetLyricAsync(candidate.Id);
                if (candidateLyrics.Count == 0)
                    continue;
                song = candidate;
                lyrics = candidateLyrics;
                break;
            }

            song ??= preferred;
            LabSongArtist.Text = string.IsNullOrWhiteSpace(song.Artists) ? song.Album : song.Artists;
            if (!string.IsNullOrWhiteSpace(song.AlbumPic))
                _ = LoadBackdropAsync(song);

            if (lyrics.Count == 0)
            {
                ClearLyrics();
                LabStatus.Text = Lang.Text("Music.Homepage.NoLyric", song.DisplayName);
                _loadedTitle = title;
                return;
            }

            ModBase.Log($"[Homepage] 使用「{song.DisplayName}」的歌词，共 {lyrics.Count} 行", ModBase.LogLevel.Normal);
            BuildLyrics(lyrics);
            LabStatus.Text = Lang.Text("Music.Homepage.Loaded", song.DisplayName, lyrics.Count);
            _loadedTitle = title;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"[Homepage] 获取歌词失败（{title}）", ModBase.LogLevel.Debug);
            ClearLyrics();
            LabStatus.Text = Lang.Text("Music.Homepage.LoadFailed");
            _loadedTitle = title;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void UpdateSongHeader()
    {
        var title = ModMusic.CurrentMusicTitle;
        var display = ModMusicOnline.GetDisplayTitle(title);
        LabSongName.Text = string.IsNullOrWhiteSpace(display) ? Lang.Text("Music.Homepage.Title") : display;
        if (string.IsNullOrWhiteSpace(title))
            LabSongArtist.Text = Lang.Text("Music.Homepage.Subtitle");
    }

    private void RenderPlaceholder()
    {
        ClearLyrics();
        LabStatus.Text = string.IsNullOrWhiteSpace(ModMusic.CurrentMusicTitle)
            ? Lang.Text("Music.Homepage.NoMusic")
            : Lang.Text("Music.Homepage.Loading");
    }

    private void ClearLyrics()
    {
        _lines.Clear();
        _elements.Clear();
        PanLyricCanvas.Children.Clear();
        _position = 0d;
    }

    private void BuildLyrics(List<ModMusicOnline.LyricLine> lyrics)
    {
        ClearLyrics();
        _lines.AddRange(lyrics);
        var width = Math.Max(240d, PanLyricCanvas.ActualWidth);

        for (var i = 0; i < _lines.Count; i++)
        {
            var block = new TextBlock
            {
                Text = _lines[i].Text,
                Width = width,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Foreground = NormalBrush,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1d, 1d)
            };
            block.Measure(new Size(width, double.PositiveInfinity));
            PanLyricCanvas.Children.Add(block);
            _elements.Add(block);
        }

        // 初始定位到当前播放位置，避免打开时从第一行开始滚动
        _position = FindIndex(ModMusic.MusicPositionSeconds);
        LayoutLines(_position);
    }

    /// <summary>
    ///     把每一行摆到对应位置，并按与中心的距离做缩放、旋转与渐隐，形成纵深效果。
    /// </summary>
    private void LayoutLines(double position)
    {
        if (_elements.Count == 0)
            return;
        var width = Math.Max(240d, PanLyricCanvas.ActualWidth);
        var height = Math.Max(120d, PanLyricCanvas.ActualHeight);
        var center = height / 2d;
        var current = (int)Math.Round(position);

        for (var i = 0; i < _elements.Count; i++)
        {
            var block = _elements[i];
            if (block.Width != width)
            {
                block.Width = width;
                block.Measure(new Size(width, double.PositiveInfinity));
            }

            var dy = (i - position) * LineGap;
            var distance = Math.Abs(dy);
            if (distance > MaxVisibleDistance)
            {
                block.Visibility = Visibility.Collapsed;
                continue;
            }

            block.Visibility = Visibility.Visible;
            var depth = Math.Min(1d, distance / 260d);
            var scale = 1d - depth * 0.36d; // 越远越小
            var squash = 1d - depth * 0.18d; // 纵向压缩，模拟透视
            var opacity = 1d - depth * 0.92d;

            Canvas.SetLeft(block, 0d);
            Canvas.SetTop(block, center + dy - block.DesiredSize.Height / 2d);
            block.RenderTransform = new ScaleTransform(scale, scale * squash);
            block.Opacity = Math.Clamp(opacity, 0.04d, 1d);

            if (i == current)
            {
                block.Foreground = CurrentBrush;
                block.FontWeight = FontWeights.Bold;
                if (IsLowEnd)
                    block.Effect = null;
                else
                    block.Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(0x7F, 0xE3, 0xC4),
                    BlurRadius = 22d,
                    ShadowDepth = 0d,
                    Opacity = 0.85d
                };
            }
            else
            {
                block.Foreground = distance < LineGap * 2.2d ? DimBrush : NormalBrush;
                block.FontWeight = FontWeights.SemiBold;
                block.Effect = null;
            }
        }
    }

    private async Task LoadBackdropAsync(ModMusicOnline.NeteaseSong song)
    {
        try
        {
            var folder = Path.Combine(ModBase.pathTemp, "Cache", "MusicCover");
            Directory.CreateDirectory(folder);
            var localFile = Path.Combine(folder, song.Id + ".jpg");
            if (!File.Exists(localFile))
                await ModNet.NetDownloadByClient(song.AlbumPic, localFile, true);
            if (!File.Exists(localFile))
                return;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.DecodePixelWidth = 480;
            bitmap.UriSource = new Uri(localFile);
            bitmap.EndInit();
            bitmap.Freeze();
            ImgBackdrop.Source = bitmap;
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Homepage] 加载音乐封面失败", ModBase.LogLevel.Debug);
        }
    }

    #endregion
}
