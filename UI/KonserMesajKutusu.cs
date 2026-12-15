using DevExpress.XtraEditors;
using System.Drawing.Drawing2D;

namespace KonserSetlist.UI;

/// <summary>Shows application messages in the same concert theme as the main screens.</summary>
internal static class KonserMesajKutusu
{
    public static DialogResult Show(
        string text,
        string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None)
    {
        using var dialog = new TemaliMesajDialog(text, caption, buttons, icon);
        var owner = XtraForm.ActiveForm ?? Application.OpenForms.OfType<XtraForm>().LastOrDefault(form => form.Visible);
        return owner is null || owner.IsDisposed ? dialog.ShowDialog() : dialog.ShowDialog(owner);
    }
}

internal sealed class TemaliMesajDialog : XtraForm
{
    private const int BaseWidth = 660;

    public TemaliMesajDialog(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        var message = string.IsNullOrWhiteSpace(text) ? "İşlem tamamlandı." : text.Trim();
        var tone = DetermineTone(caption, message, buttons, icon);
        var title = string.IsNullOrWhiteSpace(caption) ? DefaultTitle(tone, buttons) : caption.Trim();
        using var messageFont = new Font("Segoe UI", 10F);
        var measured = TextRenderer.MeasureText(
            message,
            messageFont,
            new Size(470, 190),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
        var messageHeight = Math.Clamp(measured.Height + 16, 48, 190);

        Text = title;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(BaseWidth, Math.Clamp(messageHeight + 280, 320, 470));
        MinimumSize = new Size(BaseWidth, 320);
        MaximumSize = new Size(BaseWidth, 470);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(9, 12, 27);
        Font = new Font("Segoe UI", 10F);

        var backdrop = new UyariZeminiPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var brand = MakeLabel("KONSER SETLİST", new Point(30, 24), new Size(440, 22), 9F, FontStyle.Bold, Color.FromArgb(246, 167, 205));
        var heading = MakeLabel(title, new Point(30, 54), new Size(490, 38), 18F, FontStyle.Bold, Color.White);
        var close = new SimpleButton
        {
            Text = "",
            Size = new Size(36, 34),
            Location = new Point(554, 16),
            DialogResult = DialogResult.Cancel,
            Appearance = { BackColor = Color.FromArgb(45, 40, 68), ForeColor = Color.White }
        };
        UiTheme.SetSvgIcon(close, "svgimages/outlook%20inspired/close.svg", new Size(18, 18));
        close.Appearance.Options.UseBackColor = true;
        close.Appearance.Options.UseForeColor = true;

        var iconLabel = new LabelControl
        {
            // Keep the vector icon centered beside the full message, including
            // when an error wraps to several lines.
            Location = new Point(34, 106 + Math.Max(0, (messageHeight - 54) / 2)),
            Size = new Size(48, 54),
            ImageOptions =
            {
                SvgImage = UiTheme.GetSvgImage(ToneIconResource(tone)),
                SvgImageSize = new Size(32, 32),
                SvgImageColorizationMode = DevExpress.Utils.SvgImageColorizationMode.Full,
                Alignment = ContentAlignment.MiddleCenter
            }
        };
        iconLabel.Appearance.ForeColor = ToneColor(tone);
        iconLabel.Appearance.Options.UseForeColor = true;
        var messageLabel = MakeLabel(message, new Point(96, 106), new Size(468, messageHeight), 10F, FontStyle.Regular, Color.FromArgb(224, 225, 239));
        messageLabel.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        messageLabel.Appearance.Options.UseTextOptions = true;

        var actions = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };
        var (buttonsToShow, cancelResult) = CreateButtons(buttons);
        var actionButtons = new List<SimpleButton>();
        foreach (var (captionText, result, isPrimary) in buttonsToShow)
        {
            var buttonSize = new Size(isPrimary ? 126 : 110, 42);
            var button = new SimpleButton
            {
                Text = captionText,
                Size = buttonSize,
                DialogResult = result,
                Appearance =
                {
                    BackColor = isPrimary ? ToneColor(tone) : Color.FromArgb(61, 52, 96),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 10F, FontStyle.Bold)
                }
            };
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
            button.Appearance.Options.UseFont = true;
            actions.Controls.Add(button);
            actionButtons.Add(button);
            if (result == DialogResult.OK || result == DialogResult.Yes || result == DialogResult.Retry)
                AcceptButton = button;
            if (result == cancelResult) CancelButton = button;
        }
        void LayoutActionButtons()
        {
            var right = actions.ClientSize.Width - 8;
            foreach (var button in actionButtons)
            {
                right -= button.Width;
                button.Location = new Point(right, 8);
                right -= 8;
            }
        }
        actions.Resize += (_, _) => LayoutActionButtons();
        LayoutActionButtons();

