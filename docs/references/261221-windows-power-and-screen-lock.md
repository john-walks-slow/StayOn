# Windows 电源管理、合盖策略与熄屏锁定参考

记录本项目调研与本机实测确认的 Windows 底层机制与约束，避免后续迭代踩坑或回退。

## 1. 空闲睡眠与合盖睡眠的机制隔离

- `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED)` 仅阻止**空闲超时睡眠**，按 Windows 设计无法拦截物理合盖触发的睡眠。
- `SetThreadExecutionState` 绑定在调用线程上，必须在同一线程（本项目为 WPF UI 线程）调用与清除（`ES_CONTINUOUS`）。
- 阻止合盖睡眠只能修改电源方案的 `GUID_LIDCLOSE_ACTION`（子组 `4f971e89-eebd-4455-a8de-9e59040e7347`，设置项 `5ca83367-6e45-459f-a27b-476b1d01c936`）：`0` 不采取任何操作、`1` 睡眠、`2` 休眠、`3` 关机。

## 2. 合盖策略的多方案与权限事实

- **按「电源方案 × AC/DC」独立存储**：仅改 `SCHEME_CURRENT` 会在切换电源方案或插拔电源后失效；开启时必须通过 `PowerEnumerate(ACCESS_SCHEME)` 覆盖全部方案的 AC 与 DC，并在修改后调用 `PowerSetActiveScheme` 使当前方案立即生效。
- **非管理员可读写**：标准交互用户（`asInvoker`，无 UAC）调用 `powrprof.dll` 的 `PowerRead*ValueIndex` / `PowerWrite*ValueIndex` / `PowerSetActiveScheme` 均可正常返回 `0`。
- **外部改写来源**：Windows 自身不会定时重置或单纯因开盖重置合盖策略；`PowerSetActiveOverlayScheme`（电源模式滑块，Event 51）也不覆盖 `GUID_LIDCLOSE_ACTION`。实际改写来自 OEM/控制软件（如 G-Helper 自动合盖模式、Armoury Crate、Lenovo Vantage）在显示器变更、插拔电源、唤醒或切档事件中的主动写入。
- **快照保护**：写入前先持久化各方案原始 AC/DC 值；若快照尚未清空（如上次异常崩溃），严禁重新采样覆盖，防止把 `0` 误存为原始值。

## 3. 电源广播窗口约束

- `RegisterPowerSettingNotification`（订阅 `GUID_LIDCLOSE_ACTION`、`GUID_ACTIVE_POWERSCHEME`、`GUID_CONSOLE_DISPLAY_STATE`）与 `WM_POWERBROADCAST` **要求顶层窗口句柄**，在 `HWND_MESSAGE` 消息窗口上收不到广播。
- 自身写入合盖值后会立即触发一次 `GUID_LIDCLOSE_ACTION` 广播，必须加短窗口抑制（本项目为 1000ms），避免误判为外部程序修改。

## 4. 熄屏与防自动亮屏边界

- `WM_SYSCOMMAND` + `SC_MONITORPOWER(2)` 为软熄屏；任意物理键鼠输入或应用拉起都会先在内核/驱动层唤醒显示器背光，用户态 `WH_MOUSE_LL` / `WH_KEYBOARD_LL` 无法阻止内核通电背光的瞬间。
- 防自动亮屏采用组合策略：
  1. 多显示器物理像素坐标（`Screen.Bounds` + `SetWindowPos(HWND_TOPMOST)`）铺满纯黑置顶窗口并隐藏光标，覆盖混合 DPI 场景且避免露出桌面；
  2. 低级键鼠钩子吞掉输入，只放行解锁组合键（`Win+Alt+S`）与系统 `Ctrl+Alt+Del`，同时监听 `SessionSwitch` 在锁屏/切会话时自动退出防卡死；
  3. 监听 `GUID_CONSOLE_DISPLAY_STATE`，背光被键鼠或其他应用唤醒为非 `0` 时重新置顶遮罩并延迟重发 `SC_MONITORPOWER(2)`。
- **钩子修饰键坑**：低级键盘钩子返回 `1` 吞掉按键时，部分系统下 `GetAsyncKeyState` 不会同步更新修饰键状态，必须在钩子回调内自行维护 `Win` / `Alt` / `Ctrl` 按下状态，并对进入锁定瞬间的同按键（`S`）等待抬起或防抖后再武装解锁。
