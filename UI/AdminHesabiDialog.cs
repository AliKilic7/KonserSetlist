using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class AdminHesabiDialog : XtraForm
{
    private readonly TextEdit _email = new();
    private readonly TextEdit _password = new();
    private readonly TextEdit _confirmation = new();
    public string Eposta => _email.Text.Trim();
    public string Sifre => _password.Text;

    public AdminHesabiDialog()
    {
        _email.Properties.NullValuePrompt = "ornek@alanadi.com";
        _email.Properties.NullValuePromptShowForEmptyValue = true;
        _password.Properties.UseSystemPasswordChar = true;
        _confirmation.Properties.UseSystemPasswordChar = true;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var save = SayfaDuzeni.Birincil(new SimpleButton { Text = "Admini ekle", Width = 144 });
        KucukDialog.Kur(this, "Admin hesabı ekle", 520)
            .Ekle(SayfaDuzeni.Baslik("Yeni admin hesabı", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Yeni admin kendi e-posta adresi ve parolasıyla giriş yapar."), SayfaDuzeni.Bosluk1)
            .Alan("E-posta adresi", _email)
            .Alan("Parola · en az 12 karakter", _password)
            .Alan("Parolayı tekrar yaz", _confirmation)
            .Ekle(KucukDialog.Eylemler(cancel, save), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        ShowInTaskbar = false;
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Eposta))
            {
                KonserMesajKutusu.Show("E-posta adresi gerekli.", "Admin hesabı eksik");
                _email.Focus();
                return;
            }
            if (_password.Text.Length < 12)
            {
                KonserMesajKutusu.Show("Admin parolası en az 12 karakter olmalı.", "Parola çok kısa");
                _password.Focus();
                return;
            }
            if (!string.Equals(_password.Text, _confirmation.Text, StringComparison.Ordinal))
            {
                KonserMesajKutusu.Show("Yazdığınız parolalar aynı değil.", "Parola eşleşmedi");
                _confirmation.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        CancelButton = cancel;
        AcceptButton = save;
        UiTheme.Apply(this);
    }

    private static LabelControl MakeLabel(string text, Point location, Size size, float fontSize, FontStyle style, Color color)
    {
        var label = new LabelControl
        {
            Text = text,
            Location = location,
            Size = size,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", fontSize, style), ForeColor = color }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }
}
