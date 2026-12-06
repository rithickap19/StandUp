using System.Windows.Forms.Automation;
using StandUp.App.Platform;
using StandUp.Core.Engine;
using StandUp.Core.Formatting;
using StandUp.Core.Settings;

namespace StandUp.App.Ui;

internal sealed class WidgetForm : Form
{
    private readonly TimeProvider clock;
    private readonly Log log;
    private readonly Label timeLabel = new() { AccessibleRole = AccessibleRole.Clock, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label phaseLabel = new() { AutoEllipsis = true, LiveSetting = AutomationLiveSetting.Polite };
    private readonly Button pause = CreateButton(0, "Pause timer");
    private readonly Button skip = CreateButton(1, "Skip break");
    private readonly Button settings = CreateButton(2, "Settings");
    private readonly Button minimize = CreateButton(3, "Hide to tray");
    private readonly ToolTip tooltips = new();
    private readonly System.Windows.Forms.Timer repaint = new();
    private readonly SolidBrush accent = new(Color.Empty);
    private readonly Pen border = new(Color.Empty);
    private readonly Font timeFont = CreateFont("Segoe UI Variable Display", 21, FontStyle.Bold);
    private readonly Font phaseFont = new("Segoe UI", 9);
    private readonly Font buttonFont = CreateFont("Segoe MDL2 Assets", 10.5f, FontStyle.Regular);
    private readonly bool hasGlyphFont;
    private Theme theme;
    private ThemeMode themeMode;
    private TimerSnapshot snapshot;
    private string? notice;
    private DateTimeOffset noticeUntil;
    private int progressWidth;
    private SettingsPanel? settingsPanel;

    internal WidgetForm(TimerSnapshot snapshot, AppSettings preferences, TimeProvider clock, Log log)
    {
        this.snapshot = snapshot;
        this.clock = clock;
        this.log = log;
        themeMode = preferences.Theme;
        theme = Theme.Resolve(themeMode, log);
        hasGlyphFont = string.Equals(buttonFont.Name, "Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase);

        Text = Application.ProductName;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = preferences.AlwaysOnTop;
        DoubleBuffered = true;
        timeLabel.Font = timeFont;
        phaseLabel.Font = phaseFont;
        foreach (var button in new[] { pause, skip, settings, minimize })
        {
            button.Font = buttonFont;
            button.Enter += (_, _) => PaintFocus(button);
            button.Leave += (_, _) => PaintFocus(button);
            tooltips.SetToolTip(button, button.AccessibleName);
        }

        skip.Text = Glyphs.Skip(hasGlyphFont);
        settings.Text = Glyphs.Settings(hasGlyphFont);
        minimize.Text = Glyphs.Minimize(hasGlyphFont);
        pause.Click += (_, _) => PauseRequested?.Invoke(this, EventArgs.Empty);
        skip.Click += (_, _) => SkipRequested?.Invoke(this, EventArgs.Empty);
        settings.Click += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
        minimize.Click += (_, _) => HideRequested?.Invoke(this, EventArgs.Empty);
        repaint.Tick += (_, _) => RefreshDisplay();
        MouseDown += BeginDrag;
        timeLabel.MouseDown += BeginDrag;
        phaseLabel.MouseDown += BeginDrag;

        Controls.AddRange([timeLabel, phaseLabel, pause, skip, settings, minimize]);
        ApplyTheme(themeMode);
        Render(snapshot);
    }

    internal event EventHandler? PauseRequested;
    internal event EventHandler? SkipRequested;
    internal event EventHandler? SettingsRequested;
    internal event EventHandler? HideRequested;

    protected override bool ShowWithoutActivation => true;

    internal bool IsEditingSettings => settingsPanel is not null;

    internal void ShowSettings(SettingsPanel panel)
    {
        settingsPanel = panel;
        repaint.Stop();
        foreach (Control control in Controls)
        {
            control.Hide();
        }

        panel.Dock = DockStyle.Fill;
        panel.ApplyTheme(theme);
        Controls.Add(panel);
        AcceptButton = panel.SaveButton;
        CancelButton = panel.CancelButton;
        LayoutCompactView();
        panel.SelectNextControl(null, forward: true, tabStopOnly: true, nested: true, wrap: true);
    }

    internal void CloseSettings(AppSettings preferences)
    {
        if (settingsPanel is not { } panel)
        {
            return;
        }

        settingsPanel = null;
        AcceptButton = null;
        CancelButton = null;
        Controls.Remove(panel);
        panel.Dispose();
        timeLabel.Show();
        phaseLabel.Show();
        ApplyTheme(preferences.Theme);
        LayoutCompactView();
        UpdateRepaint();
    }

    internal void Render(TimerSnapshot next)
    {
        snapshot = next;
        var pauseLabel = next.IsPaused ? "Resume timer" : "Pause timer";
        pause.Text = Glyphs.Pause(hasGlyphFont, next.IsPaused);
        pause.AccessibleName = pauseLabel;
        pause.AccessibleDescription = pauseLabel;
        tooltips.SetToolTip(pause, pauseLabel);
        timeLabel.AccessibleName = next.Phase == Phase.Break ? "Break time remaining" : "Time until next break";
        LayoutCompactView();
        RefreshDisplay();
    }

    internal void ShowNotice(string text, TimeSpan? duration = null)
    {
        notice = text;
        noticeUntil = clock.GetUtcNow() + (duration ?? TimeSpan.FromSeconds(6));
        RefreshDisplay();
    }

    internal void ApplyTheme(ThemeMode mode)
    {
        themeMode = mode;
        theme = Theme.Resolve(mode, log);
        BackColor = theme.Surface;
        timeLabel.ForeColor = theme.Text;
        phaseLabel.ForeColor = theme.Muted;
        border.Color = theme.Border;
        settingsPanel?.ApplyTheme(theme);
        foreach (var button in new[] { pause, skip, settings, minimize })
        {
            button.BackColor = theme.Surface;
            button.ForeColor = theme.Text;
            button.FlatAppearance.MouseOverBackColor = theme.Hover;
            button.FlatAppearance.MouseDownBackColor = theme.Pressed;
            PaintFocus(button);
        }

        RefreshDisplay();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.PreferRoundedCorners(Handle);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutCompactView();
        RefreshDisplay();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            LayoutCompactView();
        }

        UpdateRepaint();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (repaint is not null)
        {
            UpdateRepaint();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (Visible)
            {
                HideRequested?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int settingChange = 0x001A;
        base.WndProc(ref m);
        if (m.Msg == settingChange && log is not null)
        {
            ApplyTheme(themeMode);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        if (settingsPanel is null)
        {
            e.Graphics.FillRectangle(accent, 0, ClientSize.Height - ScaleLogical(2), progressWidth, ScaleLogical(2));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            repaint.Stop();
            repaint.Dispose();
            tooltips.Dispose();
        }

        base.Dispose(disposing);
        if (disposing)
        {
            accent.Dispose();
            border.Dispose();
            timeFont.Dispose();
            phaseFont.Dispose();
            buttonFont.Dispose();
        }
    }

    private void LayoutCompactView()
    {
        if (settingsPanel is not null)
        {
            var area = Screen.FromControl(this).WorkingArea;
            ClientSize = new(Math.Min(ScaleLogical(320), area.Width), Math.Min(ScaleLogical(480), area.Height));
            return;
        }

        ClientSize = new(ScaleLogical(260), ScaleLogical(64));
        int buttonLeft = 220;
        foreach (var button in new[] { minimize, settings, skip, pause })
        {
            if (button == skip && snapshot.Phase != Phase.Break)
            {
                skip.Visible = false;
                continue;
            }

            button.Bounds = new(ScaleLogical(buttonLeft), ScaleLogical(8), ScaleLogical(28), ScaleLogical(28));
            button.Visible = true;
            buttonLeft -= 32;
        }

        timeLabel.Bounds = new(ScaleLogical(12), ScaleLogical(4), ScaleLogical(buttonLeft + 19), ScaleLogical(36));
        phaseLabel.Bounds = new(ScaleLogical(12), ScaleLogical(41), ScaleLogical(236), ScaleLogical(18));
    }

    private void UpdateRepaint()
    {
        if (!Disposing && Visible && WindowState != FormWindowState.Minimized && settingsPanel is null)
        {
            RefreshDisplay();
            repaint.Start();
        }
        else
        {
            repaint.Stop();
        }
    }

    private void RefreshDisplay()
    {
        var now = clock.GetUtcNow();
        var remaining = snapshot.EndsAtUtc is { } end ? end - now : snapshot.Remaining;
        Span<char> text = stackalloc char[16];
        if (TimeFormat.TryFormat(remaining, text, out var count) && !text[..count].SequenceEqual(timeLabel.Text.AsSpan()))
        {
            timeLabel.Text = new(text[..count]);
        }

        if (notice is not null && now >= noticeUntil)
        {
            notice = null;
        }

        string phaseText = notice ?? (snapshot.IsPaused ? "Paused" : snapshot.Phase == Phase.Break ? "Break time" : "Next break");
        if (phaseLabel.Text != phaseText)
        {
            phaseLabel.Text = phaseText;
        }

        var fill = snapshot.PhaseLength > TimeSpan.Zero
            ? Math.Clamp(1 - remaining.TotalSeconds / snapshot.PhaseLength.TotalSeconds, 0, 1)
            : 0;
        int width = (int)Math.Round(ClientSize.Width * fill);
        var color = notice is not null || snapshot.IsPaused ? theme.Paused
            : snapshot.Phase == Phase.Break ? theme.Break : theme.Work;
        if (width != progressWidth || accent.Color != color)
        {
            progressWidth = width;
            accent.Color = color;
            Invalidate(new Rectangle(0, ClientSize.Height - ScaleLogical(2), ClientSize.Width, ScaleLogical(2)));
        }

        repaint.Interval = 1000 - now.Millisecond;
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            NativeMethods.StartWindowDrag(Handle);
        }
    }

    private void PaintFocus(Button button)
    {
        button.FlatAppearance.BorderSize = button.Focused ? ScaleLogical(2) : 0;
        button.FlatAppearance.BorderColor = theme.Focus;
    }

    private int ScaleLogical(int value) => (int)Math.Round(value * DeviceDpi / 96d);

    private static Button CreateButton(int index, string label) => new()
    {
        TabIndex = index,
        AccessibleName = label,
        AccessibleDescription = label,
        FlatStyle = FlatStyle.Flat,
        Margin = Padding.Empty,
        UseVisualStyleBackColor = false,
    };

    private static Font CreateFont(string family, float size, FontStyle style)
    {
        var font = new Font(family, size, style, GraphicsUnit.Point);
        if (string.Equals(font.Name, family, StringComparison.OrdinalIgnoreCase))
        {
            return font;
        }

        font.Dispose();
        return new Font("Segoe UI", size, style, GraphicsUnit.Point);
    }
}
