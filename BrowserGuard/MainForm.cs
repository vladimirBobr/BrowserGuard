using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BrowserGuard
{
    public partial class MainForm : Form
    {
        private NotifyIcon notifyIcon;
        private ContextMenuStrip contextMenu;
        private ToolStripMenuItem startupMenuItem;
        private ToolStripMenuItem methodAutoMenuItem;
        private ToolStripMenuItem methodWin10MenuItem;
        private ToolStripMenuItem methodWin11MenuItem;
        private TextBox logTextBox;
        private System.Windows.Forms.Timer workTimer;
        private string preferredBrowser = "Chrome";
        private string methodMode = "auto"; // auto | win10 | win11
        private int checkInterval = 5000; // Default: 5 seconds

        private const string AppName = "BrowserGuard";
        private static readonly string LogFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "browserguard.log");

        public MainForm()
        {
            // InitializeComponent() removed - all UI is created programmatically
            this.Icon = IconHelper.CreateColoredIcon();
            this.Size = new Size(1200, 700);
            LoadConfig();
            SetupTrayIcon();
            SetupLogTextBox();
            LoadLogHistory();
            StartWorker();
        }

        private void LoadLogHistory()
        {
            if (File.Exists(LogFilePath))
            {
                try
                {
                    var lines = File.ReadAllLines(LogFilePath);
                    var lastLines = lines.Length > 100 ? string.Join(Environment.NewLine, lines, lines.Length - 100, 100) : string.Join(Environment.NewLine, lines);
                    logTextBox.AppendText(lastLines + Environment.NewLine);
                }
                catch
                {
                    // Ignore errors reading log file
                }
            }
        }

        private void LoadConfig()
        {
            ConfigHelper.LoadConfig(
                browser => preferredBrowser = browser,
                method => methodMode = method,
                interval => checkInterval = interval,
                Log,
                () =>
                {
                    if (string.IsNullOrEmpty(preferredBrowser))
                    {
                        preferredBrowser = ConfigHelper.AskForPreferredBrowser();
                        SaveConfig();
                        Log($"Selected browser: {preferredBrowser}");
                    }
                    return string.IsNullOrEmpty(preferredBrowser);
                });
        }

        private void SaveConfig()
        {
            ConfigHelper.SaveConfig(preferredBrowser, methodMode, checkInterval, Log);
        }

        private void ToggleStartup(object sender, EventArgs e)
        {
            StartupHelper.ToggleStartup(
                AppName,
                Application.ExecutablePath,
                Log,
                UpdateStartupMenuItem);
        }

        private void UpdateStartupMenuItem()
        {
            if (startupMenuItem != null)
            {
                bool inStartup = StartupHelper.IsInStartup(AppName);
                startupMenuItem.Text = inStartup ? "Remove from startup" : "Add to startup";
            }
        }

        private void SetupLogTextBox()
        {
            logTextBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 10),
                ScrollBars = ScrollBars.Vertical
            };
            this.Controls.Add(logTextBox);
        }

        private void Log(string message)
        {
            var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}";
            if (logTextBox.InvokeRequired)
            {
                logTextBox.BeginInvoke(new Action(() => LogToTextBoxAndFile(text)));
            }
            else
            {
                LogToTextBoxAndFile(text);
            }
        }

        private void LogToTextBoxAndFile(string text)
        {
            logTextBox.AppendText(text);
            try
            {
                File.AppendAllText(LogFilePath, text);
            }
            catch
            {
                // Ignore file write errors
            }
        }

        private void SetupTrayIcon()
        {
            contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Restore", null, ShowForm);
            
            startupMenuItem = new ToolStripMenuItem();
            startupMenuItem.Click += ToggleStartup;
            UpdateStartupMenuItem();
            contextMenu.Items.Add(startupMenuItem);

            var methodMenuItem = new ToolStripMenuItem("Метод восстановления");

            methodAutoMenuItem = new ToolStripMenuItem("Авто (по версии Windows)");
            methodAutoMenuItem.Click += (s, e) => SelectMethod("auto");
            methodMenuItem.DropDownItems.Add(methodAutoMenuItem);

            methodWin10MenuItem = new ToolStripMenuItem("Win10 (SendKeys)");
            methodWin10MenuItem.Click += (s, e) => SelectMethod("win10");
            methodMenuItem.DropDownItems.Add(methodWin10MenuItem);

            methodWin11MenuItem = new ToolStripMenuItem("Win11 (UIA)");
            methodWin11MenuItem.Click += (s, e) => SelectMethod("win11");
            methodMenuItem.DropDownItems.Add(methodWin11MenuItem);

            UpdateMethodMenuChecks();
            contextMenu.Items.Add(methodMenuItem);

            contextMenu.Items.Add("Exit", null, ExitApplication);

            notifyIcon = new NotifyIcon
            {
                Icon = IconHelper.CreateColoredIcon(),
                Visible = true,
                Text = "BrowserGuard",
                ContextMenuStrip = contextMenu
            };

            notifyIcon.DoubleClick += ShowForm;
        }

        private void SelectMethod(string method)
        {
            methodMode = method;
            UpdateMethodMenuChecks();
            SaveConfig();
            Log($"Restore method: {DescribeMethod(GetEffectiveMethod())}");
        }

        private void UpdateMethodMenuChecks()
        {
            if (methodAutoMenuItem == null)
            {
                return;
            }
            methodAutoMenuItem.Checked = methodMode == "auto";
            methodWin10MenuItem.Checked = methodMode == "win10";
            methodWin11MenuItem.Checked = methodMode == "win11";
        }

        private string GetEffectiveMethod()
        {
            if (methodMode != "auto")
            {
                return methodMode;
            }
            return Environment.OSVersion.Version.Build >= 22000 ? "win11" : "win10";
        }

        private string DescribeMethod(string method)
        {
            switch (method)
            {
                case "win11": return "Win11 (UIA)";
                case "win10": return "Win10 (SendKeys)";
                default: return $"Auto -> {(Environment.OSVersion.Version.Build >= 22000 ? "Win11 (UIA)" : "Win10 (SendKeys)")}";
            }
        }

        private void ShowForm(object sender, EventArgs e)
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        private void ExitApplication(object sender, EventArgs e)
        {
            workTimer.Stop();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            Application.Exit();
        }

        private void StartWorker()
        {
            workTimer = new System.Windows.Forms.Timer();
            workTimer.Interval = checkInterval;
            workTimer.Tick += WorkerMethod;
            
            // First check immediately, then start timer
            WorkerMethod(null, null);
            
            workTimer.Start();
            Log($"Monitoring started (interval: {checkInterval}ms)");
        }

        private void WorkerMethod(object sender, EventArgs e)
        {
            if (BrowserMonitorHelper.IsBrowserChanged(preferredBrowser))
            {
                string currentBrowser = BrowserMonitorHelper.GetDefaultBrowserProgid();
                ShowWarningPopup(5);
                
                Log($"Detected {currentBrowser}. Expected {preferredBrowser}. Starting script");

                SetChrome();
            }
            
            UpdateTitleWithTime();
        }

        private void UpdateTitleWithTime()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(UpdateTitleWithTime));
                return;
            }
            this.Text = $"BrowserGuard - last check {DateTime.Now:HH:mm:ss}";
        }

        private void SetChrome()
        {
            string method = GetEffectiveMethod();
            Log($"Restoring {preferredBrowser} via {DescribeMethod(method)}...");
            if (method == "win11")
            {
                System.Threading.Tasks.Task.Run(() => Win11BrowserSetter.SetDefaultBrowser(preferredBrowser, Log));
            }
            else
            {
                NativeBrowserSetter.SetDefaultBrowser(preferredBrowser, Log);
            }
        }

        private void ShowWarningPopup(int seconds = 5)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => ShowWarningPopup(seconds)));
                return;
            }

            int formWidth = 800;
            int formHeight = 500;

            foreach (var screen in Screen.AllScreens)
            {
                var form = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    Size = new System.Drawing.Size(formWidth, formHeight),
                    TopMost = true,
                    Location = new System.Drawing.Point(
                        screen.WorkingArea.Left + (screen.WorkingArea.Width - formWidth) / 2,
                        screen.WorkingArea.Top + (screen.WorkingArea.Height - formHeight) / 2),
                    ShowInTaskbar = false
                };

                var label = new System.Windows.Forms.Label
                {
                    Text = $"Please wait...\n\nBrowser setup starts in {seconds} seconds...",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.DarkGray,
                    Font = new Font("Arial", 14, FontStyle.Bold),
                    AutoSize = false
                };

                form.Controls.Add(label);

                var timer = new System.Windows.Forms.Timer { Interval = seconds * 1000 };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    form.Close();
                };

                timer.Start();
                form.Show();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
            }
            else
            {
                if (workTimer != null)
                {
                    workTimer.Stop();
                }
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
            }
            base.OnFormClosing(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.Hide();
            }
        }
    }
}