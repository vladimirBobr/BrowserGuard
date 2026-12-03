using System;
using System.Windows.Forms;

namespace BrowserGuard
{
    /// <summary>
    /// Helper class for managing application configuration
    /// </summary>
    public static class ConfigHelper
    {
        private const string ConfigFileName = "config.ini";

        /// <summary>
        /// Loads configuration from config.ini file.
        /// method: auto | win10 | win11 (legacy usePowerShellMethod=1 is read as win10)
        /// </summary>
        public static void LoadConfig(Action<string> preferredBrowserSetter, Action<string> methodSetter, Action<int> checkIntervalSetter, Action<string> logCallback, Func<bool> askForPreferredBrowser)
        {
            try
            {
                string configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName);
                if (System.IO.File.Exists(configPath))
                {
                    var lines = System.IO.File.ReadAllLines(configPath);
                    foreach (var line in lines)
                    {
                        if (line.StartsWith("preferredBrowser="))
                        {
                            string browser = line.Substring("preferredBrowser=".Length).Trim();
                            if (!string.IsNullOrEmpty(browser))
                            {
                                preferredBrowserSetter?.Invoke(browser);
                            }
                        }
                        else if (line.StartsWith("method="))
                        {
                            string method = line.Substring("method=".Length).Trim().ToLowerInvariant();
                            if (method == "auto" || method == "win10" || method == "win11")
                            {
                                methodSetter?.Invoke(method);
                            }
                        }
                        else if (line.StartsWith("usePowerShellMethod="))
                        {
                            // Legacy key (v1.0): PowerShell method was the Win10 SendKeys path
                            string value = line.Substring("usePowerShellMethod=".Length).Trim();
                            if (value.Equals("1") || value.Equals("true", StringComparison.OrdinalIgnoreCase))
                            {
                                methodSetter?.Invoke("win10");
                            }
                        }
                        else if (line.StartsWith("checkInterval="))
                        {
                            string value = line.Substring("checkInterval=".Length).Trim();
                            if (int.TryParse(value, out int interval) && interval > 0)
                            {
                                checkIntervalSetter?.Invoke(interval);
                            }
                        }
                    }
                }

                // If config is missing or empty - ask user
                if (askForPreferredBrowser?.Invoke() == true)
                {
                    askForPreferredBrowser?.Invoke();
                }
            }
            catch (Exception ex)
            {
                logCallback?.Invoke($"Config load error: {ex.Message}");
            }
        }

        /// <summary>
        /// Saves configuration to config.ini file
        /// </summary>
        public static void SaveConfig(string preferredBrowser, string method, int checkInterval, Action<string> logCallback)
        {
            try
            {
                string configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName);
                string content = $"preferredBrowser={preferredBrowser}\nmethod={method}\ncheckInterval={checkInterval}";
                System.IO.File.WriteAllText(configPath, content);
            }
            catch (Exception ex)
            {
                logCallback?.Invoke($"Config save error: {ex.Message}");
            }
        }

        /// <summary>
        /// Shows dialog to ask user for preferred browser
        /// </summary>
        public static string AskForPreferredBrowser()
        {
            string preferredBrowser = "Chrome";

            var dialog = new Form
            {
                Width = 450,
                Height = 150,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                Text = "Select preferred browser",
                StartPosition = FormStartPosition.CenterScreen,
                TopMost = true
            };

            var label = new Label { Left = 20, Top = 20, Width = 400, Text = "Browser name to check:" };
            var textBox = new TextBox { Left = 20, Top = 45, Width = 400, Text = "Chrome" };
            var button = new Button { Text = "Save", Left = 320, Width = 100, Top = 80, DialogResult = DialogResult.OK };

            button.Click += (s, e) =>
            {
                preferredBrowser = textBox.Text;
                dialog.Close();
            };

            dialog.Controls.Add(label);
            dialog.Controls.Add(textBox);
            dialog.Controls.Add(button);
            dialog.AcceptButton = button;

            dialog.ShowDialog();
            return preferredBrowser;
        }
    }
}
