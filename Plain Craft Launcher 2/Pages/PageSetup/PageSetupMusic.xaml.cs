using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PCL.Core.App.Localization;
using PCL.Network;

namespace PCL;

/// <summary>
///     网易云音乐下载页：搜索歌曲、试听、下载到本地音乐文件夹（文件名自动改为歌曲名）。
/// </summary>
public partial class PageSetupMusic
{
    private static string PreviewFolder => Path.Combine(ModBase.pathTemp, "Cache", "MusicPreview");

    public PageSetupMusic()
    {
        InitializeComponent();
        SearchBox.HintText = Lang.Text("Music.Online.Search.Hint");
        BtnSearch.Text = Lang.Text("Music.Online.Search.Button");
        BtnOpenFolder.Text = Lang.Text("Music.Online.OpenFolder");
        BtnStopPreview.Text = Lang.Text("Music.Online.StopPreview");
        LabStatus.Text = Lang.Text("Music.Online.Hint");
        Loaded += (_, _) => RefreshPreviewState();
    }

    private void SearchBox_Search(object sender, EventArgs e)
    {
        _ = SearchAsync();
    }

    private void BtnSearch_Click(object sender, MouseButtonEventArgs e)
    {
        _ = SearchAsync();
    }

    private void BtnStopPreview_Click(object sender, MouseButtonEventArgs e)
    {
        ModMusicOnline.StopPreview();
        RefreshPreviewState();
    }

