using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace KonserSetlist.UI;

/// <summary>
/// Şifre yazılan alan. DevExpress <see cref="ButtonEdit"/> sınıfından türer; sağdaki göz butonu
/// yazılan şifreyi gösterir veya gizler. Alan boşalınca şifre yeniden gizlenir.
/// </summary>
internal sealed class SifreAlani : ButtonEdit
{
    private const string GosterIkonu = "svgimages/xaf/state_itemvisibility_show.svg";
    private const string GizleIkonu = "svgimages/xaf/state_itemvisibility_hide.svg";
    private readonly EditorButton _goz = new(ButtonPredefines.Glyph);

    public SifreAlani()
    {
        Properties.Buttons.Clear();
        Properties.Buttons.Add(_goz);
        _goz.ImageOptions.SvgImageSize = new Size(16, 16);
        _goz.ImageOptions.SvgImageColorizationMode = SvgImageColorizationMode.CommonPalette;
        Gizle();
        ButtonClick += (_, _) => GorunurlukAyarla(Properties.UseSystemPasswordChar);
        TextChanged += (_, _) =>
        {
            if (string.IsNullOrEmpty(Text)) Gizle();
        };
    }

    private void Gizle() => GorunurlukAyarla(false);

    private void GorunurlukAyarla(bool goster)
    {
        Properties.UseSystemPasswordChar = !goster;
        _goz.ImageOptions.SvgImage = UiTheme.GetSvgImage(goster ? GizleIkonu : GosterIkonu);
        _goz.ToolTip = goster ? "Şifreyi gizle" : "Şifreyi göster";
    }
}
