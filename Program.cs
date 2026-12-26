using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MechrevoAutoBatteryMode
{
    internal static class Program
    {
        private const string AppName = "MechrevoAutoBatteryMode";
        private const string MutexName = "Local\\MechrevoAutoBatteryMode_SingleInstance_v1";
        private const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string BatteryRegKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\OEM\GamingCenter2\BatteryProtection2";

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--test-connect")
            {
                bool ok = MqttClient.TestConnect();
                Console.WriteLine(ok ? "MQTT_OK" : "MQTT_FAIL");
                Environment.Exit(ok ? 0 : 1);
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
        }

        internal static bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegKey, false))
                {
                    if (key == null) return false;
                    var val = key.GetValue(AppName) as string;
                    return !string.IsNullOrEmpty(val);
                }
            }
            catch
            {
                return false;
            }
        }

        internal static void SetAutoStart(bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunRegKey, true))
            {
                if (key == null) return;
                if (enable)
                {
                    key.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                }
                else
                {
                    key.DeleteValue(AppName, false);
                }
            }
        }

        internal static int GetCurrentBatteryProtectionStatus()
        {
            try
            {
                var v = Registry.GetValue(BatteryRegKey, "HealthProtectionStatus", -1);
                if (v is int) return (int)v;
                if (v != null) return Convert.ToInt32(v);
            }
            catch { }
            return -1;
        }

        internal static string FormatBatteryMode(int status)
        {
            switch (status)
            {
                case 0: return "长效模式";
                case 1: return "平衡模式";
                case 2: return "工作站模式";
                default: return "未知(" + status + ")";
            }
        }
    }

    internal static class Logger
    {
        private static readonly object LockObj = new object();
        public static readonly string LogPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "auto_battery_mode.log"
        );

        public static void Info(string msg)
        {
            try
            {
                lock (LockObj)
                {
                    if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 200 * 1024)
                    {
                        var bak = LogPath + ".old";
                        if (File.Exists(bak)) File.Delete(bak);
                        File.Move(LogPath, bak);
                    }
                    string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine);
                    File.AppendAllText(LogPath, line, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    internal static class MqttClient
    {
        private const string Host = "127.0.0.1";
        private const int Port = 13688;
        private const string ClientId = "OcTool";
        private const string Username = "OcToolUser";
        private const string Password = "OcToolPwd123";
        private const string ControlTopic = "BatteryProtection/Control";

        private static void WriteMqttString(MemoryStream ms, string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            ms.WriteByte((byte)(b.Length >> 8));
            ms.WriteByte((byte)(b.Length & 0xFF));
            ms.Write(b, 0, b.Length);
        }

        private static void WriteVarInt(MemoryStream ms, int len)
        {
            do
            {
                byte b = (byte)(len % 128);
                len /= 128;
                if (len > 0) b |= 0x80;
                ms.WriteByte(b);
            } while (len > 0);
        }

        public static bool TestConnect()
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    if (!tcp.ConnectAsync(Host, Port).Wait(2000)) return false;
                    tcp.ReceiveTimeout = 2000;
                    tcp.SendTimeout = 2000;
                    var ns = tcp.GetStream();
                    if (!SendConnect(ns)) return false;
                    SendDisconnect(ns);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetBatteryMode(string actionName, int expectedRegStatus)
        {
            string payload = "{\"Action\":\"" + actionName + "\",\"Status\":true}";
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    using (var tcp = new TcpClient())
                    {
                        if (!tcp.ConnectAsync(Host, Port).Wait(2500))
                        {
                            throw new TimeoutException("Connect to GCUBridge timed out.");
                        }
                        tcp.ReceiveTimeout = 2500;
                        tcp.SendTimeout = 2500;
                        var ns = tcp.GetStream();

                        if (!SendConnect(ns))
                        {
                            throw new IOException("MQTT CONNACK rejected.");
                        }

                        // PUBLISH QoS 0
                        var pp = new MemoryStream();
                        WriteMqttString(pp, ControlTopic);
                        byte[] jb = Encoding.UTF8.GetBytes(payload);
                        pp.Write(jb, 0, jb.Length);

                        var ppkt = new MemoryStream();
                        ppkt.WriteByte(0x30);
                        WriteVarInt(ppkt, (int)pp.Length);
                        pp.WriteTo(ppkt);
                        byte[] praw = ppkt.ToArray();
                        ns.Write(praw, 0, praw.Length);
                        ns.Flush();

                        Thread.Sleep(250);
                        SendDisconnect(ns);
                    }

                    Thread.Sleep(350);
                    int actual = Program.GetCurrentBatteryProtectionStatus();
                    if (actual == expectedRegStatus)
                    {
                        Logger.Info("Switched successfully: " + actionName + " (Reg=" + actual + ")");
                        return true;
                    }

                    Logger.Info("Attempt " + attempt + ": sent " + actionName + ", expected Reg=" + expectedRegStatus + ", got Reg=" + actual);
                }
                catch (Exception ex)
                {
                    Logger.Info("Attempt " + attempt + " failed for " + actionName + ": " + ex.Message);
                }

                if (attempt < 3) Thread.Sleep(1500);
            }
            return false;
        }

        private static bool SendConnect(NetworkStream ns)
        {
            var cp = new MemoryStream();
            WriteMqttString(cp, "MQTT");
            cp.WriteByte(4);    // MQTT 3.1.1
            cp.WriteByte(0xC2); // CleanSession + User + Password
            cp.WriteByte(0);
            cp.WriteByte(15);   // KeepAlive 15s
            WriteMqttString(cp, ClientId);
            WriteMqttString(cp, Username);
            WriteMqttString(cp, Password);

            var cpkt = new MemoryStream();
            cpkt.WriteByte(0x10);
            WriteVarInt(cpkt, (int)cp.Length);
            cp.WriteTo(cpkt);

            byte[] raw = cpkt.ToArray();
            ns.Write(raw, 0, raw.Length);
            ns.Flush();

            byte[] resp = new byte[4];
            int n = ns.Read(resp, 0, 4);
            return n == 4 && resp[0] == 0x20 && resp[3] == 0x00;
        }

        private static void SendDisconnect(NetworkStream ns)
        {
            try
            {
                byte[] disc = new byte[] { 0xE0, 0x00 };
                ns.Write(disc, 0, disc.Length);
                ns.Flush();
            }
            catch { }
        }
    }

    internal class TrayAppContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly System.Windows.Forms.Timer _debounceTimer;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _enabledItem;
        private readonly ToolStripMenuItem _autoStartItem;

        private bool _autoSwitchEnabled = true;
        private PowerLineStatus _lastKnownPowerStatus;
        private PowerLineStatus _pendingTargetStatus;
        private int _switchInFlight = 0;

        public TrayAppContext()
        {
            // 启动时仅记录当前电源状态，不主动切换，避免干扰用户当前设置
            _lastKnownPowerStatus = SystemInformation.PowerStatus.PowerLineStatus;
            _pendingTargetStatus = _lastKnownPowerStatus;

            _debounceTimer = new System.Windows.Forms.Timer();
            _debounceTimer.Interval = 1500; // 1.5s 防抖，避开插拔瞬间官方服务自带重置
            _debounceTimer.Tick += DebounceTimer_Tick;

            var menu = new ContextMenuStrip();
            _statusItem = new ToolStripMenuItem("状态加载中...") { Enabled = false };
            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());

            _enabledItem = new ToolStripMenuItem("启用插拔自动切换")
            {
                Checked = true,
                CheckOnClick = true
            };
            _enabledItem.CheckedChanged += (s, e) =>
            {
                _autoSwitchEnabled = _enabledItem.Checked;
                Logger.Info("Auto switch " + (_autoSwitchEnabled ? "enabled" : "paused") + " by user.");
                UpdateTrayVisual();
            };
            menu.Items.Add(_enabledItem);

            var manualMenu = new ToolStripMenuItem("手动切换模式");
            manualMenu.DropDownItems.Add("工作站模式 (插电保护)", null, (s, e) => ManualSwitch("HealthyMode", 2, "工作站模式"));
            manualMenu.DropDownItems.Add("平衡模式", null, (s, e) => ManualSwitch("BalancedMode", 1, "平衡模式"));
            manualMenu.DropDownItems.Add("长效模式 (满电续航)", null, (s, e) => ManualSwitch("PerformancedMode", 0, "长效模式"));
            menu.Items.Add(manualMenu);

            _autoStartItem = new ToolStripMenuItem("开机自动启动")
            {
                Checked = Program.IsAutoStartEnabled(),
                CheckOnClick = true
            };
            _autoStartItem.CheckedChanged += (s, e) =>
            {
                try
                {
                    Program.SetAutoStart(_autoStartItem.Checked);
                    Logger.Info("AutoStart set to: " + _autoStartItem.Checked);
                }
                catch (Exception ex)
                {
                    Logger.Info("SetAutoStart failed: " + ex.Message);
                    _autoStartItem.Checked = Program.IsAutoStartEnabled();
                }
            };
            menu.Items.Add(_autoStartItem);

            menu.Items.Add("打开日志文件", null, (s, e) =>
            {
                try
                {
                    if (!File.Exists(Logger.LogPath)) File.WriteAllText(Logger.LogPath, "", Encoding.UTF8);
                    System.Diagnostics.Process.Start("notepad.exe", Logger.LogPath);
                }
                catch { }
            });

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出", null, (s, e) => ExitThread());

            menu.Opening += (s, e) => UpdateTrayVisual();

            _trayIcon = new NotifyIcon
            {
                Icon = CreateTrayIcon(_lastKnownPowerStatus == PowerLineStatus.Online),
                ContextMenuStrip = menu,
                Visible = true
            };

            UpdateTrayVisual();
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            Logger.Info("Started silently. Initial PowerLineStatus=" + _lastKnownPowerStatus +
                        ", CurrentMode=" + Program.FormatBatteryMode(Program.GetCurrentBatteryProtectionStatus()));
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.StatusChange && e.Mode != PowerModes.Resume)
            {
                return;
            }

            PowerLineStatus current = SystemInformation.PowerStatus.PowerLineStatus;
            if (current == PowerLineStatus.Unknown)
            {
                return;
            }

            // 仅在 AC <-> DC 状态真正发生变化时触发；平时保持静默，不干扰手动设置
            if (current == _lastKnownPowerStatus)
            {
                return;
            }

            Logger.Info("Power status changed: " + _lastKnownPowerStatus + " -> " + current + " (Event=" + e.Mode + ")");
            _lastKnownPowerStatus = current;
            UpdateTrayVisual();

            if (!_autoSwitchEnabled)
            {
                Logger.Info("Auto switch is paused; skipping mode change.");
                return;
            }

            _pendingTargetStatus = current;
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        private void DebounceTimer_Tick(object sender, EventArgs e)
        {
            _debounceTimer.Stop();
            if (!_autoSwitchEnabled) return;

            PowerLineStatus now = SystemInformation.PowerStatus.PowerLineStatus;
            if (now != _pendingTargetStatus || now == PowerLineStatus.Unknown)
            {
                Logger.Info("Power status changed during debounce window; cancelled.");
                return;
            }

            if (now == PowerLineStatus.Online)
            {
                TriggerSwitchAsync("HealthyMode", 2, "工作站模式", "插电自动切换");
            }
            else if (now == PowerLineStatus.Offline)
            {
                TriggerSwitchAsync("PerformancedMode", 0, "长效模式", "拔电自动切换");
            }
        }

        private void ManualSwitch(string action, int expectedReg, string label)
        {
            TriggerSwitchAsync(action, expectedReg, label, "手动切换");
        }

        private void TriggerSwitchAsync(string action, int expectedReg, string label, string reason)
        {
            if (Interlocked.CompareExchange(ref _switchInFlight, 1, 0) != 0)
            {
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    Logger.Info(reason + " -> " + label + " (" + action + ")");
                    MqttClient.SetBatteryMode(action, expectedReg);
                }
                finally
                {
                    Interlocked.Exchange(ref _switchInFlight, 0);
                    try
                    {
                        if (_trayIcon != null && _trayIcon.ContextMenuStrip != null && _trayIcon.ContextMenuStrip.IsHandleCreated)
                        {
                            _trayIcon.ContextMenuStrip.BeginInvoke((Action)UpdateTrayVisual);
                        }
                    }
                    catch { }
                }
            });
        }

        private void UpdateTrayVisual()
        {
            PowerLineStatus pwr = SystemInformation.PowerStatus.PowerLineStatus;
            string pwrStr = pwr == PowerLineStatus.Online ? "已接电源" : (pwr == PowerLineStatus.Offline ? "电池供电" : "未知");
            string modeStr = Program.FormatBatteryMode(Program.GetCurrentBatteryProtectionStatus());
            string stateStr = _autoSwitchEnabled ? "运行中" : "已暂停";

            _statusItem.Text = string.Format("{0} | {1} | {2}", stateStr, pwrStr, modeStr);
            string tip = string.Format("机械革命电源自动切换 ({0})\n{1} · {2}", stateStr, pwrStr, modeStr);
            _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            Icon oldIcon = _trayIcon.Icon;
            _trayIcon.Icon = CreateTrayIcon(pwr == PowerLineStatus.Online);
            if (oldIcon != null) oldIcon.Dispose();
        }

        private static Icon CreateTrayIcon(bool isAc)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color bg = isAc ? Color.FromArgb(0, 158, 96) : Color.FromArgb(30, 136, 229);
                using (var brush = new SolidBrush(bg))
                {
                    g.FillEllipse(brush, 2, 2, 28, 28);
                }

                // 白色闪电图标
                PointF[] bolt = new PointF[]
                {
                    new PointF(18, 6),
                    new PointF(10, 17),
                    new PointF(15.5f, 17),
                    new PointF(14, 26),
                    new PointF(22, 15),
                    new PointF(16.5f, 15)
                };
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillPolygon(white, bolt);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        protected override void ExitThreadCore()
        {
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            _debounceTimer.Stop();
            _debounceTimer.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            Logger.Info("Exited.");
            base.ExitThreadCore();
        }
    }
}
