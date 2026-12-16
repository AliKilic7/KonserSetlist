using DevExpress.XtraEditors;
using KonserSetlist.UI;

namespace KonserSetlist.EkranTuru;

/// <summary>Automatic checks run on every captured screen.</summary>
internal static class LayoutAudit
{
    public static IEnumerable<string> Inspect(Form form)
    {
        var visible = Program.Descendants(form).Where(IsReallyVisible).ToList();
        foreach (var control in visible)
        {
            var name = Describe(control);
            if (control is LabelControl label && !string.IsNullOrWhiteSpace(label.Text))
            {
                var font = label.Appearance.Options.UseFont ? label.Appearance.Font : label.Font;
                if (font.SizeInPoints < 8.9f) yield return $"Küçük yazı ({font.SizeInPoints:0.#} pt): {name}";
                var clipped = IsClipped(label, font);
                if (clipped is not null) yield return $"Metin kırpılıyor ({clipped}): {name}";
                var background = EffectiveBackground(label);
                var ratio = Contrast(label.Appearance.ForeColor.A == 0 ? label.ForeColor : label.Appearance.ForeColor, background);
                var large = font.SizeInPoints >= 18 || font.Bold && font.SizeInPoints >= 14;
                if (ratio < (large ? 3.0 : 4.5)) yield return $"Düşük kontrast {ratio:0.0}:1: {name}";
            }
            if (control is SimpleButton button && button.Height < 32 && button.Width > 0)
                yield return $"Küçük buton ({button.Height}px yükseklik): {name}";
            if (control is SimpleButton textButton && !string.IsNullOrWhiteSpace(textButton.Text))
            {
                var font = textButton.Appearance.Font;
                var size = TextRenderer.MeasureText(textButton.Text.Split('\n').MaxBy(line => line.Length) ?? "", font);
                var iconWidth = textButton.ImageOptions.SvgImage is null ? 0 : textButton.ImageOptions.SvgImageSize.Width + 8;
                if (size.Width + iconWidth + 16 > textButton.Width) yield return $"Buton metni sığmıyor: {name}";
                var ratio = Contrast(textButton.Appearance.ForeColor, textButton.Appearance.BackColor);
                if (textButton.Enabled && ratio < 4.5) yield return $"Buton kontrastı {ratio:0.0}:1: {name}";
            }

            if (control.Parent is { } parent && parent is not XtraForm && parent.Name != "homeLayout" && control.Name != "homeLayout" && !IsScrollable(parent))
            {
                var bounds = control.Bounds;
                var client = parent.ClientRectangle;
                if (bounds.Right > client.Right + 1 || bounds.Bottom > client.Bottom + 1 || bounds.Left < -1 || bounds.Top < -1)
                    yield return $"Kapsayıcıdan taşıyor ({bounds} / {client.Size}): {name}";
            }
        }

        foreach (var group in visible.Where(control => control.Dock == DockStyle.None).GroupBy(control => control.Parent))
        {
            var siblings = group.ToList();
            for (var i = 0; i < siblings.Count; i++)
                for (var j = i + 1; j < siblings.Count; j++)
                {
                    var overlap = Rectangle.Intersect(siblings[i].Bounds, siblings[j].Bounds);
                    if (overlap.Width > 2 && overlap.Height > 2)
                        yield return $"Üst üste biniyor: {Describe(siblings[i])} ↔ {Describe(siblings[j])}";
                }
        }
    }

    private static bool IsReallyVisible(Control control)
    {
        for (var current = control; current is not null; current = current.Parent)
            if (!current.Visible) return false;
        return control.Width > 0 && control.Height > 0;
    }

    private static bool IsScrollable(Control control) =>
        control is ScrollableControl { AutoScroll: true } || control is XtraScrollableControl;

    private static string? IsClipped(LabelControl label, Font font)
    {
        var flags = TextFormatFlags.NoPadding;
        var wraps = label.AutoSizeMode == LabelAutoSizeMode.None &&
                    (label.Appearance.TextOptions.WordWrap == DevExpress.Utils.WordWrap.Wrap || label.Text.Contains('\n'));
        if (wraps) flags |= TextFormatFlags.WordBreak;
        var proposed = new Size(wraps ? Math.Max(1, label.Width) : int.MaxValue, int.MaxValue);
        var needed = TextRenderer.MeasureText(label.Text, font, proposed, flags);
        if (!wraps && label.AutoSizeMode == LabelAutoSizeMode.None && needed.Width > label.Width + 2) return "genişlik";
        if (needed.Height > label.Height + 3 && label.AutoSizeMode != LabelAutoSizeMode.Default) return "yükseklik";
        return null;
    }

    private static Color EffectiveBackground(Control control)
    {
        for (var current = control.Parent; current is not null; current = current.Parent)
        {
            if (current is GlassCardPanel) return UiTheme.Surface;
            if (current is PanelControl panel && panel.Appearance.Options.UseBackColor && panel.Appearance.BackColor.A == 255) return panel.Appearance.BackColor;
            if (current.BackColor.A == 255) return current.BackColor;
        }
        return UiTheme.Background;
    }

    private static double Contrast(Color first, Color second)
    {
        static double Channel(int value)
        {
            var c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color color) => 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static string Describe(Control control)
    {
        var text = control switch
        {
            LabelControl or SimpleButton => control.Text.Replace('\n', ' '),
            _ => control.Name,
        };
        if (text.Length > 48) text = text[..48] + "…";
        return $"{control.GetType().Name} \"{text}\"";
    }
}
