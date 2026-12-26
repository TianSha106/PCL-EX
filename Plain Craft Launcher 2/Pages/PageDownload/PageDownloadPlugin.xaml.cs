namespace PCL;

/// <summary>
///     插件下载页：复用资源搜索页（PageComp），类型为插件，支持 Paper / Spigot / Bukkit / Folia / Purpur / Sponge 平台筛选。
/// </summary>
public partial class PageDownloadPlugin
{
    public PageDownloadPlugin()
    {
        InitializeComponent();
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Paper", Tag = ((int)ModComp.CompLoaderType.Paper).ToString() });
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Spigot", Tag = ((int)ModComp.CompLoaderType.Spigot).ToString() });
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Bukkit", Tag = ((int)ModComp.CompLoaderType.Bukkit).ToString() });
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Folia", Tag = ((int)ModComp.CompLoaderType.Folia).ToString() });
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Purpur", Tag = ((int)ModComp.CompLoaderType.Purpur).ToString() });
        Content.ComboSearchLoader.Items.Add(new MyComboBoxItem { Content = "Sponge", Tag = ((int)ModComp.CompLoaderType.Sponge).ToString() });
    }
}