    private void BtnOpenFolder_Click(object sender, MouseButtonEventArgs e)
    {
        var folder = Path.Combine(ModBase.exePath, "PCL", "Musics");
        try
        {
            Directory.CreateDirectory(folder);
            ModBase.OpenExplorer(folder);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "打开音乐文件夹失败", ModBase.LogLevel.Debug);
        }
    }

    private void RefreshPreviewState()
    {
        BtnStopPreview.Visibility = ModMusicOnline.IsPreviewing ? Visibility.Visible : Visibility.Collapsed;
    }

    #region 搜索

    private async Task SearchAsync()
    {
        var keyword = SearchBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(keyword))
        {
            LabStatus.Text = Lang.Text("Music.Online.Search.Hint");
            return;
        }

        SetBusy(true, Lang.Text("Music.Online.Searching", keyword));
        PanResults.Children.Clear();
        TextEmpty.Visibility = Visibility.Collapsed;
        try
        {
            if (ModMusicOnline.TryParseSongId(keyword, out var id))
            {
                var song = await ModMusicOnline.GetSongAsync(id);
                if (song is null)
                {
                    ShowEmpty();
                    return;
                }

                PanResults.Children.Add(CreateSongRow(song));
                LabStatus.Text = Lang.Text("Music.Online.Count", 1);
                return;
            }

            var songs = await ModMusicOnline.SearchAsync(keyword);
            if (songs.Count == 0)
            {
                ShowEmpty();
                return;
            }

            foreach (var song in songs)
                PanResults.Children.Add(CreateSongRow(song));
            LabStatus.Text = Lang.Text("Music.Online.Count", songs.Count);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "搜索网易云音乐失败", ModBase.LogLevel.Debug);
            LabStatus.Text = Lang.Text("Music.Online.SearchFailed");
            ShowEmpty();
        }
        finally
        {
            SetBusy(false, LabStatus.Text);
        }
    }

    private void ShowEmpty()
    {
        TextEmpty.Visibility = Visibility.Visible;
        TextEmpty.Text = Lang.Text("Music.Online.Empty");
    }

    private void SetBusy(bool busy, string status)
    {
        BtnSearch.IsEnabled = !busy;
        LabStatus.Text = status;
    }

    #endregion

    #region 歌曲行

    private FrameworkElement CreateSongRow(ModMusicOnline.NeteaseSong song)
    {
        var cover = new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromArgb(26, 128, 128, 128))
        };
        _ = LoadCoverAsync(song, cover);

        var titlePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        var labTitle = new TextBlock
        {
            Text = song.Name,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        labTitle.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
        titlePanel.Children.Add(labTitle);
        var labSub = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(song.Album) ? song.Artists : $"{song.Artists} · {song.Album}",
            FontSize = 12,
            Opacity = 0.65,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        labSub.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");
        titlePanel.Children.Add(labSub);

        var duration = new TextBlock
        {
            Text = TimeSpan.FromMilliseconds(song.Duration).ToString(@"mm\:ss"),
            FontSize = 12,
            Opacity = 0.55,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        };
        duration.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1");

        var btnPreview = new MyButton
        {
            Text = Lang.Text("Music.Online.Preview"),
            MinWidth = 76,
            Height = 30,
            ColorType = MyButton.ColorState.Normal,
            Margin = new Thickness(0, 0, 8, 0)
        };
        btnPreview.Click += async (_, _) => await PreviewAsync(song, btnPreview);

        var btnDownload = new MyButton
        {
            Text = Lang.Text("Music.Online.Download"),
            MinWidth = 76,
            Height = 30,
            ColorType = MyButton.ColorState.Highlight
        };
        btnDownload.Click += async (_, _) => await DownloadAsync(song, btnDownload);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        actions.Children.Add(btnPreview);
        actions.Children.Add(btnDownload);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(cover, 0);
        Grid.SetColumn(titlePanel, 1);
        Grid.SetColumn(duration, 2);
        Grid.SetColumn(actions, 3);
        grid.Children.Add(cover);
        grid.Children.Add(titlePanel);
        grid.Children.Add(duration);
        grid.Children.Add(actions);

        var row = new Border
        {
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 8),
            CornerRadius = new CornerRadius(6),
            Child = grid
        };
        row.SetResourceReference(Border.BackgroundProperty, "ColorBrush8");
        row.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "ColorBrush7");
        row.MouseLeave += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "ColorBrush8");
        return row;
    }

    private static async Task LoadCoverAsync(ModMusicOnline.NeteaseSong song, Border cover)
    {
        if (string.IsNullOrWhiteSpace(song.AlbumPic))
            return;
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
            bitmap.DecodePixelWidth = 96;
            bitmap.UriSource = new Uri(localFile);
            bitmap.EndInit();
            bitmap.Freeze();
            cover.Background = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "加载网易云专辑封面失败", ModBase.LogLevel.Debug);
        }
    }

    #endregion

    #region 试听与下载

    private async Task PreviewAsync(ModMusicOnline.NeteaseSong song, MyButton button)
    {
        if (ModMusicOnline.IsPreviewing)
        {
            ModMusicOnline.StopPreview();
            RefreshPreviewState();
            button.Text = Lang.Text("Music.Online.Preview");
            return;
        }

        button.IsEnabled = false;
        try
        {
            Directory.CreateDirectory(PreviewFolder);
            var localFile = Path.Combine(PreviewFolder, song.Id + ".mp3");
            if (!File.Exists(localFile) || new FileInfo(localFile).Length < 16 * 1024)
            {
                var url = await ModMusicOnline.GetPlayUrlAsync(song.Id);
                if (url is null)
                {
                    HintService.Hint(Lang.Text("Music.Online.Unavailable"), HintType.Error);
                    return;
                }

                LabStatus.Text = Lang.Text("Music.Online.Buffering", song.DisplayName);
                await ModNet.NetDownloadByClient(url, localFile, true);
            }

            ModMusicOnline.PlayPreview(localFile);
            button.Text = Lang.Text("Music.Online.Previewing");
            RefreshPreviewState();
            LabStatus.Text = Lang.Text("Music.Online.PreviewingSong", song.DisplayName);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"试听网易云歌曲失败（{song.Id}）", ModBase.LogLevel.Debug);
            HintService.Hint(Lang.Text("Music.Online.PreviewFailed"), HintType.Error);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async Task DownloadAsync(ModMusicOnline.NeteaseSong song, MyButton button)
    {
        button.IsEnabled = false;
        try
        {
            LabStatus.Text = Lang.Text("Music.Online.Downloading", song.DisplayName);
            var path = await ModMusicOnline.DownloadAsync(song);
            ModMusic.RefreshListAfterDownload();
            // 下载完成后立即刷新背景音乐列表并优先播放刚刚下载的歌曲（不受随机播放影响，不重复弹提示）
            ModMusic.MusicRefreshPlay(false, false, path);
            LabStatus.Text = Lang.Text("Music.Online.Downloaded", Path.GetFileName(path));
            HintService.Hint(Lang.Text("Music.Online.Downloaded", Path.GetFileName(path)), HintType.Success);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, $"下载网易云歌曲失败（{song.Id}）", ModBase.LogLevel.Debug);
            // 没有合适外链时用模块给出的提示（没有找到合适的歌曲外链，下载失败）
            var message = ex is InvalidOperationException ? ex.Message : Lang.Text("Music.Online.DownloadFailed");
            LabStatus.Text = message;
            HintService.Hint(message, HintType.Error);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    #endregion
}
