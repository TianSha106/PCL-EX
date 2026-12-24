[简体中文](README.md) | [English](README-EN.md) | **繁體中文**

<div align="center">

<img src="Plain Craft Launcher 2/Images/icon.png" alt="Logo" width="96" height="96">

# PCL EX

[![Stars](https://img.shields.io/github/stars/TianSha106/PCL-EX?style=for-the-badge&labelColor=444444&color=eac54f&logo=github)](https://github.com/TianSha106/PCL-EX)
![GitHub Release](https://img.shields.io/github/v/release/TianSha106/PCL-EX?label=release&style=for-the-badge&logo=github&labelColor=444444)

**目前版本：3.01.2-fix Beta（3.01.2-fix-beta）**

[⬇️ 下載 PCL EX 3.01.2-fix Beta](https://github.com/TianSha106/PCL-EX/releases/tag/v3.01.2-fix-beta) ｜
[☁️ 藍奏雲下載](https://tiansha106.lanzouw.com/b014xrmvch)（密碼：`pclex`） ｜
[🌐 專案首頁](https://tiansha106.github.io/PCL-EX/)

</div>

## 簡介

PCL EX（Plain Craft Launcher EX）是基於 [PCL](https://github.com/Meloong-Git/PCL) 與 [PCL CE](https://github.com/PCL-Community/PCL2-CE) 二次開發的獨立版本，在保留上游完整功能的基礎上，補齊了一些上游尚未提供的功能，並針對日常使用做了體驗改造。

版本號與上游並非嚴格對應，問題請透過[本倉庫](https://github.com/TianSha106/PCL-EX/issues)回饋。

## 主要改動

- **模組關係（Jar-in-Jar）**：解析 `fabric.mod.json` / `quilt.mod.json` / `mods.toml` / `mcmod.info`，遞迴展開內嵌模組，列出前置（含版本範圍與是否已安裝）、可選前置、不相容項目與內嵌結構；缺少前置時可直接跳到啟動器內的模組下載頁。
- **輔助最佳化模組一鍵下載**：選擇 Forge / NeoForge / Fabric 後自動補裝對應的 Sodium、Iris、Embeddium、Oculus、Tweakerge、MaFgLib、MaLiLib、Tweakeroo、Zume 等，依載入器精確分組，鏡像失效時自動回落。
- **Quilt 載入器清單**：官方來源與 BMCLAPI 雙來源。
- **陶瓦聯機（Terracotta）**：可加入陶瓦大廳編號，也能直接建立房間並產生編號分享。
- **玻璃 / 磨砂外觀**：按鈕與卡片全域切換。
- **頁面切換動畫**：`預設`（原版輕微上浮）或 `絲滑`（自右下角飛入並淡入）。
- **網易雲音樂下載**：設定 → 音樂下載，支援歌名搜尋、貼上分享連結或直接輸入歌曲 ID，可試聽與下載；下載後自動改名為「歌名 - 歌手 [歌曲ID].mp3」並立即加入背景音樂清單。
- **音樂主頁（3D 歌詞）**：主頁預設新增「音樂主頁」，依目前背景音樂的歌名或檔名中的歌曲 ID 從網易雲取得歌詞，以透視滾動方式播放，目前行高亮。
- **哲風壁紙**：改為啟動器內建頁面（設定 → 哲風壁紙），卡片網格瀏覽，支援名稱搜尋、15 個主題篩選、分頁載入，下載優先取原圖。
- **字型設定**：可依名稱搜尋介面字型與 MOTD 字型。
- **更新改用 GitHub Releases**，修復版本號前導零導致的「無法取得最新版本資訊」。
- **登入**：建立設定檔時可直接選擇離線或第三方登入，不必先登入正版帳號。
- **多語言**：簡體中文、繁體中文、English、Français、日本語。
- **可與 PCL CE 同時執行**：本機資料、快取與單一實例鎖使用獨立目錄。

## 更新紀錄

### 3.01.2-fix Beta（3.01.2-fix-beta）

- **修復 3.01.1 開啟「軟體更新」頁卡死**：更新按鈕狀態重新整理改為非同步並防止重入。
- **下載歌曲後自動重新整理背景音樂**。
- **網易雲拿不到外鏈時的備援**：依歌名到歌曲寶（gequbao.com）尋找可下載連結，仍失敗則提示沒有找到合適的歌曲外鏈。
- **相容舊款 Windows 10**：軟體轉譯下略過頁面漸顯／位移動畫與音樂主頁的模糊、陰影。
- **哲風壁紙**：預設顯示官網首頁推薦，支援關鍵字搜尋，可辨識並下載動態桌布（MP4）。

## 支援平台

| 作業系統 | 支援情況 | 環境需求 |
| --- | --- | --- |
| Windows 10 1809 (17763) 以上 | ✅ 完整支援 | .NET 10 Desktop Runtime |
| Windows 8 – Windows 10 1809 | ⚠️ 社群支援 | .NET 10 Desktop Runtime |
| Windows 7 或更低 | ❌ 不支援 | / |
| macOS / Linux | ⚠️ 僅可交叉編譯 | .NET 10 SDK |

## 建置

```bash
dotnet publish "Plain Craft Launcher 2/Plain Craft Launcher 2.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:PublishReadyToRun=false
```

## 授權

- 本專案新增與修改的程式碼以 [Apache License 2.0](LICENSE) 釋出。
- `Plain Craft Launcher 2/` 目錄中源自上游 PCL 的程式碼仍遵循其自帶的 [《PCL 分發有限許可》](Plain%20Craft%20Launcher%202/LICENCE)。

## 鳴謝

PCL（龍騰貓躍）、PCL CE、EasyTier、Modrinth、BMCLAPI、哲風壁紙，以及所有為 PCL 生態做出貢獻的開發者。
