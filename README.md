<p align="center">
  <img src="assets/icon.png" width="112" alt="EZ-Go Gamer" />
</p>
<h1 align="center">EZ-Go Gamer</h1>
<p align="center">
  把散落在各个磁盘的本地游戏放进一个全屏游戏库，用键鼠或手柄直接启动。<br />
  Browse and launch games across drives from one full-screen Windows library with a keyboard, mouse, or controller.
</p>
<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1769aa" alt="Windows 10 / 11 x64" />
  <img src="https://img.shields.io/badge/Portable%20ZIP-~500%20KB-16836a" alt="Portable ZIP ~500 KB" />
  <img src="https://img.shields.io/badge/C%23-WinForms%20%2B%20WebView2-6950ad" alt="C# + WinForms + WebView2" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-485568" alt="MIT License" /></a>
</p>

## 界面预览 / Screenshots

![主页与游戏选择栏 / Home and game carousel](assets/screenshot-home.png)

![奖杯、游玩趋势与排行 / Trophies, playtime trends and rankings](assets/screenshot-trophies.png)

## 核心特性 / Highlights

**约 500 KB 的便携 ZIP**，用 C#、WinForms 和 WebView2 构建，无需 Electron。解压后即可使用已有的系统运行时，配置与快照保存在当前用户的本地应用数据目录。

The portable ZIP is about 500 KB. It uses the system WebView2 Runtime and ships without Electron. Settings and snapshots stay in your Windows user profile.

| 功能 / Feature | 使用体验 | What you can do |
| --- | --- | --- |
| 游戏库 / Library | 扫描多个磁盘，也可单独添加启动程序。按标签筛选、收藏置顶，按最近游玩、时长或名称排序。 | Scan folders across drives or add individual games. Filter by tag, pin favorites and sort by recency, playtime or name. |
| 预览 / Previews | 全屏海报边缘羽化，切换时淡入淡出。有片源时，选中约 1.8 秒后静音串流预告片。 | Browse full-screen artwork with feathered edges and crossfades. Available trailers stream muted after a 1.8-second pause. |
| 个性化 / Appearance | 4 套主题，简体中文与英文切换。部分弹窗仍为中文。可为每款游戏指定封面、壁纸和 BGM。 | Choose from four themes and set artwork and music per game. English covers the main controls and tutorial. Some dialogs remain in Chinese. |
| 存档 / Saves | 创建带备注的 ZIP 快照。回档前，启动器会尝试备份非空的存档目录。 | Label and restore local ZIP snapshots. The launcher attempts a safety backup before overwriting existing saves. |
| 统计 / Activity | 查看启动次数、累计时长、近 7 天趋势、前 5 名与 8 枚本地奖杯。 | Track launches and playtime, review the past week, and see your top five games and eight local trophies. |
| 更新 / Updates | 启动后自动检查 GitHub Releases，点击新版提示前往下载页。 | The launcher checks GitHub Releases on startup. Follow the prompt to download updates manually. |

## 快速上手 / Quick start

适用于 Windows 10/11 x64，需要 .NET Framework 和 WebView2 Runtime。<br />
Requires Windows 10 or 11 x64, .NET Framework and the WebView2 Runtime.

