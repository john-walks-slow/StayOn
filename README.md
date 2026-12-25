# StayOn

极简 Windows 系统托盘小工具：保持唤醒、合盖不睡眠、一键熄屏。

## 下载与使用

前往 [Releases](https://github.com/john-walks-slow/StayOn/releases) 下载对应压缩包，解压后直接运行 `StayOn.exe` 即可（系统要求：Windows 10 / 11 x64）。

两个包**功能完全相同**，仅区别于是否内置 .NET 运行库：

| 压缩包 | 大小 | 说明 |
| --- | --- | --- |
| `StayOn-v*-win-x64-with-dotnet.zip` | 约 62 MB | **自带 .NET**，解压即用；不确定是否装过 .NET 时选这个 |
| `StayOn-v*-win-x64-no-dotnet.zip` | 约 103 KB | **不含 .NET**，需本机已安装 .NET 9 或更高版本 Desktop Runtime（缺失时双击会提示跳转下载，也可 `winget install Microsoft.DotNet.DesktopRuntime.9`） |

## 功能

- **保持唤醒**：阻止系统空闲睡眠，支持无限期或 1 小时 / 6 小时 / 12 小时定时，可选保持屏幕常亮。
- **合盖不睡眠**：独立开关，开启时同步将全部电源方案的插电与电池合盖行为设为「不采取任何操作」，关闭或退出时自动还原；可选「开盖后自动还原」（单次合盖生效）；若被其他软件修改，实时同步真实状态并提示。
- **立即熄屏**：支持普通熄屏与「熄屏后防止自动亮屏」（黑屏遮罩 + 拦截误触 + 自动重新关闭屏幕，按 `Win + Alt + S` 唤醒，紧急情况按 `Ctrl + Alt + Del` 退出）。
- **单入口托盘交互**：左键或右键点击托盘图标均打开同一张浮窗卡片，自动跟随 Windows 深浅色主题，支持开机自启。

## 全局快捷键

点击浮窗各功能卡片右侧的快捷键键帽即可录制自定义组合键（录制时按 `Backspace` 清除，`Esc` 取消；修改过快捷键后底栏会出现「恢复默认」）：

- 默认 `Win + Alt + A`：切换保持唤醒（带浮窗提示）
- 默认 `Win + Alt + L`：切换合盖不睡眠（带浮窗提示）
- 默认 `Win + Alt + S`：立即熄屏 / 唤醒（防自动亮屏模式下，清除快捷键时退回 `Esc` 唤醒）

## 权限与隐私

- **非管理员运行**（`asInvoker`），不触发 UAC 弹窗。
- **零网络请求**，不收集或上传任何数据。
- **本地修改范围**：
  - 配置文件：`%LocalAppData%\StayOn\config.json`（含合盖设置原始快照，用于关闭/退出及崩溃重启后还原）
  - 电源策略：仅在开启「合盖不睡眠」期间修改全部电源方案的 `GUID_LIDCLOSE_ACTION`
  - 开机自启（可选）：`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `StayOn` 项

## 从源码构建

需要 .NET 9 SDK（或更高版本，如 .NET 10 SDK，Windows）：

```powershell
dotnet build -c Release
```

打包自带运行库单文件（`with-dotnet`，无需用户安装 .NET Runtime）：

```powershell
dotnet publish StayOn.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o publish/with-dotnet
```

打包不含运行库单文件（`no-dotnet`，约 231 KB，需 .NET 9+ Desktop Runtime）：

```powershell
dotnet publish StayOn.csproj -c Release -r win-x64 `
  --self-contained false `
  -p:PublishSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o publish/no-dotnet
```

## 开源协议

[MIT](LICENSE)
