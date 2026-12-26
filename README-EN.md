[简体中文](README.md) | **English** | [繁體中文](README-ZH_TW.md)

<div align="center">

<img src="Plain Craft Launcher 2/Images/icon.png" alt="Logo" width="96" height="96">

# PCL EX

[![Stars](https://img.shields.io/github/stars/TianSha106/PCL-EX?style=for-the-badge&labelColor=444444&color=eac54f&logo=github)](https://github.com/TianSha106/PCL-EX)
![GitHub Release](https://img.shields.io/github/v/release/TianSha106/PCL-EX?label=release&style=for-the-badge&logo=github&labelColor=444444)

**Version 3.01.3 Beta (3.01.3-beta)**

[⬇️ Download 3.01.3 Beta](https://github.com/TianSha106/PCL-EX/releases/tag/v3.01.3-beta) ｜
[☁️ Lanzou Cloud](https://tiansha106.lanzouw.com/b014xrmvch) (password: `pclex`) ｜
[🌐 Website](https://tiansha106.github.io/PCL-EX/)

</div>

## Introduction

PCL EX (Plain Craft Launcher EX) is an independent fork built on top of [PCL](https://github.com/Meloong-Git/PCL) and [PCL CE](https://github.com/PCL-Community/PCL2-CE). It keeps the full feature set of upstream and adds features and quality-of-life improvements.

Version numbers do not strictly match upstream. Please report issues in [this repository](https://github.com/TianSha106/PCL-EX/issues).

## Highlights

- **Mod relations (Jar-in-Jar)** — parses `fabric.mod.json` / `quilt.mod.json` / `mods.toml` / `mcmod.info`, expands embedded mods recursively, and lists required/optional dependencies, conflicts and embedded structure. Missing dependencies can jump straight to the in-launcher Modrinth download page.
- **One-click optimization mods** — after choosing Forge / NeoForge / Fabric, downloads the matching Sodium / Iris / Embeddium / Oculus / Tweakerge / MaFgLib / MaLiLib / Tweakeroo / Zume set, grouped by loader, with mirror fallback.
- **Quilt loader list fixed** — official meta plus BMCLAPI mirror.
- **Terracotta multiplayer** — join Terracotta lobby codes and create your own room from the launcher.
- **Local servers** — Multiplayer → Servers: create and manage a Vanilla, Paper, Purpur, Folia, Fabric, Forge or NeoForge server locally (port, memory, max players, difficulty, online-mode, PvP, start/stop/delete, live console). The server's mods/plugins card jumps to the matching download page and saves files straight into the server directory; an "Online players" card shows who is online.
- **Plugin downloads** — a new "Plugins" page in Download, backed by Modrinth and CurseForge with server loaders (Bukkit / Paper / Spigot / Folia / Purpur / Sponge). Version lists are filtered by loader without duplicating the same file.
- **MCMod wiki on mod details** — shows the MCMod.info listing and introduction.
- **Glass / frosted appearance** — applies to buttons and cards globally.
- **Page transition animation** — `Default` (original soft rise) or `Smooth` (fly in from bottom-right with fade).
- **NetEase music download** — Settings → Music Download: search by name, paste a share link or a song ID, preview and download; files are named Title - Artist [songId].mp3 and show up in the background music list immediately.
- **Music homepage with 3D lyrics** — a new homepage preset fetches lyrics from NetEase by the current track's name or the song ID embedded in the file name and scrolls them in perspective, highlighting the current line.
- **Haowallpaper browsing** — now an in-launcher page (Settings → HaoWallpaper): card grid with name search, theme filter, paging, original image download.
- **Font search** — filter UI & MOTD fonts by name.
- **Updates via GitHub Releases**, with the invalid-semver bug fixed.
- **Login** — offline or third-party profiles can be created without a Microsoft account first.
- **i18n** — Simplified Chinese, Traditional Chinese, English, Français, 日本語.
- **Runs alongside PCL CE** — separate local data, cache and single-instance lock.

## Changelog

### 3.01.3 Beta (3.01.3-beta)

- **"Servers" page in Multiplayer** (formerly "Open server"): create and manage a local Minecraft server — Vanilla, Paper, Purpur, Folia, Fabric, Forge or NeoForge — with port, memory, max players, difficulty, online-mode and PvP settings, start/stop/delete, folder shortcuts and a live console.
- **Server mods/plugins download link**: the mods/plugins card shows "Download mods…" or "Download plugins…" depending on the server loader, opens the matching download page pre-filtered by that server's version and loader, and stores downloaded files directly in the server's mods / plugins folder. For a Vanilla server without a loader the whole card is greyed out.
- **Online players**: a new card shows the online count and player names in real time.
- **Plugin downloads**: a new "Plugins" page in Download with Modrinth and CurseForge plugin search, server-loader filters (Bukkit / Paper / Spigot / Folia / Purpur / Sponge) and no duplicated files caused by loaders; CurseForge plugins use the Bukkit loader.
- **MCMod wiki integration** on mod details (listing info and introduction).
- **Optimization mods**: Continuity removed; Enchantment Descriptions dependencies are picked by version (Bookshelf for ≤1.21.1 / Prickle for 1.21.1+).
- **New "AI Mods" placeholder** in Tools.
- **Newly downloaded songs start playing automatically**; fixed null references and loader filters on the plugin download pages.

### 3.01.2-fix Beta (3.01.2-fix-beta)

- **Fixed the "Software Update" freeze on 3.01.1**: the update-button state refresh is now async and re-entrancy safe; the changelog link points to this repository's Releases.
- **Auto-refresh background music after a download** completes.
- **Fallback when NetEase has no playable URL**: looks the song up on gequbao.com; if that fails too, reports that no suitable song link was found.
- **Older Windows 10 machines**: software-rendered mode skips the page fade/slide animations and the music homepage blur/shadows so pages always appear.
- **Haowallpaper**: shows the site homepage recommendations by default, supports keyword search, and detects/downloads live wallpapers (MP4).

## Platforms

| OS | Status | Requirement |
| --- | --- | --- |
| Windows 10 1809 (17763)+ | ✅ Full support | .NET 10 Desktop Runtime |
| Windows 8 – 10 1809 | ⚠️ Community support | .NET 10 Desktop Runtime |
| Windows 7 or lower | ❌ Not supported | / |
| macOS / Linux | ⚠️ Cross-compile only | .NET 10 SDK |

## Build

```bash
dotnet publish "Plain Craft Launcher 2/Plain Craft Launcher 2.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:PublishReadyToRun=false
```

## License

- Code added or modified by this project is licensed under the [Apache License 2.0](LICENSE).
- Code under `Plain Craft Launcher 2/` that originates from upstream PCL remains under its own [PCL Distribution Limited License](Plain%20Craft%20Launcher%202/LICENCE).

## Credits

PCL (龙腾猫跃), PCL CE, EasyTier, Modrinth, BMCLAPI, Haowallpaper and all contributors of the PCL ecosystem.
