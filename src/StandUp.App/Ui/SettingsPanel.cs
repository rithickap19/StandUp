using System.Globalization;
using StandUp.App.Services;
using StandUp.Core.Settings;

namespace StandUp.App.Ui;

internal sealed class SettingsPanel : UserControl
{
    private readonly SettingsEditor editor;
    private readonly AppSettings original;
    private readonly TableLayoutPanel fields = new() { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
    private readonly NumericUpDown interval = Number(480, "Remind me every (minutes)");
    private readonly NumericUpDown duration = Number(60, "Break length (minutes)");
    private readonly Label intervalError = MessageLabel();
    private readonly Label breakError = MessageLabel();
    private readonly Label status = MessageLabel();
    private readonly CheckBox sound = Check("Play a sound");
    private readonly RadioButton defaultSound = new() { Text = "Default chime", AutoSize = true, FlatStyle = FlatStyle.Flat };
    private readonly RadioButton customSound = new() { Text = "Custom file", AutoSize = true, FlatStyle = FlatStyle.Flat };
    private readonly TextBox soundName = new() { AccessibleName = "Custom sound file", ReadOnly = true, Width = 170 };
    private readonly TrackBar volume = new() { AccessibleName = "Volume", Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Width = 110 };
    private readonly CheckBox autostart = Check("Start with Windows");
    private readonly CheckBox minimized = Check("Start minimized on login");
    private readonly CheckBox topmost = Check("Keep widget on top");
    private readonly CheckBox showOnBreak = Check("Show widget when a break starts");
    private readonly CheckBox lowMemory = Check("Low-memory mode (free UI in tray)");
    private readonly ComboBox theme = new() { AccessibleName = "Theme", DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly Button test = ButtonWithText("Test");
    private readonly Button apply = ButtonWithText("Save");
    private readonly Button cancel = ButtonWithText("Cancel");
    private string? selectedPath;
    private string? selectedName;

    internal SettingsPanel(SettingsEditor editor)
    {
        this.editor = editor;
        original = editor.Current;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScroll = true;
        Padding = new Padding(12, 8, 12, 8);
        var back = ButtonWithText("←");
        back.AccessibleName = "Back";
        back.AutoSize = false;
        back.Width = 32;
        var browse = ButtonWithText("Browse");
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        Add(Wrap(back, LabelWithText("Settings")));
        Add(LabelWithText("Remind me every (minutes)"), interval);
        Add(intervalError);
        Add(LabelWithText("Break length (minutes)"), duration);
        Add(breakError);
        Add(sound);
        Add(Wrap(defaultSound, customSound));
        Add(Wrap(soundName, browse));
        Add(Wrap(LabelWithText("Volume"), volume, test));
        Add(autostart);
        Add(minimized);
        Add(topmost);
        Add(showOnBreak);
        Add(lowMemory);
        Add(LabelWithText("Theme"), theme);
        Add(LabelWithText("Saving a new interval restarts the timer."));
        Add(status);
        var actions = Wrap(apply, cancel);
        actions.FlowDirection = FlowDirection.RightToLeft;
        actions.Dock = DockStyle.Fill;
        Add(actions);
        Controls.Add(fields);

        interval.Value = original.IntervalMinutes;
        duration.Value = original.BreakMinutes;
        sound.Checked = original.Sound.Enabled;
        selectedName = original.Sound.CustomFileName;
        soundName.Text = selectedName ?? string.Empty;
        customSound.Checked = original.Sound.Source == SoundSource.Custom;
        defaultSound.Checked = !customSound.Checked;
        volume.Value = original.Sound.Volume;
        autostart.Checked = original.StartWithWindows;
        minimized.Checked = original.StartMinimizedOnLogin;
        topmost.Checked = original.AlwaysOnTop;
        showOnBreak.Checked = original.ShowWidgetOnBreak;
        lowMemory.Checked = original.LowMemoryMode;
        theme.Items.AddRange(["System", "Light", "Dark"]);
        theme.SelectedIndex = (int)original.Theme;

        interval.TextChanged += (_, _) => ValidateFields();
        duration.TextChanged += (_, _) => ValidateFields();
        sound.CheckedChanged += (_, _) => ValidateFields();
        customSound.CheckedChanged += (_, _) => ValidateFields();
        theme.SelectedIndexChanged += (_, _) => ThemePreview?.Invoke((ThemeMode)theme.SelectedIndex);
        browse.Click += Browse;
        test.Click += (_, _) =>
        {
            var candidate = Candidate();
            status.Text = editor.Test(candidate, customSound.Checked ? selectedPath : null)
                ? string.Empty : "Sound unavailable. Check the file or your audio device.";
        };
        back.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        cancel.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        apply.Click += Save;
        ValidateFields();
    }

    internal event EventHandler? CloseRequested;
    internal event EventHandler? IntervalChanged;
    internal event Action<ThemeMode>? ThemePreview;

    internal IButtonControl SaveButton => apply;
    internal IButtonControl CancelButton => cancel;

    internal void ApplyTheme(Theme palette)
    {
        BackColor = palette.Surface;
        ApplyColors(fields, palette);
        intervalError.ForeColor = palette.Danger;
        breakError.ForeColor = palette.Danger;
        status.ForeColor = palette.Danger;
    }

    private static void ApplyColors(Control parent, Theme palette)
    {
        foreach (Control control in parent.Controls)
        {
            control.ForeColor = palette.Text;
            control.BackColor = palette.Surface;
            ApplyColors(control, palette);
        }
    }

    private AppSettings Candidate() => original with
    {
        IntervalMinutes = ReadNumber(interval),
        BreakMinutes = ReadNumber(duration),
        Sound = new SoundSettings
        {
            Enabled = sound.Checked,
            Source = customSound.Checked ? SoundSource.Custom : SoundSource.Default,
            CustomFileName = selectedName,
            Volume = volume.Value,
        },
        StartWithWindows = autostart.Checked,
        StartMinimizedOnLogin = minimized.Checked,
        AlwaysOnTop = topmost.Checked,
        ShowWidgetOnBreak = showOnBreak.Checked,
        LowMemoryMode = lowMemory.Checked,
        Theme = (ThemeMode)theme.SelectedIndex,
    };

    private void ValidateFields()
    {
        customSound.Enabled = selectedName is not null;
        test.Enabled = sound.Checked;
        var errors = SettingsValidator.Validate(Candidate());
        intervalError.Text = errors.FirstOrDefault(error => error.Field == "intervalMinutes")?.Message ?? string.Empty;
        breakError.Text = errors.FirstOrDefault(error => error.Field == "breakMinutes")?.Message ?? string.Empty;
        intervalError.Visible = intervalError.Text.Length != 0;
        breakError.Visible = breakError.Text.Length != 0;
        apply.Enabled = errors.Count == 0;
    }

    private void Browse(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Audio (*.mp3;*.wav)|*.mp3;*.wav",
            CheckFileExists = true,
            RestoreDirectory = true,
            Title = "Choose alert sound",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (!SettingsEditor.TryGetSoundName(dialog.FileName, out string name))
        {
            status.Text = "Choose an existing .mp3 or .wav file up to 10 MB.";
            return;
        }

        selectedPath = dialog.FileName;
        selectedName = name;
        soundName.Text = Path.GetFileName(selectedPath);
        customSound.Enabled = true;
        customSound.Checked = true;
        status.Text = string.Empty;
        ValidateFields();
    }

    private void Save(object? sender, EventArgs e)
    {
        var candidate = Candidate();
        var result = editor.Save(candidate, customSound.Checked ? selectedPath : null);
        if (!result.Ok)
        {
            status.Text = result.Errors[0].Message;
            return;
        }

        if (candidate.IntervalMinutes != original.IntervalMinutes)
        {
            IntervalChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Add(Control left, Control? right = null)
    {
        int row = fields.RowCount++;
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(left, 0, row);
        if (right is null)
        {
            fields.SetColumnSpan(left, 2);
        }
        else
        {
            fields.Controls.Add(right, 1, row);
        }
    }

    private static FlowLayoutPanel Wrap(params Control[] controls)
    {
        var layout = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        layout.Controls.AddRange(controls);
        return layout;
    }

    private static int ReadNumber(NumericUpDown control) =>
        int.TryParse(control.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number : 0;

    private static NumericUpDown Number(int max, string name) =>
        new() { Minimum = 1, Maximum = max, AccessibleName = name, Width = 68 };

    private static Label LabelWithText(string text) => new() { Text = text, AutoSize = true };
    private static Label MessageLabel() => new() { AutoSize = true, MaximumSize = new Size(270, 0) };
    private static CheckBox Check(string text) => new() { Text = text, AutoSize = true };
    private static Button ButtonWithText(string text) => new() { Text = text, AutoSize = true };
}
