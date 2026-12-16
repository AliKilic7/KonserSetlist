using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Small text-entry dialog that uses the app theme and rounded window corners.</summary>
internal static class KonserGirdiKutusu
{
    public static string? Show(string prompt, string caption, string defaultValue = "")
    {
        using var dialog = new TemaliGirdiDialog(prompt, caption, defaultValue);
        var owner = XtraForm.ActiveForm ?? Application.OpenForms.OfType<XtraForm>().LastOrDefault(form => form.Visible);
        var result = owner is null || owner.IsDisposed ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == DialogResult.OK ? dialog.Response : null;
    }
}

internal sealed class TemaliGirdiDialog : XtraForm
{
    private readonly TextEdit input = new();
    public string Response => input.Text;

    public TemaliGirdiDialog(string prompt, string caption, string defaultValue)
    {
        var safePrompt = prompt ?? string.Empty;
        using var promptFont = new Font("Segoe UI", 10F);
        var promptMeasured = TextRenderer.MeasureText(
            safePrompt,
            promptFont,
            new Size(486, 112),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
        var promptHeight = Math.Clamp(promptMeasured.Height + 8, 40, 112);
        var inputTop = 102 + promptHeight + 16;

        Text = caption;
        var dialogHeight = Math.Max(330, inputTop + 40 + 106);
        ClientSize = new Size(600, dialogHeight);
        MinimumSize = new Size(600, 330);
        MaximumSize = new Size(600, dialogHeight);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var brand = MakeLabel("ÇAL BAKALIM  ·  BİLGİ GİRİŞİ", new Point(30, 22), new Size(460, 22), 9F, FontStyle.Bold, Color.FromArgb(215, 38, 30));
        var heading = MakeLabel(caption, new Point(30, 54), new Size(460, 36), 18F, FontStyle.Bold, Color.FromArgb(20, 20, 20));
        var promptLabel = MakeLabel(safePrompt, new Point(32, 102), new Size(486, promptHeight), 10F, FontStyle.Regular, Color.FromArgb(65, 65, 65));
        promptLabel.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        promptLabel.Appearance.Options.UseTextOptions = true;

        input.Location = new Point(30, inputTop);
        input.Size = new Size(486, 40);
        input.Text = defaultValue;

        var close = new SimpleButton
        {
            Text = "",
            Size = new Size(36, 34),
            Location = new Point(518, 16),
            DialogResult = DialogResult.Cancel,
            Appearance = { BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        UiTheme.SetSvgIcon(close, "svgimages/outlook%20inspired/close.svg", new Size(18, 18));
        close.Appearance.Options.UseBackColor = true;
        close.Appearance.Options.UseForeColor = true;

        var actions = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };
        var ok = MakeButton("Kaydet", DialogResult.OK, Color.FromArgb(215, 38, 30));
        var cancel = MakeButton("Vazgeç", DialogResult.Cancel, Color.FromArgb(244, 241, 236));
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);
        void LayoutActions()
        {
            cancel.Location = new Point(actions.ClientSize.Width - cancel.Width - 8, 8);
            ok.Location = new Point(cancel.Left - ok.Width - 8, 8);
        }
        actions.Resize += (_, _) => LayoutActions();
        LayoutActions();

        card.Controls.AddRange([brand, heading, promptLabel, input, close, actions]);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };
        UiTheme.ApplyRoundedWindowCorners(this);
        UiTheme.Apply(this);
    }

    private static LabelControl MakeLabel(string text, Point location, Size size, float fontSize, FontStyle fontStyle, Color color)
    {
        var label = new LabelControl
        {
            Text = text,
            Location = location,
            Size = size,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", fontSize, fontStyle), ForeColor = color }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }

    private static SimpleButton MakeButton(string text, DialogResult result, Color color)
    {
        var button = new SimpleButton
        {
            Text = text,
            Size = new Size(122, 40),
            Margin = new Padding(8, 0, 0, 0),
            DialogResult = result,
            Appearance = { BackColor = color, ForeColor = color.ToArgb() == Color.FromArgb(215, 38, 30).ToArgb() ? Color.White : Color.FromArgb(20, 20, 20), Font = new Font("Segoe UI", 10F, FontStyle.Bold) }
        };
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;
        return button;
    }
}
