# 青笺 · Codex

面向 Windows 的中文 Codex CLI 桌面客户端，用 **C# / WPF** 编写。它把命令行里的会话、流式回复、工作目录、权限确认和长对话交接整理进一个更顺手的桌面界面。

> 当前源码版本：**1.3.0.0**　｜　平台：**Windows x64**　｜　运行时：**.NET Framework 4.8+**

![青笺主页预览](docs/assets/home.png)

<p align="center"><sub>界面预览，图中项目与会话为示例数据</sub></p>

| 自定义主题色 | 水墨竹筏插画 |
| --- | --- |
| ![自定义主题色预览](docs/assets/theme-chat.png) | <img src="docs/assets/ink-raft.png" alt="水墨竹筏插画" width="360"> |

## 功能特性

- **中文桌面聊天界面**：会话历史、流式回复、搜索和续聊，支持 Enter 发送、Shift + Enter 换行。
- **项目与模型切换**：在窗口顶部选择工作目录，在输入区切换厂商、模型、推理档位与权限模式。
- **图片、文件和截图**：支持拖入文件、选择附件与粘贴截图；非图片文件以本地路径引用，由 Codex 按权限读取。
- **任务中追加消息**：任务运行时仍可继续输入。优先通过协议的 `turn/steer` 并入当前回合；不支持时按先发先出顺序排队，停止、断线或交接时保留未发内容。
- **长对话自动交接**：默认在 78 轮或估算约 78 次调用时准备可编辑摘录，下一条消息带着摘录进入新会话，旧记录仍保留。阈值可按需调整或关闭。
- **权限提示**：提供只读、项目读写与完全访问模式；需要确认的操作会显示目录和改动内容。
- **外观定制**：8 套预设主题、色相/饱和度/明度选色、六位十六进制色号、侧栏与主页背景、透明度与磨砂、自定义标志，以及可关闭的轻量动画。
- **水墨视觉**：内置黑白水墨竹筏插画与应用图标，全部由代码绘制，不依赖在线素材。
- **隔离的 Codex 配置**：连接本机 Codex CLI 的 `app-server --stdio`，使用独立的 Codex 配置目录，不混用默认厂商配置。

## 快速开始

### 直接运行

1. 从本仓库下载最新预编译包：[`dist/青笺Codex-1.3-win-x64.zip`](dist/青笺Codex-1.3-win-x64.zip)。
2. 将压缩包**完整解压**到本地文件夹。
3. 确认本机已安装并配置好 Codex CLI 与 Codex Vendor 独立配置（见下方“运行依赖”）。
4. 双击 `QingJian.exe`。左下角显示已连接独立配置后即可使用。

压缩包只包含程序和中文使用说明，**不包含模型、API 密钥、聊天记录、Codex CLI 或第三方厂商工具**。

### 运行依赖

- 64 位 Windows；推荐 Windows 11，.NET Framework 4.8 或更高版本。
- 本机可用的 Codex CLI（开发与验证环境使用 `0.180.0`）。程序会启动 `codex --no-daemon app-server --stdio`。
- 一个独立的 Codex 配置目录，默认 `%USERPROFILE%\.codex-pirten`，其中需要已有 `config.toml` 和可用的模型厂商配置。默认 `openai` 厂商会被拒绝，青笺只连接独立的第三方厂商配置。
- 可选：Codex Vendor 工具目录，用于读取 `presets.json` 和定位其中的 Codex CLI。

> 青笺是本地图形界面，不提供 API 代理。实际可用的模型、额度和数据处理规则由你在 Codex CLI 中配置的厂商决定。

## 从源码构建

仓库只使用 Windows 自带的 .NET Framework 编译器 `csc.exe` 和 WPF，不需要 Visual Studio 或第三方 NuGet 包。

```powershell
# 编译，生成 app\QingJian.exe（同时重新生成图标资源）
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\Build.ps1

# 编译并打包，生成 dist\青笺Codex-<版本>-win-x64.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\Package.ps1
```

可选验证：

```powershell
# 编译仓库自带的测试面板
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\Build.ps1 -Check

# 外观、主题、背景与标志的离线回归测试
.\check\TestPanel.exe appearance

# 校验发布 Zip 与程序、说明、内置图标及离线界面
powershell -NoProfile -STA -ExecutionPolicy Bypass -File .\check\CheckRelease.ps1 -Offline
```

