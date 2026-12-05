# PCL EX 3.01.1 新增功能说明

> Plain Craft Launcher Extend Xtra（PCL EX）基于 PCL CE 源码构建的扩展版本。
> 版本：3.01.1（代码 601）　源码仓库：https://github.com/TianSha106/Plain-Craft-Launcher-Extend-Xtra

本版本在原有启动器基础上新增了以下四项功能。

## 1. 独立的「联机」标签页

- 标题栏新增第 5 个标签「联机」，图标为 Wifi。
- 点击进入后左侧导航包含：
  - **联机大厅**：即原「工具 → 联机大厅」，用于进入多人联机房间。
  - **联机设置**：即原「设置 → 联机」，用于 EasyTier 等联机参数配置。
- 原「工具」页现在只保留工具集合，原「设置」页不再包含联机项。

## 2. Minecraft 下载页版本号搜索

- 「下载 → Minecraft」合并安装页的版本列表顶部新增搜索框。
- 输入版本号（如 `1.20`）即可实时过滤出所有匹配版本，覆盖正式版、快照、预发布、愚人节版本。
- 搜索不区分大小写；清空搜索框恢复完整列表；无匹配时显示「没有找到匹配的版本」。

## 3. 哲风壁纸浏览

- 「设置 → 个性化 → 背景图片/视频」卡片新增「哲风壁纸浏览」按钮。
- 点击弹出内置浏览窗口，以缩略图网格展示哲风壁纸（hallwallpaper.com）内容。
- 支持「加载更多」翻页；点击任意壁纸即可下载原图到 `PCL\Pictures\` 并自动加入背景候选。
- 若网络或页面解析失败，会自动回退为用默认浏览器打开哲风壁纸官网。

## 4. 一键下载优化及辅助模组

- 「下载 → Minecraft」安装页的「开始下载」旁新增按钮「下载版本和对应优化和辅助模组」。
- 在完成 Minecraft 版本 + 加载器安装后，自动从 Modrinth 下载适配该版本与加载器的优化及辅助模组到实例的 `mods` 文件夹：
  - **通用**：实体渲染机制优化、铁氧体磁芯、苹果皮、JEI、现代化修复、Continuity、玉、动态FPS、鼠标手势、附魔描述、Xaero 的小地图、Xaero 的世界地图、ImmediatelyFast、键位冲突显示（含前置 Searchables）。
  - **Forge / NeoForge**：Embeddium、Oculus（NeoForge 为 NeoOculus）、Tweakerge（含前置 MaFgLib）、Zume。
  - **Fabric**：Sodium、Iris Shaders、Tweakeroo（含前置 MaLiLib）、Zoomify。
- 若某模组没有对应版本会自动跳过；若全部模组都没有适配版本，则提示「该版本没有优化及辅助模组」。

## 构建与运行

- 技术栈：.NET 10 / WPF / C#。
- 源码根目录执行：
  ```powershell
  dotnet publish "Plain Craft Launcher 2\Plain Craft Launcher 2.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=false -o "Plain Craft Launcher 2\bin\Release\net10.0-windows\win-x64\publish"
  ```
- 输出为单文件自包含程序，无需额外安装 .NET 运行时。

## 兼容性说明

配置目录、加密密钥、管道前缀、AUMID 等底层标识仍沿用原有值，以保证与旧版配置和数据兼容。
