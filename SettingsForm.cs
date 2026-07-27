using System.Drawing;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class SettingsForm : Form
{
    private const int SwRestore = 9;

    private readonly Func<HotkeyChangeResult> _beginHotkeyChange;
    private readonly Func<HotkeyGesture, HotkeyChangeResult> _applyHotkeyChange;
    private readonly Func<HotkeyChangeResult> _cancelHotkeyChange;
    private readonly KeyboardCapture _keyboardCapture = new();
    private readonly Label _hotkeyValueLabel;
    private readonly Label _statusLabel;
    private readonly Button _changeButton;
    private readonly Button _cancelButton;
    private string _currentHotkeyText;
    private bool _allowClose;

    public SettingsForm(
        HotkeyGesture currentHotkey,
        Func<HotkeyChangeResult> beginHotkeyChange,
        Func<HotkeyGesture, HotkeyChangeResult> applyHotkeyChange,
        Func<HotkeyChangeResult> cancelHotkeyChange)
    {
        _beginHotkeyChange = beginHotkeyChange;
        _applyHotkeyChange = applyHotkeyChange;
        _cancelHotkeyChange = cancelHotkeyChange;
        _currentHotkeyText = currentHotkey.DisplayText;

        Text = "WindowShot — Настройки";
        ClientSize = new Size(540, 240);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9F);

        var headingLabel = new Label
        {
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Location = new Point(24, 22),
            Text = "Глобальная горячая клавиша"
        };

        _hotkeyValueLabel = new Label
        {
            AutoSize = false,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 11F),
            Location = new Point(24, 52),
            Size = new Size(340, 36),
            Text = _currentHotkeyText,
            TextAlign = ContentAlignment.MiddleCenter
        };

        _changeButton = new Button
        {
            Location = new Point(380, 51),
            Size = new Size(130, 38),
            TabIndex = 0,
            Text = "ИЗМЕНИТЬ",
            UseVisualStyleBackColor = true
        };
        _changeButton.Click += ChangeButtonClicked;

        _cancelButton = new Button
        {
            Location = new Point(380, 51),
            Size = new Size(130, 38),
            TabIndex = 0,
            Text = "Отмена",
            UseVisualStyleBackColor = true,
            Visible = false
        };
        _cancelButton.Click += (_, _) => CancelCapture();

        _statusLabel = new Label
        {
            AutoSize = false,
            ForeColor = SystemColors.GrayText,
            Location = new Point(24, 104),
            Size = new Size(486, 52),
            Text = "Нажмите «Изменить», чтобы назначить другую комбинацию."
        };

        var exitButton = new Button
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Location = new Point(288, 180),
            Size = new Size(222, 36),
            TabIndex = 1,
            Text = "ПОЛНОСТЬЮ ЗАКРЫТЬ",
            UseVisualStyleBackColor = true
        };
        exitButton.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        Controls.AddRange(
        [
            headingLabel,
            _hotkeyValueLabel,
            _changeButton,
            _cancelButton,
            _statusLabel,
            exitButton
        ]);

        _keyboardCapture.GestureCaptured += KeyboardCaptureGestureCaptured;
        _keyboardCapture.InvalidCombinationEntered += (_, _) =>
            ShowError(
                "F1–F24 можно назначить отдельно. Для остальных клавиш " +
                "добавьте Ctrl, Alt, Shift или Win.");
        _keyboardCapture.CancelRequested += (_, _) => CancelCapture();
    }

    public event EventHandler? ExitRequested;

    public event EventHandler? HiddenByUser;

    public void ShowAndActivate()
    {
        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        ShowWindow(Handle, SwRestore);
        BringToFront();
        Activate();
        SetForegroundWindow(Handle);
    }

    public void ShowHotkeyError(string message)
    {
        ShowError(message);
    }

    public void PrepareForExit()
    {
        _allowClose = true;
        _keyboardCapture.Stop();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;

            if (_keyboardCapture.IsCapturing)
            {
                CancelCapture();
            }

            Hide();
            HiddenByUser?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _keyboardCapture.Dispose();
        }

        base.Dispose(disposing);
    }

    private void ChangeButtonClicked(object? sender, EventArgs e)
    {
        var result = _beginHotkeyChange();
        if (!result.Success)
        {
            ShowError(result.ErrorMessage ?? "Не удалось начать переназначение.");
            return;
        }

        try
        {
            _keyboardCapture.Start();
            SetCaptureMode(true);
            ShowStatus(
                "Нажмите F1–F24 либо Ctrl, Alt, Shift или Win + другую клавишу.",
                SystemColors.ControlText);
        }
        catch (Exception exception)
        {
            _cancelHotkeyChange();
            ShowError($"Не удалось включить режим ожидания: {exception.Message}");
        }
    }

    private void KeyboardCaptureGestureCaptured(
        object? sender,
        HotkeyCapturedEventArgs e)
    {
        var result = _applyHotkeyChange(e.Gesture);
        if (!result.Success)
        {
            ShowError(result.ErrorMessage ?? "Эта комбинация недоступна.");
            return;
        }

        _keyboardCapture.Stop();
        SetCaptureMode(false);
        _currentHotkeyText = e.Gesture.DisplayText;
        _hotkeyValueLabel.Text = _currentHotkeyText;
        ShowStatus($"Сохранено: {e.Gesture.DisplayText}", Color.DarkGreen);

        MessageBox.Show(
            $"Новая горячая клавиша: {e.Gesture.DisplayText}",
            "WindowShot",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void CancelCapture()
    {
        if (!_keyboardCapture.IsCapturing)
        {
            return;
        }

        _keyboardCapture.Stop();
        var result = _cancelHotkeyChange();
        SetCaptureMode(false);

        if (result.Success)
        {
            _hotkeyValueLabel.Text = _currentHotkeyText;
            ShowStatus("Изменение отменено.", SystemColors.GrayText);
        }
        else
        {
            ShowError(result.ErrorMessage ?? "Не удалось восстановить горячую клавишу.");
        }
    }

    private void SetCaptureMode(bool enabled)
    {
        _changeButton.Visible = !enabled;
        _cancelButton.Visible = enabled;
        _hotkeyValueLabel.Text = enabled ? "Ожидание комбинации…" : _currentHotkeyText;
    }

    private void ShowError(string message)
    {
        ShowStatus(message, Color.Firebrick);
    }

    private void ShowStatus(string message, Color color)
    {
        _statusLabel.ForeColor = color;
        _statusLabel.Text = message;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr windowHandle, int command);
}
