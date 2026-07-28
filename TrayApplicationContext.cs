using System.Drawing;

namespace WindowShot;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly ActiveMonitorCapture _capture = new();
    private readonly ClipboardService _clipboard = new();
    private readonly ShutterSoundService _shutterSound = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly HotkeyManager _hotkey = new();
    private readonly SingleInstanceCoordinator _instanceCoordinator;
    private readonly AppSettings _settings;
    private readonly SettingsForm _settingsForm;
    private readonly NotifyIcon _notifyIcon;
    private bool _disposed;

    public TrayApplicationContext(SingleInstanceCoordinator instanceCoordinator)
    {
        _instanceCoordinator = instanceCoordinator;
        _settings = _settingsStore.Load();
        var savedHotkey = _settings.GetHotkey();

        _settingsForm = new SettingsForm(
            savedHotkey,
            BeginHotkeyChange,
            ApplyHotkeyChange,
            CancelHotkeyChange);
        _settingsForm.ExitRequested += (_, _) => ExitThread();
        _settingsForm.HiddenByUser += SettingsFormHiddenByUser;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Сделать снимок", null, CaptureMenuItemClicked);
        menu.Items.Add("Настройки", null, (_, _) => ShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitThread());

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = $"WindowShot — {savedHotkey.DisplayText}",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();

        _hotkey.Pressed += (_, _) => CaptureActiveMonitor();
        if (!_hotkey.TryRegister(savedHotkey, out var errorMessage))
        {
            _settingsForm.ShowHotkeyError(errorMessage!);
        }

        _instanceCoordinator.ShowSettingsRequested += InstanceShowSettingsRequested;
        _instanceCoordinator.StartListening();
        _settingsForm.ShowAndActivate();
    }

    private async void CaptureMenuItemClicked(object? sender, EventArgs e)
    {
        _notifyIcon.ContextMenuStrip?.Close();
        await Task.Delay(150);

        if (!_disposed)
        {
            CaptureActiveMonitor();
        }
    }

    private void CaptureActiveMonitor()
    {
        try
        {
            using var image = _capture.Capture();
            _clipboard.SetImage(image);
            _shutterSound.Play();
            ShowNotification(
                "Снимок скопирован",
                "Изображение помещено в буфер обмена.",
                ToolTipIcon.Info);
        }
        catch (Exception exception)
        {
            ShowNotification(
                "Не удалось сделать снимок",
                exception.Message,
                ToolTipIcon.Error);
        }
    }

    private HotkeyChangeResult BeginHotkeyChange()
    {
        try
        {
            _hotkey.Suspend();
            return HotkeyChangeResult.Succeeded();
        }
        catch (Exception exception)
        {
            return HotkeyChangeResult.Failed(exception.Message);
        }
    }

    private HotkeyChangeResult ApplyHotkeyChange(HotkeyGesture newHotkey)
    {
        var oldHotkey = _hotkey.Current ?? _settings.GetHotkey();

        if (!_hotkey.TryChange(newHotkey, out var registrationError))
        {
            return HotkeyChangeResult.Failed(registrationError!);
        }

        try
        {
            _settings.SetHotkey(newHotkey);
            _settingsStore.Save(_settings);
            _notifyIcon.Text = $"WindowShot — {newHotkey.DisplayText}";
            return HotkeyChangeResult.Succeeded();
        }
        catch (Exception exception)
        {
            _hotkey.Suspend();
            _hotkey.TryChange(oldHotkey, out _);
            _settings.SetHotkey(oldHotkey);
            return HotkeyChangeResult.Failed(
                $"Не удалось сохранить настройку: {exception.Message}");
        }
    }

    private HotkeyChangeResult CancelHotkeyChange()
    {
        return _hotkey.TryResume(out var errorMessage)
            ? HotkeyChangeResult.Succeeded()
            : HotkeyChangeResult.Failed(errorMessage!);
    }

    private void SettingsFormHiddenByUser(object? sender, EventArgs e)
    {
        if (_settings.BackgroundNoticeShown)
        {
            return;
        }

        ShowNotification(
            "WindowShot",
            "WindowShot продолжает работать в фоне",
            ToolTipIcon.Info);

        _settings.BackgroundNoticeShown = true;
        try
        {
            _settingsStore.Save(_settings);
        }
        catch
        {
            // Ошибка сохранения уведомления не должна мешать работе приложения.
        }
    }

    private void InstanceShowSettingsRequested(object? sender, EventArgs e)
    {
        if (_settingsForm.IsDisposed || !_settingsForm.IsHandleCreated)
        {
            return;
        }

        try
        {
            _settingsForm.BeginInvoke(ShowSettings);
        }
        catch (InvalidOperationException)
        {
            // Приложение уже завершает работу.
        }
    }

    private void ShowSettings()
    {
        if (!_disposed)
        {
            _settingsForm.ShowAndActivate();
        }
    }

    private void ShowNotification(
        string title,
        string message,
        ToolTipIcon icon)
    {
        var safeMessage = message.Length <= 255 ? message : message[..252] + "...";
        _notifyIcon.ShowBalloonTip(2500, title, safeMessage, icon);
    }

    protected override void ExitThreadCore()
    {
        _settingsForm.PrepareForExit();
        _settingsForm.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _instanceCoordinator.ShowSettingsRequested -= InstanceShowSettingsRequested;
            _hotkey.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.ContextMenuStrip?.Dispose();
            _notifyIcon.Dispose();
            _settingsForm.Dispose();
        }

        base.Dispose(disposing);
    }
}