        card.Controls.AddRange([brand, heading, close, iconLabel, messageLabel, actions]);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
        if (CancelButton is null) CancelButton = close;
        UiTheme.ApplyRoundedWindowCorners(this);
        UiTheme.Apply(this);
    }

    private static (IReadOnlyList<(string Caption, DialogResult Result, bool IsPrimary)> Buttons, DialogResult CancelResult)
        CreateButtons(MessageBoxButtons buttons)
    {
        return buttons switch
        {
            MessageBoxButtons.OKCancel => ([ ("Tamam", DialogResult.OK, true), ("Vazgeç", DialogResult.Cancel, false) ], DialogResult.Cancel),
            MessageBoxButtons.YesNo => ([ ("Evet", DialogResult.Yes, true), ("Hayır", DialogResult.No, false) ], DialogResult.No),
            MessageBoxButtons.YesNoCancel => ([ ("Evet", DialogResult.Yes, true), ("Hayır", DialogResult.No, false), ("İptal", DialogResult.Cancel, false) ], DialogResult.Cancel),
            MessageBoxButtons.RetryCancel => ([ ("Tekrar dene", DialogResult.Retry, true), ("Vazgeç", DialogResult.Cancel, false) ], DialogResult.Cancel),
            MessageBoxButtons.AbortRetryIgnore => ([ ("Tekrar dene", DialogResult.Retry, true), ("Yoksay", DialogResult.Ignore, false), ("Durdur", DialogResult.Abort, false) ], DialogResult.Abort),
            _ => ([ ("Tamam", DialogResult.OK, true) ], DialogResult.None)
        };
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

    private static MessageTone DetermineTone(string caption, string message, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        if (icon == MessageBoxIcon.Error || caption.Contains("hata", StringComparison.OrdinalIgnoreCase) ||
            caption.Contains("edilemedi", StringComparison.OrdinalIgnoreCase) || caption.Contains("geçersiz", StringComparison.OrdinalIgnoreCase))
            return MessageTone.Error;
        if (icon == MessageBoxIcon.Warning || caption.Contains("uyarı", StringComparison.OrdinalIgnoreCase) ||
            caption.Contains("değişiklik", StringComparison.OrdinalIgnoreCase) || caption.Contains("iptal", StringComparison.OrdinalIgnoreCase))
            return MessageTone.Warning;
        if (icon == MessageBoxIcon.Question || buttons != MessageBoxButtons.OK)
            return MessageTone.Question;
        if (caption.Contains("tamamlandı", StringComparison.OrdinalIgnoreCase) || caption.Contains("hazır", StringComparison.OrdinalIgnoreCase) ||
            caption.Contains("kaydedildi", StringComparison.OrdinalIgnoreCase) || message.Contains("teşekkürler", StringComparison.OrdinalIgnoreCase))
            return MessageTone.Success;
        return MessageTone.Information;
    }

    private static string DefaultTitle(MessageTone tone, MessageBoxButtons buttons) =>
        buttons != MessageBoxButtons.OK ? "Bir seçim yap" : tone switch
        {
            MessageTone.Success => "İşlem tamamlandı",
            MessageTone.Error => "Bir sorun oluştu",
            MessageTone.Warning => "Kontrol et",
            MessageTone.Question => "Onay gerekiyor",
            _ => "Bilgi"
        };

    private static string ToneIconResource(MessageTone tone) => tone switch
    {
        MessageTone.Success => "svgimages/diagramicons/check.svg",
        MessageTone.Error => "fluentimages/xaf/alert_danger.svg",
        MessageTone.Warning => "svgimages/status/warning.svg",
        MessageTone.Question => "fluentimages/xaf/alert_options.svg",
        _ => "fluentimages/xaf/alert_info.svg"
    };

    private static Color ToneColor(MessageTone tone) => tone switch
    {
        MessageTone.Success => Color.FromArgb(64, 190, 154),
        MessageTone.Error => Color.FromArgb(236, 95, 111),
        MessageTone.Warning => Color.FromArgb(235, 177, 86),
        MessageTone.Question => Color.FromArgb(151, 123, 231),
        _ => Color.FromArgb(191, 48, 111)
    };

    private enum MessageTone
    {
        Information,
        Success,
        Warning,
        Error,
        Question
    }

    /// <summary>Photo-free, softly lit surface so modal corners stay clean and consistent.</summary>
    private sealed class UyariZeminiPanel : PanelControl
    {
        public UyariZeminiPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.FromArgb(11, 14, 30);
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var gradient = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(23, 26, 47),
                Color.FromArgb(10, 13, 28),
                LinearGradientMode.ForwardDiagonal);
            e.Graphics.FillRectangle(gradient, ClientRectangle);

            using var accent = new SolidBrush(Color.FromArgb(24, 191, 48, 111));
            e.Graphics.FillEllipse(accent, ClientSize.Width - 250, -150, 340, 290);
        }
    }
}