当前 `1.3.0.0` 版本已在 Windows 上完成编译、打包、离线发布包检查和外观回归测试。

## 配置项

从 `1.3.0` 起，原先写死的本机路径已改为环境变量，可直接使用默认值，也可以按自己的环境覆盖。请在启动 `QingJian.exe` 前设置。

| 环境变量 | 作用 | 默认值 |
| --- | --- | --- |
| `QINGJIAN_CODEX_CLI` | 指定 `codex.exe` 的完整路径 | 自动查找 `%LOCALAPPDATA%\Programs\OpenAI\Codex\bin\codex.exe`，再查找 Vendor 工具目录 |
| `QINGJIAN_CODEX_HOME` | 青笺使用的隔离 Codex 配置与历史目录 | `%USERPROFILE%\.codex-pirten` |
| `QINGJIAN_VENDOR_TOOL_DIR` | Codex Vendor 工具目录，用于查找 CLI 与 `presets.json` | `%USERPROFILE%\CodexVendorTool` |
| `QINGJIAN_INITIAL_DIR` | 没有可用最近目录时的初始工作目录 | 用户“文档”目录 |
| `QINGJIAN_DATA_DIR` | 青笺自己的窗口、外观与图片缓存目录 | `%LOCALAPPDATA%\QingJian\pirten` |

示例：

```powershell
$env:QINGJIAN_CODEX_CLI = "$env:LOCALAPPDATA\Programs\OpenAI\Codex\bin\codex.exe"
$env:QINGJIAN_CODEX_HOME = "$env:USERPROFILE\.codex-pirten"
$env:QINGJIAN_INITIAL_DIR = "D:\Projects"
.\app\QingJian.exe
```

## 项目结构

```text
.
├─ README.md
├─ CHANGELOG.md
├─ src/                     C# / WPF 源码
│  ├─ Main.cs / Main.xaml   窗口逻辑与界面布局
│  ├─ Core.cs               Codex app-server JSON-RPC 与路径配置
│  ├─ Chat.cs               会话、发送、队列与权限
│  ├─ Bridge.cs / Meter.cs  长对话交接与用量估算
│  ├─ Appearance.cs / Theme.cs / Render.cs / Art.cs / InkRaft.cs
│  │                        主题、背景、水墨插画与界面渲染
│  ├─ Ui.cs / Dialogs.cs    交互控件与对话框
│  ├─ Build.ps1             编译脚本
│  └─ Package.ps1           发布包脚本
├─ app/
│  └─ 使用说明.txt          随发布包分发的使用说明
├─ docs/
│  ├─ 使用说明.md           便于在线阅读的完整说明
│  └─ assets/               README 界面截图
├─ check/                   测试源码与发布包检查脚本
└─ dist/                    预编译发布包
```

## 数据与隐私

- 仓库与发布包不包含 API 密钥、Cookie、聊天记录或厂商配置文件。
- 青笺自己的设置、最近目录、外观参数与图片副本默认保存在 `%LOCALAPPDATA%\QingJian\pirten`。
- 会话历史和模型配置由独立 Codex 目录管理，默认 `%USERPROFILE%\.codex-pirten`；请不要把这个目录提交到版本控制。
- 聊天文本、图片和文件引用会发送给你在 Codex CLI 中配置的模型厂商。自动交接摘录会先展示，可删改后再发送；仍请在发送前检查日志、路径和其他敏感内容。

## 已知限制

- 目前仅面向 Windows x64 与 .NET Framework，不是跨平台应用。
- 依赖 Codex CLI 的 `app-server` 协议；已验证 `0.180.0`，其他版本可能需要适配。
- 交接判断中的调用次数来自本地用量记录并经过估算，可能漏掉重试等请求；单次很长的任务仍可能触及厂商上限。
- `完全访问` 会扩大文件和命令操作范围，请只在信任的项目中使用。
- 界面截图使用示例项目与示例会话，不代表随仓库分发的默认数据。

## 版本记录与许可

- 变更记录见 [CHANGELOG.md](CHANGELOG.md)。
- 本仓库暂未附开源许可证；除 GitHub 服务条款允许的查看与派生外，默认保留所有权利。如需复用、修改或再分发，请先联系仓库所有者。
