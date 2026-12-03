using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace BrowserGuard
{
    /// <summary>
    /// Sets the default browser on Windows 11 via UI Automation of the Settings app.
    /// Flow: open ms-settings:defaultapps, type the browser name into the app search box,
    /// invoke the app's button, then invoke the "make default" button on the app page.
    /// Works without stealing focus (unlike SendKeys).
    /// </summary>
    public static class Win11BrowserSetter
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);

        private const uint WM_CLOSE = 0x0010;

        public static void SetDefaultBrowser(string preferredBrowser, Action<string> logCallback)
        {
            try
            {
                // 1. Gently close an existing Settings window (force-killing SystemSettings
                //    wedges its UIA content provider)
                CloseSettingsWindow();

                logCallback?.Invoke("Opening Settings > Default apps...");

                Process.Start(new ProcessStartInfo
                {
                    FileName = "ms-settings:defaultapps",
                    UseShellExecute = true
                });

                // 2. The Settings frame window belongs to ApplicationFrameHost, not
                //    SystemSettings - find it by class + title, not by process
                AutomationElement win = null;
                var deadline = DateTime.UtcNow.AddSeconds(20);
                while (DateTime.UtcNow < deadline && win == null)
                {
                    Thread.Sleep(500);
                    win = FindFrame();
                }
                if (win == null)
                {
                    logCallback?.Invoke("Settings window not found");
                    return;
                }

                Thread.Sleep(3000); // let the page content load

                var btnCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                var editCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit);

                // 3. App search box ("Поиск приложений" / "Search apps")
                AutomationElement search = null;
                var edits = win.FindAll(TreeScope.Descendants, editCond);
                foreach (AutomationElement e in edits)
                {
                    string n = e.Current.Name ?? string.Empty;
                    if (n.IndexOf("приложен", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("app", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        search = e;
                        break;
                    }
                }
                if (search == null && edits.Count >= 2)
                {
                    search = edits[edits.Count - 1]; // fallback: last edit field
                }
                if (search == null)
                {
                    logCallback?.Invoke("App search box not found");
                    TryCloseSettings(win, logCallback);
                    return;
                }

                search.SetFocus();
                Thread.Sleep(300);
                object valuePattern;
                if (search.TryGetCurrentPattern(ValuePattern.Pattern, out valuePattern))
                {
                    ((ValuePattern)valuePattern).SetValue(preferredBrowser);
                }
                else
                {
                    logCallback?.Invoke("Search box does not support ValuePattern");
                    TryCloseSettings(win, logCallback);
                    return;
                }
                Thread.Sleep(2000);

                // 4. App button in the filtered list (name contains the browser name)
                AutomationElement appBtn = FindButton(win, btnCond,
                    n => n.IndexOf(preferredBrowser, StringComparison.OrdinalIgnoreCase) >= 0);
                if (appBtn == null)
                {
                    logCallback?.Invoke($"App button '{preferredBrowser}' not found in Settings");
                    TryCloseSettings(win, logCallback);
                    return;
                }
                Invoke(appBtn);
                Thread.Sleep(3000);

                // 5. "Make <app> the default browser" button on the app page
                //    RU: "Сделать Google Chrome браузером по умолчанию, По умолчанию"
                AutomationElement setBtn = FindButton(win, btnCond, n =>
                    (n.IndexOf("по умолчанию", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("default", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    n.IndexOf(preferredBrowser, StringComparison.OrdinalIgnoreCase) >= 0);
                if (setBtn == null)
                {
                    var all = win.FindAll(TreeScope.Descendants, btnCond);
                    var sb = new StringBuilder("Set-default button not found. Page buttons:");
                    int i = 0;
                    foreach (AutomationElement b in all)
                    {
                        if (++i > 15) break;
                        sb.Append(" | ").Append(b.Current.Name);
                    }
                    logCallback?.Invoke(sb.ToString());
                    TryCloseSettings(win, logCallback);
                    return;
                }
                Invoke(setBtn);
                Thread.Sleep(3000);

                // 6. Verify via registry
                string progid = BrowserMonitorHelper.GetDefaultBrowserProgid();
                if (progid.IndexOf(preferredBrowser, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    logCallback?.Invoke($"Default browser restored to {preferredBrowser} ({progid})");
                }
                else
                {
                    logCallback?.Invoke($"Set-default clicked, but UserChoice is now: {progid}");
                }

                TryCloseSettings(win, logCallback);
            }
            catch (Exception ex)
            {
                logCallback?.Invoke($"Win11 setter error: {ex.Message}");
            }
        }

        private static AutomationElement FindFrame()
        {
            var root = AutomationElement.RootElement;
            var cond = new PropertyCondition(AutomationElement.ClassNameProperty, "ApplicationFrameWindow");
            var windows = root.FindAll(TreeScope.Children, cond);
            foreach (AutomationElement w in windows)
            {
                string name = w.Current.Name ?? string.Empty;
                if (name.Equals("Настройки", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Settings", StringComparison.OrdinalIgnoreCase))
                {
                    return w;
                }
            }
            return null;
        }

        private static AutomationElement FindButton(AutomationElement win, PropertyCondition btnCond, Predicate<string> match)
        {
            var buttons = win.FindAll(TreeScope.Descendants, btnCond);
            foreach (AutomationElement b in buttons)
            {
                if (match(b.Current.Name ?? string.Empty))
                {
                    return b;
                }
            }
            return null;
        }

        private static void Invoke(AutomationElement element)
        {
            object pattern;
            if (element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
            {
                ((InvokePattern)pattern).Invoke();
            }
        }

        private static void TryCloseSettings(AutomationElement win, Action<string> logCallback)
        {
            try
            {
                var btnCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                var buttons = win.FindAll(TreeScope.Descendants, btnCond);
                foreach (AutomationElement b in buttons)
                {
                    string n = b.Current.Name ?? string.Empty;
                    if (n.Equals("Закрыть Настройки", StringComparison.OrdinalIgnoreCase) ||
                        n.Equals("Close Settings", StringComparison.OrdinalIgnoreCase))
                    {
                        Invoke(b);
                        return;
                    }
                }
            }
            catch
            {
                // ignore, fall back to WM_CLOSE
            }
            CloseSettingsWindow();
        }

        private static void CloseSettingsWindow()
        {
            IntPtr frame = FindWindow("ApplicationFrameWindow", "Настройки");
            if (frame == IntPtr.Zero)
            {
                frame = FindWindow("ApplicationFrameWindow", "Settings");
            }
            if (frame != IntPtr.Zero)
            {
                PostMessage(frame, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                Thread.Sleep(1500);
            }
        }
    }
}
