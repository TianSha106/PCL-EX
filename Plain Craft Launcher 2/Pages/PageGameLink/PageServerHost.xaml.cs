using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using PCL.Core.App.Localization;
using PCL.Core.UI;

namespace PCL;

/// <summary>
///     开服（本地服务端托管）页面：创建、配置、启动与管理 Minecraft 服务端。
/// </summary>
public partial class PageServerHost
{
    private readonly DispatcherTimer _timer;
    private bool _uiReady;
    private bool _loadingUi;
    private Process? _process;
    private string? _runningFolder;
    private List<ServerInstance> _servers = new();
    private ServerInstance? _selected;
    private readonly HashSet<string> _onlinePlayers = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] Difficulties = { "peaceful", "easy", "normal", "hard" };
    private static readonly Regex PlayerJoinLeaveRegex =
        new(@"^(?:\[[^\]]*\]:?\s*)*(.+?) (joined|left) the game\s*$", RegexOptions.Compiled);

    public PageServerHost()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _timer.Tick += (_, _) => Poll();
        Loaded += PageServerHost_Loaded;
        Unloaded += (_, _) => _timer.Stop();
        ComboServers.SelectionChanged += (_, _) => OnServerSelected();
        ComboMods.SelectionChanged += (_, _) => BtnDeleteMod.IsEnabled = _selected is not null &&
                                                                        ModServerHost.GetCompType(_selected.Type) is not null &&
                                                                        ComboMods.SelectedIndex >= 0;
        RefreshPlayersUi();
    }

    private bool IsRunningRightNow => _process is not null && !_process.HasExited;

    private void Log(string text)
    {
        try
        {
            TxtConsole.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + text + "\r\n");
            TxtConsole.ScrollToEnd();
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>处理服务端控制台输出：记录日志，并根据加入/退出消息维护在线玩家列表。</summary>
    private void HandleServerOutput(string line)
    {
        Log(line);
        var match = PlayerJoinLeaveRegex.Match(line);
        if (!match.Success) return;
        var name = match.Groups[1].Value.Trim();
        if (name.Length == 0 || name.Length > 32 || name.IndexOf('<') >= 0 || name.IndexOf('>') >= 0) return;
        if (match.Groups[2].Value == "joined")
            _onlinePlayers.Add(name);
        else
            _onlinePlayers.Remove(name);
        RefreshPlayersUi();
    }

    private void RefreshPlayersUi()
    {
        if (LabPlayersState is null) return;
        if (!IsRunningRightNow)
        {
            LabPlayersState.Text = Lang.Text("Server.Host.Players.Offline");
            LabPlayersList.Text = "";
            return;
        }
        var running = FindByFolder(_runningFolder);
        var max = (running ?? _selected)?.MaxPlayers ?? 0;
        LabPlayersState.Text = Lang.Text("Server.Host.Players.Count", _onlinePlayers.Count, max);
        LabPlayersList.Text = _onlinePlayers.Count == 0
            ? Lang.Text("Server.Host.Players.None")
            : string.Join(Environment.NewLine,
                _onlinePlayers.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => "• " + n));
    }

    private async void PageServerHost_Loaded(object sender, RoutedEventArgs e)
    {
        if (_uiReady)
        {
            RebuildList();
            return;
        }
        _uiReady = true;

        _loadingUi = true;
        try
        {
            ComboType.Items.Clear();
            foreach (var (id, name) in ModServerHost.TypeList)
                ComboType.Items.Add(new MyComboBoxItem { Content = name, Tag = id });
            ComboType.SelectedIndex = 0;

            ComboDifficulty.Items.Clear();
            foreach (var d in Difficulties)
                ComboDifficulty.Items.Add(new MyComboBoxItem
                {
                    Content = d == "peaceful" ? "和平 (peaceful)" : d == "easy" ? "简单 (easy)" : d == "normal" ? "普通 (normal)" : "困难 (hard)",
                    Tag = d
                });
            ComboDifficulty.SelectedIndex = 1;
        }
        finally
        {
            _loadingUi = false;
        }

        RebuildList();

        try
        {
            var versions = await ModServerHost.GetMinecraftVersionsAsync();
            _loadingUi = true;
            try
            {
                ComboVersion.Items.Clear();
                foreach (var v in versions)
                    ComboVersion.Items.Add(new MyComboBoxItem { Content = v, Tag = v });
                if (versions.Count > 0) ComboVersion.SelectedIndex = 0;
            }
            finally
            {
                _loadingUi = false;
            }
        }
        catch
        {
            _loadingUi = true;
            try
            {
                ComboVersion.Items.Clear();
                ComboVersion.Items.Add(new MyComboBoxItem { Content = Lang.Text("Server.Host.Version.LoadFail"), Tag = "" });
                ComboVersion.SelectedIndex = 0;
            }
            finally
            {
                _loadingUi = false;
            }
        }
    }

    /// <summary>侧栏刷新按钮 / 外部调用。</summary>
    public void Reload()
    {
        if (!_uiReady) return;
        RebuildList();
    }

    private void RebuildList(string? selectFolder = null)
    {
        if (!_uiReady) return;
        var prevFolder = selectFolder ?? _selected?.Folder;
        _loadingUi = true;
        try
        {
            _servers = ModServerHost.LoadAll();
            ComboServers.Items.Clear();
            foreach (var s in _servers)
                ComboServers.Items.Add(new MyComboBoxItem
                {
                    Content = $"{s.Name}  ·  {ModServerHost.TypeName(s.Type)} {s.Version}",
                    Tag = s.Folder
                });
            var index = -1;
            if (prevFolder is not null)
                index = _servers.FindIndex(s => s.Folder == prevFolder);
            if (index >= 0)
                ComboServers.SelectedIndex = index;
            else if (_servers.Count > 0)
                ComboServers.SelectedIndex = 0;
            else
                ComboServers.SelectedIndex = -1;
        }
        finally
        {
            _loadingUi = false;
        }
        OnServerSelected();
    }

    private ServerInstance? FindByFolder(string? folder)
    {
        if (folder is null) return null;
        foreach (var s in _servers)
            if (s.Folder == folder)
                return s;
        return null;
    }

    private void OnServerSelected()
    {
        if (_loadingUi) return;
        _selected = FindByFolder((ComboServers.SelectedItem as MyComboBoxItem)?.Tag?.ToString());
        if (_selected is null)
        {
            LabState.Text = Lang.Text("Server.Host.Empty");
            TxtMemory.Text = "";
            TxtPort.Text = "";
            TxtMaxPlayers.Text = "";
            TxtMotd.Text = "";
            CheckOnlineMode.Checked = false;
            CheckPvp.Checked = false;
            if (ComboDifficulty.Items.Count > 0 && ComboDifficulty.SelectedIndex < 0) ComboDifficulty.SelectedIndex = 1;
            LabSettingsState.Text = "";
            RebuildModList();
            UpdateEnabled();
            return;
        }
        TxtMemory.Text = _selected.MemoryMB.ToString();
        TxtPort.Text = _selected.Port.ToString();
        TxtMaxPlayers.Text = _selected.MaxPlayers.ToString();
        TxtMotd.Text = _selected.Motd;
        CheckOnlineMode.Checked = _selected.OnlineMode;
        CheckPvp.Checked = _selected.Pvp;
        var di = Array.IndexOf(Difficulties, _selected.Difficulty);
        if (di >= 0) ComboDifficulty.SelectedIndex = di;
        LabSettingsState.Text = "";
        RebuildModList();
        UpdateEnabled();
    }

    private static string GetModsFolder(ServerInstance s)
    {
        return Path.Combine(ModServerHost.GetDir(s), ModServerHost.IsModLoader(s.Type) ? "mods" : "plugins");
    }

    private void RebuildModList()
    {
        ComboMods.Items.Clear();
        if (_selected is null) return;
        try
        {
            var dir = GetModsFolder(_selected);
            Directory.CreateDirectory(dir);
            var files = Directory.GetFiles(dir).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                if (!f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                ComboMods.Items.Add(new MyComboBoxItem { Content = Path.GetFileName(f), Tag = f });
            }
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "读取服务端模组/插件列表失败");
        }
        if (ComboMods.Items.Count > 0) ComboMods.SelectedIndex = 0;
    }

    private void BtnRefreshMods_Click(object sender, MouseButtonEventArgs e)
    {
        RebuildModList();
        UpdateEnabled();
    }

    private void BtnDownloadMod_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        var compType = ModServerHost.GetCompType(_selected.Type);
        if (compType is null)
        {
            Log("原版服务端没有模组或插件可下载。");
            return;
        }
        ModServerHost.DownloadLinkFolder = _selected.Folder;
        if (compType == ModComp.CompType.Mod)
        {
            ModMain.frmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadMod);
            ModMain.frmDownloadMod?.Content?.ApplyServerLink(_selected.Version, ModServerHost.GetCompLoader(_selected.Type));
        }
        else
        {
            ModMain.frmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadPlugin);
            ModMain.frmDownloadPlugin?.Content?.ApplyServerLink(_selected.Version, ModServerHost.GetCompLoader(_selected.Type));
        }
    }
    private void BtnAddMod_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        var dir = GetModsFolder(_selected);
        try
        {
            Directory.CreateDirectory(dir);
            var files = SystemDialogs.SelectFiles("模组 / 插件 (*.jar;*.zip)|*.jar;*.zip", "添加模组 / 插件", null, true);
            var count = 0;
            foreach (var f in files)
            {
                try
                {
                    var target = Path.Combine(dir, Path.GetFileName(f));
                    if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) continue;
                    File.Copy(f, target, true);
                    count++;
                }
                catch (Exception ex)
                {
                    Log("复制失败：" + ex.Message);
                }
            }
            if (count > 0) Log($"已添加 {count} 个文件到 {dir}");
            RebuildModList();
            UpdateEnabled();
        }
        catch (Exception ex)
        {
            Log("添加失败：" + ex.Message);
        }
    }

    private void BtnDeleteMod_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null || ComboMods.SelectedItem is not MyComboBoxItem item) return;
        var path = item.Tag?.ToString();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        if (ModMain.MyMsgBox($"确定要删除「{Path.GetFileName(path)}」吗？\n\n{path}\n\n该操作无法恢复。", "删除模组/插件", button1: "删除", button2: Lang.Text("Common.Action.Cancel"), isWarn: true) != 1)
            return;
        try
        {
            File.Delete(path);
            Log("已删除：" + path);
        }
        catch (Exception ex)
        {
            Log("删除失败：" + ex.Message);
        }
        RebuildModList();
        UpdateEnabled();
    }

    private void UpdateEnabled()
    {
        var has = _selected is not null;
        var compType = has ? ModServerHost.GetCompType(_selected!.Type) : null;
        var canManageMods = compType is not null;
        BtnStart.IsEnabled = has && !IsRunningRightNow;
        BtnStop.IsEnabled = IsRunningRightNow;
        BtnOpenFolder.IsEnabled = has;
        BtnOpenMods.IsEnabled = has;
        BtnDelete.IsEnabled = has && !IsRunningRightNow;
        BtnDownloadMod.IsEnabled = canManageMods;
        BtnAddMod.IsEnabled = canManageMods;
        BtnDeleteMod.IsEnabled = canManageMods && ComboMods.SelectedIndex >= 0;
        BtnRefreshMods.IsEnabled = canManageMods;
        CardMods.IsEnabled = canManageMods;
        CardMods.Opacity = canManageMods ? 1 : 0.45;
        LabModsTip.Visibility = has && !canManageMods ? Visibility.Visible : Visibility.Collapsed;
        BtnDownloadMod.Text = compType == ModComp.CompType.Mod ? Lang.Text("Server.Host.Mods.DownloadMod")
            : compType == ModComp.CompType.Plugin ? Lang.Text("Server.Host.Mods.DownloadPlugin")
            : Lang.Text("Server.Host.Mods.Download");
        if (!has)
        {
            if (!IsRunningRightNow) LabState.Text = Lang.Text("Server.Host.Empty");
        }
        else if (IsRunningRightNow && _runningFolder == _selected!.Folder)
            LabState.Text = $"{Lang.Text("Server.Host.Running")}：{_selected.Name}  ·  {ModServerHost.TypeName(_selected.Type)} {_selected.Version}  ·  {Lang.Text("Server.Host.Settings.Port")} {_selected.Port}";
        else
            LabState.Text = Lang.Text("Server.Host.Stopped");
        RefreshPlayersUi();
    }

    private async void BtnCreate_Click(object sender, MouseButtonEventArgs e)
    {
        if (!BtnCreate.IsEnabled) return;
        BtnCreate.IsEnabled = false;
        try
        {
            var name = TxtName.Text.Trim();
            var version = TxtVersion.Text.Trim();
            if (version.Length == 0 && ComboVersion.SelectedItem is MyComboBoxItem vi)
                version = vi.Tag?.ToString() ?? vi.Content?.ToString() ?? "";
            var type = (ComboType.SelectedItem as MyComboBoxItem)?.Tag?.ToString() ?? ModServerHost.TypeVanilla;
            if (name.Length == 0) name = $"{ModServerHost.TypeName(type)} {version}";
            LabCreateState.Text = Lang.Text("Server.Host.Create.Downloading");
            var instance = await ModServerHost.CreateAsync(name, version, type, msg =>
            {
                Dispatcher.BeginInvoke(() => LabCreateState.Text = msg);
            });
            LabCreateState.Text = Lang.Text("Server.Host.Create.Done") + "：" + instance.Name;
            TxtName.Text = "";
            Log($"已创建服务器「{instance.Name}」（{instance.Type} {instance.Version}），位置：{ModServerHost.GetDir(instance)}");
            RebuildList(instance.Folder);
        }
        catch (Exception ex)
        {
            LabCreateState.Text = ex.Message;
            ModBase.Log(ex, "创建服务端失败");
        }
        finally
        {
            BtnCreate.IsEnabled = true;
        }
    }

    private bool ApplySettingsFromUi(ServerInstance s, bool showError)
    {
        string? err = null;
        var mem = 0;
        var port = 0;
        var maxPlayers = 0;
        if (!int.TryParse(TxtMemory.Text.Trim(), out mem) || mem < 256 || mem > 262144)
            err = Lang.Text("Server.Host.Error.Memory");
        else if (!int.TryParse(TxtPort.Text.Trim(), out port) || port < 1 || port > 65535)
            err = Lang.Text("Server.Host.Error.Port");
        else if (!int.TryParse(TxtMaxPlayers.Text.Trim(), out maxPlayers) || maxPlayers < 1 || maxPlayers > 2000)
            err = Lang.Text("Server.Host.Error.MaxPlayers");
        if (err is not null)
        {
            if (showError) LabSettingsState.Text = err;
            return false;
        }
        s.MemoryMB = mem;
        s.Port = port;
        s.MaxPlayers = maxPlayers;
        s.OnlineMode = CheckOnlineMode.Checked == true;
        s.Pvp = CheckPvp.Checked == true;
        s.Difficulty = (ComboDifficulty.SelectedItem as MyComboBoxItem)?.Tag?.ToString() ?? "easy";
        s.Motd = string.IsNullOrEmpty(TxtMotd.Text) ? "A Minecraft Server" : TxtMotd.Text;
        return true;
    }

    private void BtnSave_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        if (!ApplySettingsFromUi(_selected, true)) return;
        try
        {
            ModServerHost.WriteProperties(_selected);
            ModServerHost.Save(_selected);
            LabSettingsState.Text = Lang.Text("Server.Host.Settings.Saved");
            if (IsRunningRightNow && _runningFolder == _selected.Folder)
                LabSettingsState.Text += "（" + Lang.Text("Server.Host.Settings.RestartNeeded") + "）";
            UpdateEnabled();
        }
        catch (Exception ex)
        {
            LabSettingsState.Text = ex.Message;
            ModBase.Log(ex, "保存服务端设置失败");
        }
    }

    private async void BtnStart_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        if (IsRunningRightNow)
        {
            Log(Lang.Text("Server.Host.Error.AlreadyRunning"));
            return;
        }
        var s = _selected;
        try
        {
            if (!ApplySettingsFromUi(s, true))
            {
                Log(LabSettingsState.Text);
                return;
            }
            ModServerHost.Save(s);
            var (fileName, args) = ModServerHost.BuildLaunchCommand(s);
            var dir = ModServerHost.GetDir(s);
            TxtConsole.Clear();
            Log($"正在启动服务器「{s.Name}」…");
            Log(fileName + " " + args);
            var psi = new ProcessStartInfo(fileName, args)
            {
                WorkingDirectory = dir,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, ev) =>
            {
                if (ev.Data is not null) Dispatcher.BeginInvoke(() => HandleServerOutput(ev.Data));
            };
            p.ErrorDataReceived += (_, ev) =>
            {
                if (ev.Data is not null) Dispatcher.BeginInvoke(() => HandleServerOutput(ev.Data));
            };
            _onlinePlayers.Clear();
            if (!p.Start()) throw new Exception("Process.Start 返回 false");
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _process = p;
            _runningFolder = s.Folder;
            _timer.Start();
            UpdateEnabled();
            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            Log(Lang.Text("Server.Host.Error.StartFailed") + "：" + ex.Message);
            ModBase.Log(ex, "启动服务端失败");
        }
    }

    private async void BtnStop_Click(object sender, MouseButtonEventArgs e)
    {
        var p = _process;
        if (p is null || p.HasExited) return;
        try
        {
            p.StandardInput.WriteLine("stop");
            p.StandardInput.Flush();
            Log("› stop");
        }
        catch
        {
            // ignore
        }
        try
        {
            using var cts = new CancellationTokenSource(8000);
            await p.WaitForExitAsync(cts.Token);
        }
        catch
        {
            // 超时或已退出
        }
        try
        {
            if (!p.HasExited)
            {
                Log(Lang.Text("Server.Host.Error.KillTimeout"));
                p.Kill(true);
            }
        }
        catch
        {
            // ignore
        }
        Poll();
    }

    private void Poll()
    {
        var p = _process;
        if (p is null)
        {
            _timer.Stop();
            return;
        }
        if (!p.HasExited) return;
        _timer.Stop();
        var code = 0;
        try { code = p.ExitCode; } catch { /* ignore */ }
        Log($"服务端进程已退出（退出码 {code}）。");
        _process = null;
        _runningFolder = null;
        _onlinePlayers.Clear();
        try { p.Dispose(); } catch { /* ignore */ }
        UpdateEnabled();
    }

    private void BtnOpenFolder_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        var dir = ModServerHost.GetDir(_selected);
        try { Directory.CreateDirectory(dir); } catch { /* ignore */ }
        ModBase.OpenExplorer(dir);
    }

    private void BtnOpenMods_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        var dir = Path.Combine(ModServerHost.GetDir(_selected), ModServerHost.IsModLoader(_selected.Type) ? "mods" : "plugins");
        try { Directory.CreateDirectory(dir); } catch { /* ignore */ }
        ModBase.OpenExplorer(dir);
    }

    private void BtnDelete_Click(object sender, MouseButtonEventArgs e)
    {
        if (_selected is null) return;
        if (IsRunningRightNow && _runningFolder == _selected.Folder)
        {
            Log(Lang.Text("Server.Host.Error.StopFirst"));
            return;
        }
        var dir = ModServerHost.GetDir(_selected);
        if (ModMain.MyMsgBox($"确定要删除服务器「{_selected.Name}」吗？\n\n将删除整个文件夹：\n{dir}\n\n该操作无法恢复。", "删除服务器", button1: "删除", button2: Lang.Text("Common.Action.Cancel"), isWarn: true) != 1)
            return;
        try
        {
            var folder = _selected.Folder;
            Directory.Delete(dir, true);
            // 同时也移除 JSON 里可能存在的残留
            var json = Path.Combine(ModServerHost.BaseDir, folder, "server.json");
            if (File.Exists(json)) File.Delete(json);
            Log($"已删除服务器「{_selected.Name}」。");
            RebuildList();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "删除服务端失败");
            Log("删除失败：" + ex.Message);
        }
    }
}
