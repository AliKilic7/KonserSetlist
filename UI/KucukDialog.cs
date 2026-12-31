using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Shared shell for the small dialogs: one card, stacked fields, actions bottom-right.</summary>
internal static class KucukDialog
{
    public static DikeyYigin Kur(XtraForm form, string caption, int width)
    {
        form.Text = caption;
        form.StartPosition = FormStartPosition.CenterParent;
        form.AutoScaleMode = AutoScaleMode.Font;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        var card = new GlassCardPanel { Location = new Point(SayfaDuzeni.Bosluk2, SayfaDuzeni.Bosluk2), Size = new Size(width - 2 * SayfaDuzeni.Bosluk2, 200) };
        form.Controls.Add(card);
        card.SizeChanged += (_, _) => form.ClientSize = new Size(card.Right + SayfaDuzeni.Olcekle(form, SayfaDuzeni.Bosluk2), card.Bottom + SayfaDuzeni.Olcekle(form, SayfaDuzeni.Bosluk2));
        return new DikeyYigin(card, SayfaDuzeni.Bosluk3);
    }

    /// <summary>Right-aligned action row: secondary first, primary last (rightmost).</summary>
    public static PanelControl Eylemler(params SimpleButton[] buttons) => SayfaDuzeni.AracCubugu([], buttons, bottomGap: 0);
}
