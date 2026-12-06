<p align="center">
  <img src="assets/icon.png" width="128" height="128" alt="EZ-Go Gamer Icon" />
</p>

<h1 align="center">EZ-Go Gamer</h1>

<p align="center">
  <strong>一款极致轻巧的 Windows 主机风格便携本地游戏启动器 (~1.5 MB)</strong><br />
  <em>A lightweight (~1.5 MB) portable console-style local PC game launcher for Windows.</em>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6?style=flat-square&logo=windows" alt="Windows" />
  <img src="https://img.shields.io/badge/Size-~1.5%20MB%20Portable-22c55e?style=flat-square" alt="Portable" />
  <img src="https://img.shields.io/badge/Tech-C%23%20%2B%20WebView2-512BD4?style=flat-square" alt="C# + WebView2" />
  <img src="https://img.shields.io/badge/License-MIT-f59e0b?style=flat-square" alt="MIT License" />
</p>

---

## 📸 界面预览 / Screenshots

<p align="center">
  <img src="assets/screenshot-home.png" width="100%" alt="EZ-Go Gamer Home Screen" />
</p>

<p align="center">
  <img src="assets/screenshot-trophies.png" width="100%" alt="EZ-Go Gamer Trophy & Playtime Stats" />
</p>

---

## ✨ 核心特性 / Highlights

- **极致轻巧绿色便携（~500 KB 压缩包）**：基于原生 C# (.NET Framework) 与 Windows 内置 Edge WebView2 引擎，不打包臃肿的 Electron 运行时，解压即用、绝不在后台释放隐藏 DLL。
- **主机级沉浸主页 UI + 4 套主题 + 中英双语**：
  - 横向圆角游戏瓷贴栏，选中自动放大与柔光描边，支持 **最近游玩 / 游玩时长 / 名称** 一键排序。
  - **全屏最底层高清海报 + 四周边缘柔光虚化**，切换游戏平滑交叉淡入淡出。
  - **动态官方预告片视频背景**：自动读取目录 `steam_appid.txt` 或按游戏名匹配 Steam 公开元数据（也支持在编辑窗口**手动输入 Steam AppID 一键拉取海报与预告片**），选中停留约 1.8 秒后在全屏羽化背景中静音预览官方预告片（按 `M` 开关声音）。
  - 内置 **深海蓝 / 赛博极光紫 / 暗夜极简黑 / 赤焰红曜** 4 套视觉主题，支持顶部栏一键切换 **简体中文 / English**。
- **多磁盘多目录扫描**：除主游戏目录外，可在设置中添加任意数量的附加游戏目录，统一聚合管理。
- **自动检查 GitHub 新版本**：内置非侵入式版本更新检测，发现新 Release 时顶部显示绿色更新提示，一键直达下载页。
- **键鼠 + 手柄全适配**：支持键盘方向键、鼠标滚轮以及 Xbox / 通用手柄直连操作。
- **本地存档快照与一键回档**：自动识别常见本地存档目录（`PortableData` / `Saves` / `AppData\LocalLow` / `Local` / `Roaming`），支持自定义备注一键压缩备份、一键回档（回档前自动保护性备份防坏档）。
- **游玩统计与本地奖杯墙**：自动记录游玩时长、启动次数、最近 7 天趋势图、最常玩排行与 8 枚本地成就奖杯。
- **主机氛围背景音乐（BGM）**：内置柔和的 Web Audio 主机环境音景，并支持为每款游戏单独设置本地 `.mp3 / .wav / .ogg` 主题曲。
- **高度可定制**：支持手动修改游戏名称/启动项/启动参数、更换本地高清封面与壁纸、收藏置顶、添加电脑任意位置的自定义游戏。

---

## 🚀 快速使用 / Quick Start

> 📖 **新手必看**：查看完整图文功能指南 → **[EZ-Go Gamer 完整使用教程 (docs/GUIDE.md)](docs/GUIDE.md)**（软件内也内置了 4 步交互式新手引导，随时按 `F1` 打开）

