# BrowserGuard

Windows application that monitors your default browser and automatically resets it to your preferred browser.

## Why do you need this?

There are many situations where you need to keep a specific browser as default:

### Personal use
- You prefer a specific browser but sometimes other apps change your default
- You want consistency across all links opening in your chosen browser

### Enterprise / Organization use
- **Corporate policies**: Your IT department mandates using a specific browser for security compliance
- **Software compatibility**: Certain internal tools work only with a specific browser
- **Testing**: QA teams need to test in a specific browser environment
- **Kiosk mode**: Public computers that should always open links in a designated browser

### The problem
Windows and various applications frequently change the default browser (updates, new browser installations, user actions). There's no built-in Windows setting to permanently lock the default browser.

### The solution
BrowserGuard continuously monitors your default browser and automatically restores it to your preferred one whenever it changes.

## Features

- Monitors default browser at configurable interval
- Automatically resets to your preferred browser
- System tray application - runs in background
- Customizable preferred browser
- Add to Windows startup option

## Installation

1. Download the latest release
2. Run `BrowserGuard.exe`
3. On first run, enter your preferred browser name (e.g., Chrome, Edge)

## Configuration

Edit `config.ini`:
```
preferredBrowser=Chrome
method=auto
checkInterval=15000
```

| Parameter | Description | Default |
|-----------|-------------|---------|
| preferredBrowser | Browser name to check (Chrome, Edge, Firefox) | Chrome |
| method | Restore method: `auto`, `win10` (SendKeys) или `win11` (UIA) | auto |
| checkInterval | Check interval in milliseconds | 15000 |

Legacy key `usePowerShellMethod=1` is read as `method=win10`.

## Methods

The method can be changed in the tray menu ("Метод восстановления"):

### Win10 (SendKeys)
The v1.0 method: opens `ms-settings:defaultapps` and simulates keyboard input via SendKeys. Requires the Settings window in the foreground.

### Win11 (UIA) - recommended on Windows 11
Uses UI Automation: opens `ms-settings:defaultapps`, types the browser name into the app search box, opens the app page and clicks the "make default" button. No focus stealing, no fragile Tab sequences; the Settings window may even stay in the background. Verified on Windows 11 25H2.

### Auto
Selects the method by Windows build: >= 22000 → Win11 (UIA), else Win10 (SendKeys).

## Requirements

- Windows 10+
- .NET Framework 4.8

## License

MIT