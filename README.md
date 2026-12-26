# Mechrevo Auto Battery Mode

中文 | [English](#english)

机械革命笔记本电池保护模式自动切换工具。

- **接上电源（AC）**：自动切换到 **工作站模式**
- **拔掉电源（DC）**：自动切换到 **长效模式**

这是一个常驻系统托盘的小工具，只在供电状态发生变化时切换一次。其余时间不做任何操作，不会覆盖你在控制中心里的手动设置。

## 开发与测试环境

本工具基于作者本机 **机械革命 耀世16 Ultra** 开发和测试：

| 项目 | 版本 |
| --- | --- |
| 机型 | 机械革命 耀世16 Ultra |
| 操作系统 | Windows 11 |
| 机械革命控制中心 | 5.56.51.53 |
| GCUService | 1.0.2.70 |
| GCUBridge | 1.0.1.10 |

## 兼容性

### 适用机型

理论上兼容所有使用 **机械革命控制中心** 的机型。可以按下面两点自查：

1. 控制中心的「电池」页面里有 **工作站模式 / 平衡模式 / 长效模式** 三档电池保护选项；
2. 后台运行着 `GCUBridge` 服务（任务管理器 → 服务 中可以找到）。

两条都满足，大概率可以使用。除耀世16 Ultra 外，其他机型均未经实际测试，欢迎在 Issues 里反馈你的机型和使用结果。

> [!NOTE]
> 控制中心版本更新后，内部接口可能变化，导致本工具失效。如遇失效，请在 Issues 中附上你的控制中心版本号。

### 判定标准

本工具**只看 Windows 报告的供电类型**：

- Windows 认为「已接通电源」（AC）→ 切换到工作站模式
- Windows 认为「使用电池」（DC）→ 切换到长效模式

它不判断充电器功率，也不判断电池是否正在充电。

### 关于 Type-C 供电

使用 Type-C 接口供电时，能否自动切换**取决于具体情况**，主要看 Windows 是否把这次供电识别为「已接通电源」。影响因素包括：

- 机型本身对 Type-C 充电的支持情况；
- 充电器的功率和 PD 协议；
- 是否使用扩展坞、显示器反向供电或充电宝等非原装电源。

**自查方法**：插上 Type-C 充电器后，看任务栏电池图标是否显示为插电状态；或者右键托盘图标 →「打开日志文件」，查看是否出现 `Power status changed: Offline -> Online` 的记录。出现了就说明可以正常触发切换。

## 两种模式的区别

以下说明来自机械革命控制中心：

| 模式 | 控制中心说明 |
| --- | --- |
| 工作站模式 | 如果很容易连接适配器工作，无携带电脑外出工作的需求，强烈建议使用此模式，延长电池的寿命。 |
| 长效模式 | 适合很长时间使用电池工作的环境。 |

> [!TIP]
> 插电时本工具会切换到工作站模式。如果你准备出门、想在插电状态下把电池充满，可以右键托盘图标 →「手动切换模式」→「长效模式」。手动设置会一直保留，直到下一次插拔电源。

## 下载与使用

1. 在本仓库的 **Releases** 页面下载 `MechrevoAutoBatteryMode.exe`；
2. 把它放到一个固定的文件夹（之后不要移动或删除）；
3. 双击运行。程序不会弹出窗口，右下角托盘会出现一个闪电图标：
   - 绿色：已接通电源
   - 蓝色：使用电池
4. 右键托盘图标，勾选 **「开机自动启动」**。

> [!NOTE]
> 程序没有商业代码签名，首次运行时 Windows 可能提示「Windows 已保护你的电脑」，点击「更多信息」→「仍要运行」即可。如有顾虑，可以按下文自行从源码编译。

### 托盘菜单功能

- 查看当前状态（运行/暂停、供电类型、当前模式）
- 暂停/恢复自动切换
- 手动切换模式（工作站 / 平衡 / 长效）
- 开机自动启动开关
- 打开日志文件
- 退出

## 从源码编译

不需要安装 Visual Studio，使用 Windows 自带的 .NET Framework 编译器即可：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后，当前目录会生成 `MechrevoAutoBatteryMode.exe`。

## 工作原理

1. 监听 Windows 的电源状态变化事件；
2. 供电类型在 AC 与 DC 之间真正发生变化时，等待 1.5 秒防抖；
3. 通过机械革命控制中心的本地服务（`GCUBridge`，仅监听本机 `127.0.0.1:13688`）发送切换指令，效果与在控制中心里手动点击相同；
4. 读取注册表确认切换结果，失败时最多重试 3 次，结果记录到程序同目录下的 `auto_battery_mode.log`。

本工具不需要管理员权限，不联网，不收集任何数据。

## 卸载

1. 右键托盘图标 → 取消勾选「开机自动启动」→「退出」；
2. 删除 `MechrevoAutoBatteryMode.exe` 和同目录下的日志文件即可。

## 免责声明

- 本项目为个人开发的非官方工具，与机械革命官方无关。
- 本工具只调用控制中心已有的模式切换功能，不修改 BIOS、EC 或驱动。
- 使用本工具产生的任何问题由使用者自行承担。

## 开源协议

[MIT License](LICENSE)

---

<a id="english"></a>

# Mechrevo Auto Battery Mode (English)

An automatic battery protection mode switcher for MECHREVO laptops.

- **Plugged in (AC)**: Automatically switches to **Workstation / Healthy Mode** (`工作站模式`)
- **On battery (DC)**: Automatically switches to **Long-life / High Capacity Mode** (`长效模式`)

This lightweight system tray utility only triggers once when the power state actually changes. At all other times it stays completely idle and never overrides your manual settings in Control Center.

## Development & Test Environment

Built and tested on the author's **MECHREVO Yaoshi 16 Ultra (`耀世16 Ultra`)**:

| Component | Version |
| --- | --- |
| Model | MECHREVO Yaoshi 16 Ultra |
| OS | Windows 11 |
| MECHREVO Control Center | 5.56.51.53 |
| GCUService | 1.0.2.70 |
| GCUBridge | 1.0.1.10 |

## Compatibility

### Supported Models

Theoretically compatible with all laptops running **MECHREVO Control Center** (and similar Uniwill/Tongfang Control Center 3 builds). You can self-check using two criteria:

1. The **Battery** page in Control Center provides the three battery protection modes: **Workstation / Balanced / Long-life** (`工作站模式 / 平衡模式 / 长效模式`);
2. The `GCUBridge` service is running in the background (check **Task Manager → Services**).

If both apply, it will likely work. Models other than Yaoshi 16 Ultra have not been tested—feel free to report your model and results in Issues.

> [!NOTE]
> Future updates to Control Center may change internal interfaces and break compatibility. If that happens, please open an issue and include your Control Center version.

### Detection Criteria

This tool **relies solely on the power source type reported by Windows (AC / DC)**:

- Windows reports **AC power (Online)** → switches to Workstation Mode
- Windows reports **Battery power (Offline)** → switches to Long-life Mode

It does not inspect charger wattage or whether the battery is actively charging.

### About USB Type-C Power Delivery

Whether USB Type-C charging triggers automatic switching **depends on your specific setup**, primarily on whether Windows recognizes the Type-C power source as AC power. Factors include:

- Your laptop model's USB-C PD charging support;
- Charger wattage and PD protocol negotiation;
- Non-OEM power sources such as docking stations, monitor reverse charging, or power banks.

**How to verify**: Plug in your Type-C charger and check whether the taskbar battery icon shows plugged-in status, or right-click the tray icon → **Open Log File** and look for `Power status changed: Offline -> Online`. If it appears, automatic switching works as expected.

## Mode Comparison

Descriptions quoted from MECHREVO Control Center:

| Mode | Control Center Description |
| --- | --- |
| Workstation Mode (`HealthyMode`) | Recommended if you usually work plugged in without needing to carry the laptop on battery, helping extend battery lifespan. |
| Long-life Mode (`PerformancedMode`) | Suitable for environments where you need to work on battery for extended periods. |

> [!TIP]
> Plugging in switches to Workstation Mode. If you plan to head out and want to charge to 100% while plugged in, right-click the tray icon → **Manual Switch** → **Long-life Mode**. Your manual choice will stay active until the next plug/unplug event.

## Download & Usage

1. Download `MechrevoAutoBatteryMode.exe` from the **Releases** page;
2. Place it in a permanent folder (do not move or delete it afterward);
3. Double-click to run. No window will pop up; a lightning icon will appear in the system tray:
   - **Green**: Plugged in (AC)
   - **Blue**: On battery (DC)
4. Right-click the tray icon and check **Start with Windows** (`开机自动启动`).

> [!NOTE]
> Because the executable is not signed with a commercial code-signing certificate, Windows SmartScreen may show *"Windows protected your PC"* on first run. Click **More info → Run anyway**, or build it yourself from source below.

### Tray Menu Features

- View current status (Running / Paused, Power source, Current mode)
- Pause / Resume automatic switching
- Manual mode switching (Workstation / Balanced / Long-life)
- Toggle Start with Windows
- Open log file
- Exit

## Build from Source

No Visual Studio required—compile directly with the built-in Windows .NET Framework compiler:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This generates `MechrevoAutoBatteryMode.exe` in the current directory.

## How It Works

1. Listens to native Windows power status change events (`PowerModeChanged`);
2. When power source genuinely transitions between AC and DC, waits 1.5 seconds for debounce;
3. Sends the mode switch command to Control Center's local service (`GCUBridge`, listening on loopback `127.0.0.1:13688`), identical to clicking inside Control Center;
4. Verifies the change via the Windows Registry (retrying up to 3 times on failure) and logs the result to `auto_battery_mode.log` in the same directory.

No administrator privileges required, no internet access, and no telemetry or data collection.

## Uninstall

1. Right-click the tray icon → uncheck **Start with Windows** → **Exit**;
2. Delete `MechrevoAutoBatteryMode.exe` and `auto_battery_mode.log`.

## Disclaimer

- This is an unofficial personal project and is not affiliated with MECHREVO.
- It only invokes existing mode-switching interfaces exposed by Control Center and does not modify BIOS, EC firmware, or drivers.
- Use at your own risk; the author is not responsible for any issues resulting from using this tool.

## License

[MIT License](LICENSE)
