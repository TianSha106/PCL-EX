**简体中文** | [English](README-EN.md) | [繁體中文](README-ZH_TW.md)

<div align="center">

<img src="Plain Craft Launcher 2/Images/icon.png" alt="Logo" width="96" height="96">

# PCL EX

[![Stars](https://img.shields.io/github/stars/TianSha106/PCL-EX?style=for-the-badge&labelColor=444444&color=eac54f&logo=github)](https://github.com/TianSha106/PCL-EX)
![GitHub Release](https://img.shields.io/github/v/release/TianSha106/PCL-EX?label=release&style=for-the-badge&logo=github&labelColor=444444)
![GitHub Downloads](https://img.shields.io/github/downloads/TianSha106/PCL-EX/total?style=for-the-badge&labelColor=444444&color=2ea44f)

**当前版本：3.01.3 Beta（3.01.3-beta）**

[⬇️ 下载 PCL EX 3.01.3 Beta](https://github.com/TianSha106/PCL-EX/releases/tag/v3.01.3-beta) ｜
[☁️ 蓝奏云下载](https://tiansha106.lanzouw.com/b014xrmvch)（密码：`pclex`） ｜
[🌐 项目主页](https://tiansha106.github.io/PCL-EX/) ｜
[🏠 作者主页](https://tiansha106.github.io/)

[提交问题](https://github.com/TianSha106/PCL-EX/issues) ｜
[上游项目 PCL](https://github.com/Meloong-Git/PCL) ｜
[PCL 社区版 PCL CE](https://github.com/PCL-Community/PCL2-CE) ｜
[更新日志](https://github.com/TianSha106/PCL-EX/releases)

</div>

## 📖 简介

PCL EX（Plain Craft Launcher EX）是基于 [PCL](https://github.com/Meloong-Git/PCL) 与 [PCL CE](https://github.com/PCL-Community/PCL2-CE) 二次开发的独立版本，在保留原版完整功能的基础上，补齐了一些上游尚未提供的功能，并针对日常使用做了体验上的改造。

PCL EX 与上游的版本号并非严格对应，问题请通过[本仓库](https://github.com/TianSha106/PCL-EX/issues)反馈。

**交流群：** [599620549](https://qm.qq.com/q/PNQA4Md8wc)

## ✨ 相对上游的主要改动

### 模组

- **模组关系（Jar-in-Jar）**：解析 `fabric.mod.json` / `quilt.mod.json` / `mods.toml` / `mcmod.info`，递归展开内嵌模组，列出前置（含版本范围与是否已安装）、可选前置、不兼容项与内嵌结构；缺少前置且能在 Modrinth 找到时，可直接跳到启动器内的模组下载页。
- **辅助优化模组一键下载**：选择 Forge / NeoForge / Fabric 后可自动补装对应的优化与辅助模组建（Sodium、Iris、Embeddium、Oculus、Tweakerge、MaFgLib、MaLiLib、Tweakeroo、Zume 等），并按加载器精确分组；镜像不可用时自动回落。
- **模组加载器列表**：修复 Quilt 版本列表获取失败，官方源与 BMCLAPI 双源。

### 联机

- **陶瓦联机（Terracotta）**：联机大厅侧边栏新增「陶瓦联机」，支持加入陶瓦大厅编号，也能**直接创建房间**并生成编号分享给朋友。
- 修复未配置联机服务器时反复弹出红色报错的问题。
- **服务器（本机开服）**：联机 → 服务器，支持原版、Paper、Purpur、Folia、Fabric、Forge 与 NeoForge 服务端：可配置端口、内存、最大玩家数、难度、正版验证与 PvP，支持启动 / 停止 / 删除、打开目录与实时控制台。服务端的「模组 / 插件」卡会按加载器显示「下载模组…」或「下载插件…」，跳转到对应下载页并直接保存到服务端目录（原版未装加载器时整卡置灰）；新增「在线玩家」卡实时显示在线人数与玩家名。
- **插件下载**：下载页侧栏新增「插件」页，支持 Modrinth 与 CurseForge 插件检索（Bukkit / Paper / Spigot / Folia / Purpur / Sponge 等加载器）。详情页按服务端加载器筛选版本，同一文件不再按加载器重复显示。
- **模组详情接入 MC 百科**：详情页显示 MC 百科的收录信息与简介。

### 界面与个性化

- **玻璃 / 磨砂外观**：按钮与卡片整体切换为玻璃（半透明）或磨砂（不透明浅底）风格，全局生效。
- **页面切换动画**：可在「默认」（原版轻量上浮）与「丝滑」（右下角飞入 + 渐显）之间切换。
- **哲风壁纸**：改为启动器内置页面（设置 → 哲风壁纸），卡片网格浏览，支持名称搜索、15 个主题筛选、分页加载，下载优先取原图。
- **字体设置**：支持按名称搜索字体，一键筛选界面字体与 MOTD 字体。
- 「开始下载」按钮始终居中，辅助模组按钮不再把主按钮挤到一边。

### 音乐

- **网易云音乐下载**：设置 → 音乐下载，支持歌名搜索、粘贴分享链接或直接输入歌曲 ID，列表带封面与时长，可试听、可下载；下载自动改名「歌名 - 歌手 [歌曲ID].mp3」并立即加入背景音乐列表。
- **音乐主页（3D 歌词）**：主页预设新增「音乐主页」，按当前背景音乐的歌名或文件名中的歌曲 ID 从网易云拉取歌词，以透视滚动方式播放，当前行高亮、上下行按距离缩放淡出。

### 其它

- **更新**：改用 GitHub Releases 作为更新源，发版后自动提示新版本；修复因版本号前导零导致「无法获取最新版本信息」的问题。当前为 Beta 版，需要在「设置 → 软件更新 → 更新通道」里选「测试版 / Beta」才能收到该版本。
- **登录**：创建档案时可直接选择离线登录或第三方登录，不必先登录一次正版账号。
- **多语言**：内置简体中文、繁體中文、English、Français、日本語。
- **可与 PCL CE 同时运行**：本地数据、缓存与单实例锁使用独立目录，两个启动器可同时打开。
- **图标**：小图标为 EX 标志，中/大图标显示完整 Logo。

## 🆕 更新日志

### 3.01.3 Beta（3.01.3-beta）

- **联机页新增「服务器」**（原「开服」）：在本机创建并管理 Minecraft 服务端，支持原版、Paper、Purpur、Folia、Fabric、Forge 与 NeoForge；可配置端口、内存、最大玩家数、难度、正版验证与 PvP，支持启动 / 停止 / 删除、打开目录与实时控制台。
- **服务端模组 / 插件联动下载**：「模组 / 插件」卡里的按钮按服务端加载器显示「下载模组…」或「下载插件…」，跳转到对应下载页（已按服务端版本与加载器筛选好），下载的文件直接保存到该服务端的 mods / plugins 目录；原版服务端未安装加载器时整个卡片置灰不可用。
- **服务器「在线玩家」**：新增卡片，实时显示在线人数与玩家名称。
- **插件下载**：下载页侧栏新增「插件」页，支持 Modrinth 与 CurseForge 插件搜索，按 Bukkit / Paper / Spigot / Folia / Purpur / Sponge 等加载器筛选版本；同一文件不会再按加载器重复显示；CurseForge 插件的加载器为 Bukkit。
- **模组详情接入 MC 百科**：显示 MC 百科的收录信息与简介。
- **辅助优化模组调整**：移除 Continuity；附魔描述的前置按版本自动分流（Bookshelf 1.21.1 及以下 / Prickle 1.21.1+）。
- **工具页新增「AI 模组」**：占位入口。
- **下载新歌后自动播放新歌**；修复插件下载页的空引用与加载器筛选问题。

### 3.01.2-fix Beta（3.01.2-fix-beta）

- **修复 3.01.1 打开「软件更新」页卡死**：更新按钮状态刷新改为异步并防重入，不再阻塞 UI 线程；更新日志链接指向本仓库 Releases。
- **下载歌曲后自动刷新背景音乐**：下载完成即刷新列表并开始播放。
- **网易云拿不到外链时的兜底**：按歌名到歌曲宝（gequbao.com）查找可下载链接；都失败则提示「没有找到合适的歌曲外链，下载失败」。
- **兼容旧款 Windows 10**：软件渲染下跳过页面渐显/位移动画与音乐主页的模糊、阴影，避免页面打不开或卡顿。
- **哲风壁纸**：默认展示官网首页推荐，支持关键词搜索，识别并支持下载动态壁纸（MP4）。

## 💻 支持平台

| 操作系统 | 支持情况 | 环境要求 |
| --- | --- | --- |
| Windows 10 1809 (17763) 或更高 | ✅ 完整支持 | .NET 10 Desktop Runtime |
| Windows 8 – Windows 10 1809 | ⚠️ 理论可用，社区支持 | .NET 10 Desktop Runtime |
| Windows 7 或更低 | ❌ 不支持 | / |
| macOS / Linux | ⚠️ 仅可交叉编译 | .NET 10 SDK |

## 🛠️ 构建

```bash
git clone https://github.com/TianSha106/PCL-EX.git
cd PCL-EX
dotnet publish "Plain Craft Launcher 2/Plain Craft Launcher 2.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:PublishReadyToRun=false
```

产物位于 `Plain Craft Launcher 2/bin/Release/net10.0-windows/win-x64/publish/`。

需要 .NET 10 SDK；ARM64 平台把 `-r win-x64` 换成 `-r win-arm64` 即可。

## 🔒 许可证

- 本项目新增与修改的代码以 [Apache License 2.0](LICENSE) 分发。
- `Plain Craft Launcher 2/` 目录中源自上游 PCL 的代码仍遵循其自带的 [《PCL 分发有限许可》](Plain%20Craft%20Launcher%202/LICENCE)；本项目不对该部分重新授权。

## ❤️ 鸣谢

- [PCL](https://github.com/Meloong-Git/PCL)（龙腾猫跃）与 [PCL CE 社区版](https://github.com/PCL-Community/PCL2-CE)：本项目的基础。
- [EasyTier](https://github.com/EasyTier/EasyTier) 与陶瓦联机：联机能力。
- [Modrinth](https://modrinth.com/)、[BMCLAPI](https://bmclapi2.bangbang93.com/)：模组与版本数据。
- [哲风壁纸](https://haowallpaper.com)：壁纸来源。
- 以及所有为 PCL 生态做出贡献的开发者。

---

<div align="center">

如果这个项目对你有帮助，欢迎点一个 ⭐ Star。

</div>
