# Awake

极简 Windows 系统托盘小工具：保持唤醒、合盖不睡眠、一键熄屏。

## 功能

- **保持唤醒**：阻止系统空闲睡眠，支持无限期或 30 分钟 / 1 小时 / 2 小时定时，可选保持屏幕常亮。
- **合盖也不睡眠**：开启时同步将全部电源方案的插电与电池合盖行为设为「不采取任何操作」，关闭或退出时自动还原原始设置；若合盖设置被其他软件修改，实时同步为当前真实状态并在界面提示。
- **立即熄屏**：支持普通熄屏与「熄屏后防止自动亮屏」（黑屏遮罩 + 拦截误触 + 自动重新关闭屏幕，按 `Win + Alt + S` 唤醒，紧急情况按 `Ctrl + Alt + Del` 退出）。
- **单入口托盘交互**：左键或右键点击托盘图标均打开同一张浮窗卡片，自动跟随 Windows 深浅色主题，支持开机自启。

## 全局快捷键

- `Win + Alt + L`：切换合盖不睡眠
- `Win + Alt + S`：立即熄屏 / 唤醒（防自动亮屏模式下）

## 构建

需要 .NET 9 SDK（Windows）：

```powershell
dotnet build -c Release
```

打包发布（依赖本机 .NET 9 Desktop Runtime，零外部包，离线可用）：

```powershell
dotnet build -c Release
dotnet publish -c Release --no-build -o publish
```
