using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Application form that turns a member account into an artist / band account after admin approval.</summary>
internal sealed class GrupBasvuruDialog : XtraForm
{
    private readonly TextEdit _name = new();
    private readonly TextEdit _genre = new();
    private readonly MemoEdit _message = new();
    public string GroupName => _name.Text?.Trim() ?? "";
    public string Genre => _genre.Text?.Trim() ?? "";
    public string Message => _message.Text?.Trim() ?? "";

    public GrupBasvuruDialog()
    {
        _name.Properties.MaxLength = 120;
        _genre.Properties.NullValuePrompt = "Rock, Pop…";
        _genre.Properties.NullValuePromptShowForEmptyValue = true;
        _genre.Properties.MaxLength = 80;
        _message.Properties.NullValuePrompt = "Grubunu tanıt, sosyal medya hesaplarını ekle…";
        _message.Properties.NullValuePromptShowForEmptyValue = true;
        _message.Properties.MaxLength = 1000;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var send = SayfaDuzeni.Birincil(new SimpleButton { Text = "Başvuruyu gönder", Width = 184, DialogResult = DialogResult.OK });
        KucukDialog.Kur(this, "Sanatçı / grup başvurusu", 600)
            .Ekle(SayfaDuzeni.Baslik("Sanatçı / grup başvurusu", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Sanatçı veya grubunu eklemek için başvur. Onaylanınca bu e-posta hesabı sanatçı paneline bağlanır; şarkılarını, konserlerini ve bilet işlemlerini yönetebilirsin."), SayfaDuzeni.Bosluk1)
            .Alan("Sanatçı veya grup adı", _name)
            .Alan("Tür", _genre)
            .Alan("Yöneticiye not · en az 10 karakter", _message, editorHeight: 128)
            .Ekle(KucukDialog.Eylemler(cancel, send), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        AcceptButton = send;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK && (GroupName.Length < 2 || Message.Length < 10))
        {
            // Pencere açık kalır; yazılanlar kaybolmaz ve eksik alan söylenir.
            e.Cancel = true;
            DialogResult = DialogResult.None;
            var adEksik = GroupName.Length < 2;
            KonserMesajKutusu.Show(adEksik
                ? "Sanatçı veya grup adı en az 2 karakter olmalı."
                : "Yöneticiye not en az 10 karakter olmalı.", "Başvuru eksik");
            if (adEksik) _name.Focus(); else _message.Focus();
        }
        base.OnFormClosing(e);
    }
}
