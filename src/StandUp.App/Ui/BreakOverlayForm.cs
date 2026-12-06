namespace StandUp.App.Ui;

internal sealed class BreakOverlayForm : Form
{
    private readonly Label countdown;
    private readonly Button muteButton;
    private readonly Font headingFont = new("Segoe UI", 32, FontStyle.Bold);
    private readonly Font timeFont = new("Segoe UI", 88, FontStyle.Bold);
    private readonly Font controlFont = new("Segoe UI", 14);

    internal BreakOverlayForm(Rectangle monitor, Theme theme, Action skip, Action extend, Action mute)
    {
        Text = Application.ProductName + " — Break";
        AccessibleName = Application.ProductName + " break";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Bounds = monitor;
        BackColor = theme.Surface;
        ForeColor = theme.Text;

        var heading = new Label { Text = "Break time", Font = headingFont, AutoSize = true, Anchor = AnchorStyles.None };
        countdown = new Label
        {
            AccessibleName = "Break time remaining",
            AccessibleRole = AccessibleRole.Clock,
            Font = timeFont,
            ForeColor = theme.Break,
            AutoSize = true,
            Anchor = AnchorStyles.None,
        };

        var actions = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, WrapContents = false };
        var skipButton = CreateButton("Skip break", theme);
        var extendButton = CreateButton("Add 2 minutes", theme);
        muteButton = CreateButton("Mute sound", theme);
        skipButton.Click += (_, _) => skip();
        extendButton.Click += (_, _) => extend();
        muteButton.Click += (_, _) => mute();
        actions.Controls.AddRange([skipButton, extendButton, muteButton]);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        body.Controls.Add(heading, 0, 1);
        body.Controls.Add(countdown, 0, 2);
        body.Controls.Add(actions, 0, 3);
        Controls.Add(body);
    }

    internal void SetCountdown(ReadOnlySpan<char> display)
    {
        if (!display.SequenceEqual(countdown.Text.AsSpan()))
        {
            countdown.Text = new(display);
        }
    }

    internal void MarkSoundMuted()
    {
        muteButton.Text = "Sound muted";
        muteButton.AccessibleName = muteButton.Text;
        muteButton.Enabled = false;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        e.Cancel |= e.CloseReason == CloseReason.UserClosing;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            headingFont.Dispose();
            timeFont.Dispose();
            controlFont.Dispose();
        }
    }

    private Button CreateButton(string text, Theme theme)
    {
        var button = new Button
        {
            Text = text,
            AccessibleName = text,
            Font = controlFont,
            Padding = new Padding(16, 8, 16, 8),
            Margin = new Padding(8),
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = theme.Surface,
            ForeColor = theme.Text,
        };
        button.FlatAppearance.BorderColor = theme.Muted;
        button.FlatAppearance.MouseOverBackColor = theme.Hover;
        button.FlatAppearance.MouseDownBackColor = theme.Pressed;
        return button;
    }
}