1. 在 [Releases](https://github.com/kk-chill/EZ-Go-Gamer/releases) 下载 `EZ-Go-Gamer-win-x64.zip` 和同版本的 `.zip.sha256` 文件。<br />
   Download the ZIP and its matching checksum from the same release.
2. 核对下方 SHA-256，完整解压，保留同目录的 3 个 DLL，运行 `EZ-Go-Gamer.exe`。<br />
   Verify the checksum, extract all four files together and run the EXE.
3. 打开齿轮设置，选择包含各游戏文件夹的父目录，点「保存并刷新」。选中游戏，按 `Enter`。<br />
   Open Settings, choose the parent folder of your game folders, then click **保存并刷新** (Save and refresh). Select a game and press `Enter`.

[完整操作手册 / User guide (中文)](docs/GUIDE.md) · `F1` 打开内置双语教程 / Open the bilingual walkthrough.

### 功能对比 / Automatic vs. manual setup

| 场景 / Task | 自动 / Automatic | 手动 / Manual |
| --- | --- | --- |
| 收录 / Add games | 每个符合条件的一级子目录选一个主程序 / One launcher per eligible subfolder | `/` →「+ 添加本地游戏」 / Pick an individual file |
| 素材 / Artwork | 读取 `steam_appid.txt` 或搜索 Steam 商店 / Read the local ID or search the store | 在 `•••` 中填 AppID 或选本地图片 / Enter an AppID or choose local art |
| 存档 / Save location | 检查常用目录并按名称匹配 / Check common folders and match names | 「存档快照管理」→「手动指定」 / Bind the exact save folder |

## 操作对照 / Controls

| 操作 / Action | 键鼠 / Keyboard & mouse | 手柄 / Gamepad |
| --- | --- | --- |
| 选择 / Select | `←` `→`、`A` `D`、滚轮或点击 / Wheel or click | 十字键左右或左摇杆水平移动 / D-pad or left stick, left/right |
| 启动或打开 / Launch or open | `Enter`、`Space`、点击已选项 / Click selected tile | `A` / `✕` |
| 分区 / Tabs | `Tab` 切换 / Toggle | `LB` / `L1` → 游戏 Games · `RB` / `R1` → 媒体与工具 Media & Tools |
| 搜索 / Search | `/`、`Ctrl+F` | `Y` / `△` |
| 设置 / Settings | 齿轮或头像 / Gear or avatar | `Start` / `Options` |
| 关闭弹窗 / Dismiss dialog | `Esc` | `B` / `○` |
| 预告片静音 / Toggle trailer audio | `M` | — |
| 教程 / Tutorial | `F1` | — |
| 重新扫描 / Rescan | `F5` | — |
| 全屏切换 / Toggle fullscreen | `F11` | — |

手柄主要用于主页导航，弹窗内的输入与编辑请用键鼠。<br />
Use the controller on the home screen and a keyboard or mouse to edit fields in dialogs.

## 架构 / Architecture

```mermaid
flowchart TD
    UI["ui.html · WebView2"] <-->|JSON| Host["LauncherForm · WinForms"]
    Host --> Scan["GameScanner"]
    Scan --> Icons["IconExtractor"]
    Scan <--> Config["config.json"]
    Host --> Art["PosterFetcher"]
    Art --> Store["Steam Store"]
    Art --> Cache["posters · Images and trailer URLs"]
    UI --> Stream["HLS / MP4 stream"]
    Host --> Saves["SaveManager"]
    Saves <--> Files["Save folders and ZIP snapshots"]
    Host --> Game["Game process"]
    Host --> Updates["GitHub Releases API"]
```

## 从源码编译 / Build from source

在 Windows x64 上，从仓库根目录运行 [构建脚本](scripts/build.ps1)。脚本使用 .NET Framework 4.x 的 64 位 `csc.exe`。缺少缓存时会下载 WebView2 SDK `1.0.4370.26` 和 hls.js `1.5.17`。

Run this from the repository root on Windows x64 with the 64-bit .NET Framework 4.x compiler available. The script downloads missing dependencies into `.build_cache/`.

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

> **注意 / Caution**<br />
> 脚本会递归删除并重建输出目录，包括用 `-OutDir` 指定的目录。请使用专用空目录。<br />
> The script deletes and recreates the output directory, including a custom `-OutDir`. Use a dedicated build folder.

| 默认输出 / Default output | 内容 / Contents |
| --- | --- |
| `dist\EZ-Go-Gamer\` | `EZ-Go-Gamer.exe` 与 3 个 WebView2 DLL / EXE and three companion DLLs |
| `dist\EZ-Go-Gamer-win-x64.zip` | 便携包 / Portable archive |
| `dist\EZ-Go-Gamer-win-x64.zip.sha256` | ZIP 校验值 / Archive checksum |

[发布工作流](.github/workflows/release.yml) 支持手动触发和推送 `v*` 标签。仅在 `refs/tags/v` 开头的引用上发布 Release。<br />
The workflow uploads both artifacts on manual runs and `v*` tag pushes. It publishes a release only for matching tag refs.

### 项目结构 / Repository layout

```text
EZ-Go-Gamer/
├── .github/
│   ├── ISSUE_TEMPLATE/
│   │   ├── bug_report.md
│   │   └── feature_request.md
│   ├── pull_request_template.md
│   └── workflows/release.yml
├── assets/
│   ├── app.ico
│   ├── icon.png
│   ├── screenshot-home.png
│   └── screenshot-trophies.png
├── docs/GUIDE.md
├── scripts/build.ps1
├── src/
│   ├── app.manifest
│   ├── AssemblyInfo.cs
│   ├── Program.cs
│   ├── LauncherForm.cs
│   ├── GameScanner.cs
│   ├── IconExtractor.cs
│   ├── PosterFetcher.cs
│   ├── SaveManager.cs
│   └── ui.html
├── .gitattributes
├── .gitignore
├── LICENSE
└── README.md
```

## 下载校验 SmartScreen SHA-256

在下载目录打开 PowerShell，比较第一行命令输出的哈希与第二行显示的首段字符，忽略大小写。<br />
Run both commands in the download folder. Compare the hash with the first field in the checksum file, ignoring case.

```powershell
(Get-FileHash .\EZ-Go-Gamer-win-x64.zip -Algorithm SHA256).Hash
Get-Content .\EZ-Go-Gamer-win-x64.zip.sha256
```

构建脚本没有为启动器签名，SmartScreen 可能提示未知发布者。校验值只能核对文件完整性。来源不明或哈希不一致时，请勿运行。<br />
The build script does not sign the launcher, so SmartScreen may flag an unknown publisher. A matching hash checks file integrity only. Do not run a file from an untrusted source or one with a mismatched hash.

## 许可与声明 / License & disclaimer

[MIT License](LICENSE) © 2026 EZ-Go Gamer Contributors。项目独立开发，便携包不含游戏。请仅使用有权使用的游戏与素材，第三方内容的权利归各自权利人所有。

EZ-Go Gamer is an independent project distributed under the MIT License. No games are bundled. Use only games and media you have permission to use. Third-party content belongs to its respective owners.
