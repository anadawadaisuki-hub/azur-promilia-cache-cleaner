using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AzurCacheCleaner
{
    static class Program
    {
        public const string AppName = "AzurCacheCleaner";
        public const string AppTitle = "蓝色星原 着色缓存修复器";
        public const string TaskName = "AzurCacheCleaner";
        public const string Version = "2.2";
        public static readonly string InstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AzurCacheCleaner");
        public static readonly string InstalledExe = Path.Combine(InstallDir, "AzurCacheCleaner.exe");

        [STAThread]
        static void Main(string[] args)
        {
            string mode = "";
            bool quiet = false;
            foreach (var a in args)
            {
                string s = a.TrimStart('-', '/').ToLowerInvariant();
                if (s == "install") mode = "install";
                else if (s == "uninstall") mode = "uninstall";
                else if (s == "clean") mode = "clean";
                else if (s == "silent") mode = "silent";
                else if (s == "quiet") quiet = true;
            }

            if (mode == "install") { Installer.Install(quiet); return; }
            if (mode == "uninstall") { Installer.Uninstall(quiet); return; }
            if (mode == "clean")
            {
                int f; long b;
                Settings.Load();
                State.Load();
                DateTime keepFrom = DateTime.MinValue;
                if (Settings.KeepLastSession && State.LastSession != DateTime.MinValue)
                    keepFrom = State.LastSession.AddMinutes(-5);
                Cache.CleanAll(out f, out b, keepFrom);
                return;
            }

            bool created;
            using (var mutex = new System.Threading.Mutex(true, "AzurCacheCleaner.SingleInstance", out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(mode == "silent"));
            }
        }
    }

    static class Settings
    {
        public static int Mode = 0;          // 0=smart 1=always 2=manual
        public static double ThresholdGB = 3;
        public static bool KeepLastSession = true;

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AzurCacheCleaner");
        static readonly string PathFile = Path.Combine(Dir, "settings.ini");

        public static void Load()
        {
            try
            {
                if (!File.Exists(PathFile)) return;
                foreach (var line in File.ReadAllLines(PathFile))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    if (k == "mode") int.TryParse(v, out Mode);
                    else if (k == "thresholdGB") double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out ThresholdGB);
                    else if (k == "keepLastSession") KeepLastSession = v == "1";
                    else if (k == "keepRecent") KeepLastSession = v == "1";
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(PathFile, new string[] {
                    "mode=" + Mode,
                    "thresholdGB=" + ThresholdGB.ToString(CultureInfo.InvariantCulture),
                    "keepLastSession=" + (KeepLastSession ? "1" : "0")
                });
            }
            catch { }
        }
    }

    static class State
    {
        public static DateTime LastSession = DateTime.MinValue;
        static readonly string FilePath = Path.Combine(Settings.Dir, "lastsession.txt");

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                DateTime d;
                if (DateTime.TryParse(File.ReadAllText(FilePath).Trim(), CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out d)) LastSession = d;
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.WriteAllText(FilePath, LastSession.ToString("o"));
            }
            catch { }
        }
    }

    static class Installer
    {
        public static void Install(bool quiet)
        {
            try
            {
                if (!Directory.Exists(Program.InstallDir)) Directory.CreateDirectory(Program.InstallDir);
                string self = Application.ExecutablePath;
                if (!string.Equals(self, Program.InstalledExe, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(self, Program.InstalledExe, true);
                }

                string tr = "\"" + Program.InstalledExe + "\" --silent";
                int code = Run("schtasks.exe", "/create /tn \"" + Program.TaskName + "\" /tr \"" +
                    tr.Replace("\"", "\\\"") + "\" /sc onlogon /rl highest /f");

                if (code != 0)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    {
                        k.SetValue(Program.AppName, "\"" + Program.InstalledExe + "\" --silent");
                    }
                }

                try { Process.Start(Program.InstalledExe, "--silent"); } catch { }

                if (!quiet)
                {
                    MessageBox.Show(
                        "安装完成。\n\n" +
                        "· 程序目录：" + Program.InstallDir + "\n" +
                        "· 已注册登录自启（计划任务，最高权限，不弹 UAC）\n" +
                        "· 默认策略：缓存超过 3GB 才清理，不会每次退出都清\n\n" +
                        "可在主界面调整策略和阈值。",
                        Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("安装失败：" + ex.Message, Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void Uninstall(bool quiet)
        {
            try
            {
                Run("schtasks.exe", "/delete /tn \"" + Program.TaskName + "\" /f");
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (k != null) k.DeleteValue(Program.AppName, false);
                    }
                }
                catch { }

                try
                {
                    foreach (var p in Process.GetProcessesByName(Program.AppName))
                    {
                        if (p.Id != Process.GetCurrentProcess().Id)
                        {
                            try { p.Kill(); } catch { }
                        }
                    }
                }
                catch { }

                string dir = Program.InstallDir;
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + dir + "\""));
                if (!quiet)
                {
                    MessageBox.Show("已卸载。\n\n计划任务、开机启动项和程序文件已删除（缓存文件不影响游戏）。",
                        Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("卸载失败：" + ex.Message, Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static bool TaskExists()
        {
            return Run("schtasks.exe", "/query /tn \"" + Program.TaskName + "\"") == 0;
        }

        public static void SetTask(bool enable)
        {
            if (enable)
            {
                string tr = "\"" + Program.InstalledExe + "\" --silent";
                Run("schtasks.exe", "/create /tn \"" + Program.TaskName + "\" /tr \"" +
                    tr.Replace("\"", "\\\"") + "\" /sc onlogon /rl highest /f");
            }
            else
            {
                Run("schtasks.exe", "/delete /tn \"" + Program.TaskName + "\" /f");
            }
        }

        public static int Run(string file, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(file, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(20000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch { return -1; }
        }
    }

    static class Cache
    {
        public static readonly string[] GameProcesses = new string[] { "AzurPromiliaJP", "AzurPromilia", "AzurPromilia_TC" };

        public static bool GameRunning()
        {
            foreach (var n in GameProcesses)
            {
                try { if (Process.GetProcessesByName(n).Length > 0) return true; }
                catch { }
            }
            return false;
        }

        static void ScanInto(string root, int maxDepth, List<string> result)
        {
            if (!Directory.Exists(root)) return;
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                if (item.Value > maxDepth) continue;
                string[] subs;
                try { subs = Directory.GetDirectories(item.Key); }
                catch { continue; }
                foreach (var sub in subs)
                {
                    string name = Path.GetFileName(sub);
                    if (name.Equals("ShaderProgramCodeCache", StringComparison.OrdinalIgnoreCase))
                    {
                        result.Add(sub);
                    }
                    else
                    {
                        queue.Enqueue(new KeyValuePair<string, int>(sub, item.Value + 1));
                    }
                }
            }
        }

        public static List<string> FindDirs()
        {
            var result = new List<string>();
            ScanInto(Path.GetTempPath(), 4, result);
            try
            {
                string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                foreach (var u in Directory.GetDirectories(Path.Combine(root, "Users")))
                {
                    ScanInto(Path.Combine(u, @"AppData\Local\Temp"), 4, result);
                }
            }
            catch { }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unique = new List<string>();
            foreach (var d in result) if (seen.Add(d)) unique.Add(d);
            return unique;
        }

        public static void Stats(out long bytes, out int files)
        {
            bytes = 0; files = 0;
            foreach (var dir in FindDirs())
            {
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        try { bytes += new FileInfo(f).Length; files++; }
                        catch { }
                    }
                }
                catch { }
            }
        }

        public static void CleanAll(out int files, out long bytes, DateTime keepFrom)
        {
            files = 0; bytes = 0;
            foreach (var dir in FindDirs())
            {
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        try
                        {
                            var fi = new FileInfo(f);
                            if (keepFrom != DateTime.MinValue && fi.LastWriteTime >= keepFrom) continue;
                            long len = fi.Length;
                            File.Delete(f);
                            bytes += len;
                            files++;
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }
    }

    class MainForm : Form
    {
        private Label lblSize, lblInfo, lblTotal;
        private Button btnClean, btnUninstall;
        private ComboBox cmbMode;
        private NumericUpDown numThreshold;
        private CheckBox chkKeep, chkStartup;
        private Timer pollTimer, cleanTimer;
        private NotifyIcon tray;
        private bool wasRunning;
        private DateTime lastClean = DateTime.MinValue;
        private DateTime lastNotify = DateTime.MinValue;
        private long totalBytes;
        private int totalFiles;

        private static readonly string DataDir = Settings.Dir;
        private static readonly string LogPath = Path.Combine(DataDir, "log.txt");
        private static readonly string StatsPath = Path.Combine(DataDir, "stats.txt");

        public MainForm(bool silent)
        {
            Settings.Load();
            State.Load();
            Text = Program.AppTitle + " v" + Program.Version;
            ClientSize = new Size(500, 380);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = SystemIcons.Application; } catch { }

            LoadStats();

            var title = new Label();
            title.Text = "蓝色星原 · 着色缓存修复器";
            title.Font = new Font("Microsoft YaHei", 12F, FontStyle.Bold);
            title.SetBounds(16, 12, 460, 28);
            Controls.Add(title);

            lblSize = new Label();
            lblSize.SetBounds(16, 48, 460, 22);
            Controls.Add(lblSize);

            lblTotal = new Label();
            lblTotal.SetBounds(16, 72, 460, 22);
            Controls.Add(lblTotal);

            var lblMode = new Label();
            lblMode.Text = "清理策略：";
            lblMode.SetBounds(16, 108, 80, 22);
            Controls.Add(lblMode);

            cmbMode = new ComboBox();
            cmbMode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMode.SetBounds(96, 105, 200, 24);
            cmbMode.Items.Add("智能：超过阈值才清理");
            cmbMode.Items.Add("每次退出游戏后清理");
            cmbMode.Items.Add("仅手动清理");
            cmbMode.SelectedIndex = Settings.Mode;
            cmbMode.SelectedIndexChanged += delegate
            {
                Settings.Mode = cmbMode.SelectedIndex;
                Settings.Save();
                UpdateEnabled();
            };
            Controls.Add(cmbMode);

            var lblGb = new Label();
            lblGb.Text = "阈值(GB)：";
            lblGb.SetBounds(310, 108, 70, 22);
            Controls.Add(lblGb);

            numThreshold = new NumericUpDown();
            numThreshold.SetBounds(385, 105, 70, 24);
            numThreshold.Minimum = 1;
            numThreshold.Maximum = 50;
            numThreshold.Value = (decimal)Math.Max(1, Math.Min(50, Settings.ThresholdGB));
            numThreshold.ValueChanged += delegate
            {
                Settings.ThresholdGB = (double)numThreshold.Value;
                Settings.Save();
            };
            Controls.Add(numThreshold);

            chkKeep = new CheckBox();
            chkKeep.Text = "保留最近一次游戏运行的缓存（约 430MB）";
            chkKeep.SetBounds(16, 140, 360, 24);
            chkKeep.Checked = Settings.KeepLastSession;
            chkKeep.CheckedChanged += delegate { Settings.KeepLastSession = chkKeep.Checked; Settings.Save(); };
            Controls.Add(chkKeep);

            btnClean = new Button();
            btnClean.Text = "立即清理";
            btnClean.SetBounds(16, 180, 120, 36);
            btnClean.Click += delegate { DoClean(true); };
            Controls.Add(btnClean);

            chkStartup = new CheckBox();
            chkStartup.Text = "登录时自动启动";
            chkStartup.SetBounds(150, 186, 140, 24);
            chkStartup.Checked = Installer.TaskExists();
            chkStartup.CheckedChanged += delegate { Installer.SetTask(chkStartup.Checked); };
            Controls.Add(chkStartup);

            lblInfo = new Label();
            lblInfo.SetBounds(16, 226, 460, 60);
            lblInfo.ForeColor = Color.Gray;
            Controls.Add(lblInfo);

            var tip = new Label();
            tip.Text = "说明：游戏每次启动都会在 %TEMP% 写一份新的着色缓存（约 300~450MB），旧的不自动删除。\r\n本工具只删除 ShaderProgramCodeCache 里的 *.spcb，不动游戏文件。";
            tip.SetBounds(16, 286, 460, 46);
            tip.ForeColor = Color.DimGray;
            Controls.Add(tip);

            btnUninstall = new Button();
            btnUninstall.Text = "卸载";
            btnUninstall.SetBounds(408, 338, 76, 28);
            btnUninstall.Click += delegate
            {
                if (MessageBox.Show("确定卸载？会删除计划任务、开机启动和程序文件。", Program.AppTitle,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    tray.Visible = false;
                    Installer.Uninstall(false);
                    Application.Exit();
                }
            };
            Controls.Add(btnUninstall);

            pollTimer = new Timer();
            pollTimer.Interval = 4000;
            pollTimer.Tick += delegate { Poll(); };
            pollTimer.Start();

            cleanTimer = new Timer();
            cleanTimer.Interval = 20000;
            cleanTimer.Tick += delegate { cleanTimer.Stop(); DoClean(false); };

            tray = new NotifyIcon();
            tray.Icon = SystemIcons.Application;
            tray.Text = "蓝色星原 缓存修复器";
            tray.Visible = true;
            var menu = new ContextMenu();
            menu.MenuItems.Add("打开主界面", delegate { ShowMain(); });
            menu.MenuItems.Add("立即清理", delegate { DoClean(true); });
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("退出", delegate { tray.Visible = false; Application.Exit(); });
            tray.ContextMenu = menu;
            tray.DoubleClick += delegate { ShowMain(); };

            UpdateEnabled();
            RefreshStats();

            if (silent)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Hide();
            }
        }

        private void UpdateEnabled()
        {
            numThreshold.Enabled = Settings.Mode == 0;
            chkKeep.Enabled = Settings.Mode != 2;
        }

        private void ShowMain()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
        }

        private void Poll()
        {
            bool running = Cache.GameRunning();
            if (running && !wasRunning)
            {
                State.LastSession = DateTime.Now;
                State.Save();
            }
            long bytes; int files;
            Cache.Stats(out bytes, out files);

            if (Settings.Mode == 1 && wasRunning && !running)
            {
                cleanTimer.Start();
            }
            else if (Settings.Mode == 0 && !running)
            {
                double gb = bytes / 1073741824.0;
                if (gb >= Settings.ThresholdGB && lastClean < DateTime.Now.AddMinutes(-10))
                {
                    DoClean(false);
                }
                else if (gb >= Settings.ThresholdGB * 0.8 && lastNotify < DateTime.Now.AddHours(-6))
                {
                    lastNotify = DateTime.Now;
                    try
                    {
                        tray.ShowBalloonTip(6000, "着色缓存偏大",
                            "当前 " + gb.ToString("F1") + " GB，超过阈值后会自动清理，也可手动点“立即清理”。",
                            ToolTipIcon.Warning);
                    }
                    catch { }
                }
            }

            wasRunning = running;
            RefreshStats();
        }

        private void RefreshStats()
        {
            long bytes; int files;
            Cache.Stats(out bytes, out files);
            lblSize.Text = "当前缓存：" + (bytes / 1048576.0).ToString("F1") + " MB（" + files + " 个文件）";
            lblTotal.Text = "累计已清理：" + (totalBytes / 1048576.0).ToString("F1") + " MB（" + totalFiles + " 个文件）";
            string info = lastClean == DateTime.MinValue ? "本次运行尚未清理" : "上次清理：" + lastClean.ToString("HH:mm:ss");
            if (Cache.GameRunning()) info += "　·　游戏运行中，暂不清理";
            lblInfo.Text = info;
        }

        private void DoClean(bool manual)
        {
            if (Cache.GameRunning())
            {
                if (manual) MessageBox.Show("游戏正在运行，请先完全退出游戏再清理。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int files; long bytes;
            DateTime keepFrom = DateTime.MinValue;
            if (Settings.KeepLastSession && State.LastSession != DateTime.MinValue)
                keepFrom = State.LastSession.AddMinutes(-5);
            Cache.CleanAll(out files, out bytes, keepFrom);
            lastClean = DateTime.Now;
            totalBytes += bytes;
            totalFiles += files;
            SaveStats();
            string msg = "已清理 " + files + " 个文件，释放 " + (bytes / 1048576.0).ToString("F1") + " MB";
            Log(msg);
            try { tray.ShowBalloonTip(3000, "缓存清理完成", msg, ToolTipIcon.Info); } catch { }
            RefreshStats();
        }

        private void LoadStats()
        {
            try
            {
                if (File.Exists(StatsPath))
                {
                    string[] parts = File.ReadAllText(StatsPath).Split(',');
                    if (parts.Length >= 2)
                    {
                        long.TryParse(parts[0], out totalBytes);
                        int.TryParse(parts[1], out totalFiles);
                    }
                }
            }
            catch { }
        }

        private void SaveStats()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(StatsPath, totalBytes + "," + totalFiles);
            }
            catch { }
        }

        private static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
