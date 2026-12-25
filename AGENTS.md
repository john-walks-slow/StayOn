# StayOn AGENTS.md

## 目标

极简 Windows 11 系统托盘工具：阻止空闲睡眠、阻止合盖睡眠（全电源方案生效 + 退出还原 + 外部改动实时同步），以及一键熄屏与防自动亮屏锁定。

## 地图

- `Native/Win32.cs` — `powrprof.dll`、`user32.dll`、`kernel32.dll`、`dwmapi.dll` P/Invoke 声明与常量。
- `Core/AppConfig.cs` — `%LocalAppData%\StayOn\config.json` 持久化配置、快捷键绑定与原始合盖设置快照。
- `Core/HotkeyBinding.cs` & `Core/HotkeyRecorder.cs` — 全局快捷键模型与录制器（录制期间临时使用 `WH_KEYBOARD_LL` 拦截系统组合键）。
- `Core/KeepAwakeService.cs` — `SetThreadExecutionState` 防空闲睡眠/常亮及定时倒计时。
- `Core/LidActionService.cs` — 枚举并读写全部电源方案的 `GUID_LIDCLOSE_ACTION`，支持快照还原与外部变更被动同步。
- `Core/ScreenOffService.cs` — 普通熄屏与防自动亮屏模式（多屏纯黑置顶遮罩 + 低级键鼠钩子 + `GUID_CONSOLE_DISPLAY_STATE` 自动重熄）。
- `Core/SystemMessageWindow.cs` — 隐藏顶层 Win32 窗口，负责全局热键与电源广播监听（不可用 `HWND_MESSAGE`）。
- `Core/AutoStartService.cs` — `HKCU\...\Run` 静默开机自启。
- `Core/AppController.cs` — 状态协调、托盘图标/浮窗生命周期与退出清理。
- `UI/FlyoutWindow.xaml(.cs)` — 单一托盘弹出卡片（左右键统一入口，三大并列功能卡片）。
- `UI/StatusPopupWindow.xaml(.cs)` — 不抢焦点的 Win11 状态提示浮窗（切换保持唤醒、合盖不睡眠及开盖自动还原时显示）。
- `UI/ScreenOffNoticeDialog.xaml(.cs)` — 首次启用防自动亮屏熄屏时的解锁说明弹窗。
- `UI/ThemeManager.cs` & `UI/TrayIconRenderer.cs` — 系统深浅色 Design Token 与动态矢量托盘图标。
- `.github/workflows/release.yml` — 推送 `v*` tag 时自动构建 `standalone` 与 `framework-dependent` 两个 `win-x64` 单文件 zip 并发布 GitHub Release。

## 开发与调试

- 构建：`dotnet build -c Release`
- 发布（自包含单文件，免装 Runtime）：`dotnet publish StayOn.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o publish/win-x64`
- 运行：`.\publish\win-x64\StayOn.exe`

## 规范

- 全流程非管理员权限运行（`asInvoker`），不引入 UAC 弹窗。
- `SystemMessageWindow` 必须是顶层窗口，`RegisterPowerSettingNotification` 在 `HWND_MESSAGE` 上不会收到通知。
- `LidActionService` 严禁在未清理快照时再次采样覆盖 `LidOriginalSnapshot`，确保异常崩溃后下次启动仍能还原真实原始值。
- `ScreenOffService` 钩子内必须自行跟踪修饰键按下状态（`Win`/`Alt`/`Ctrl`），不可只依赖 `GetAsyncKeyState`。
- Windows 电源策略、广播窗口与熄屏锁定的底层实测细节见 [261221-windows-power-and-screen-lock.md](docs/references/261221-windows-power-and-screen-lock.md)。
