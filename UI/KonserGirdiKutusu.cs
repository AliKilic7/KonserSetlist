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
        input.Text = defaultValue;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var ok = SayfaDuzeni.Birincil(new SimpleButton { Text = "Kaydet", Width = 128, DialogResult = DialogResult.OK });
        // Shared small-dialog layout: title, wrapped prompt, the field, then the
        // action row 24px below it (the buttons used to touch the text box).
        KucukDialog.Kur(this, caption, 520)
            .Ekle(SayfaDuzeni.Baslik(caption, SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama(prompt ?? string.Empty), SayfaDuzeni.Bosluk1)
            .Ekle(input, SayfaDuzeni.Bosluk2, SayfaDuzeni.AlanYuksekligi)
            .Ekle(KucukDialog.Eylemler(cancel, ok), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        ShowInTaskbar = false;
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };
        UiTheme.Apply(this);
    }
}