1. 前往 **[Releases](https://github.com/kk-chill/EZ-Go-Gamer/releases)** 页面下载最新版的 `EZ-Go-Gamer-win-x64.zip`。
2. 解压后运行 `EZ-Go-Gamer.exe`（可放在任意位置，然后在右上角「设置」中指定你的本地游戏总目录；也可直接解压到游戏目录中）。
3. 启动后自动扫描全部子文件夹中的游戏、提取高清图标与海报！

> **系统要求**：Windows 10 / 11 (64-bit)，系统自带 Microsoft Edge WebView2 Runtime（Win11 默认已预装）。
>
> **安全说明**：本项目 100% 开源，Release 压缩包由 [GitHub Actions](.github/workflows/release.yml) 从公开源码自动编译并附带 `.sha256` 校验文件，内含的 3 个 WebView2 DLL 均保留微软官方数字签名。由于个人开源项目未使用商业付费代码签名证书，首次运行时 Windows SmartScreen 可能出现常规未知发布者提示，点击「更多信息 -> 仍要运行」即可，或按下方步骤自行从源码编译。

---

## 🎮 快捷键与手柄操作 / Controls

| 操作 | 键盘 | 手柄 |
| --- | --- | --- |
| 切换游戏瓷贴 | `←` / `→` 或 `A` / `D` 或 滚轮 | 十字键 / 左摇杆 |
| 启动当前游戏 | `Enter` 或 `Space` | `A` / 确认键 |
| 切换「游戏 / 媒体与工具」分区 | `Tab` | `LB` / `RB` |
| 搜索游戏库 | `/` 或 `Ctrl + F` | `Y` |
| 开关预告片声音 | `M` | — |
| 刷新扫描目录 | `F5` | — |
| 全屏 / 窗口切换 | `F11` | — |
| 关闭弹窗 | `Esc` | `B` / 返回键 |

---

## 🛠️ 从源码编译 / Build from Source

无需安装 Visual Studio 或额外的 .NET SDK，直接使用 Windows 自带工具一行命令即可编译出单文件 `.exe`：

```powershell
git clone https://github.com/kk-chill/EZ-Go-Gamer.git
cd EZ-Go-Gamer
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

编译产物位于 `dist\EZ-Go-Gamer\` 及 `dist\EZ-Go-Gamer-win-x64.zip`。

---

## 📁 项目结构 / Project Structure

```text
EZ-Go-Gamer/
├── assets/
│   ├── icon.png             # README 展示图标
│   └── app.ico              # Windows 多分辨率程序图标
├── scripts/
│   └── build.ps1            # 一键拉取依赖、编译便携包并生成 SHA256
├── src/
│   ├── AssemblyInfo.cs      # Windows 程序集版本与元数据信息
│   ├── app.manifest         # Win10/11 DPI 感知与 asInvoker 权限清单
│   ├── Program.cs           # 标准 WinForms 入口
│   ├── LauncherForm.cs      # WinForms + WebView2 宿主与 JS 桥接
│   ├── GameScanner.cs       # 智能游戏目录扫描与配置持久化
│   ├── PosterFetcher.cs     # Steam 公开元数据海报与预告片缓存
│   ├── SaveManager.cs       # 本地存档检测、快照打包与回档管理
│   ├── IconExtractor.cs     # Windows Shell 高清 Jumbo 图标提取
│   └── ui.html              # 主机风格前端界面（CSS/JS/WebAudio）
├── .github/workflows/
│   └── release.yml          # GitHub Actions 自动编译与发版
├── LICENSE                  # MIT 开源协议
└── README.md
```

---

## 📄 开源协议与免责声明 / License & Disclaimer

本项目基于 **[MIT License](LICENSE)** 开源。

- 本项目为个人独立开发的本地 PC 游戏启动器工具，不包含、亦不分发任何受版权保护的游戏文件、海报图片或商业素材。
- 界面布局仅为主机大屏交互风格的通用设计实现，与 Sony Interactive Entertainment、Valve Corporation 或任何游戏发行商无官方关联。
