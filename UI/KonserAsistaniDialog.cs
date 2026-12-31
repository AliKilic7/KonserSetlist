using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Concert assistant in its own window, so the videos page stays about videos.</summary>
internal sealed class KonserAsistaniDialog : XtraForm
{
    private static readonly string[] HazirSorular =
        ["Bu ay hangi konsere gitmeliyim?", "Duman konserinde hangi şarkılar çalınır?", "maNga'nın en sevilen şarkıları hangileri?"];
    private readonly MemberSession _session;
    private readonly MemoEdit _conversation = new();
    private readonly TextEdit _question = new();
    private readonly SimpleButton _send = new() { Text = "Gönder", Width = 128 };
    private readonly List<SimpleButton> _ready = [];

    public KonserAsistaniDialog(MemberSession session)
    {
        _session = session;
        _conversation.Properties.ReadOnly = true;
        _conversation.TabStop = false;
        _conversation.Text = "Konserler ve şarkılar hakkında soru sorabilirsin.";
        _question.Properties.MaxLength = 800;
        _question.Properties.NullValuePrompt = "Sorunu yaz…";
        _question.Properties.NullValuePromptShowForEmptyValue = true;
        SayfaDuzeni.Birincil(_send);
        _send.Click += async (_, _) => await SorAsync(_question.Text?.Trim() ?? "");
        var close = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Kapat", Width = 112, DialogResult = DialogResult.Cancel });
        var stack = KucukDialog.Kur(this, "Konser asistanı", 640)
            .Ekle(SayfaDuzeni.Baslik("Konser asistanı", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(_conversation, SayfaDuzeni.Bosluk2, 192)
            .Ekle(SayfaDuzeni.AlanEtiketi("Hazır sorular"), SayfaDuzeni.Bosluk2, 20);
        foreach (var text in HazirSorular)
        {
            var button = SayfaDuzeni.Ikincil(new SimpleButton { Text = text });
            button.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            button.Appearance.Options.UseTextOptions = true;
            button.Click += async (_, _) => await SorAsync(text);
            _ready.Add(button);
            stack.Ekle(button, SayfaDuzeni.Bosluk1, SayfaDuzeni.IkincilButonYuksekligi);
        }
        stack.Alan("Kendi sorun", _question)
            .Ekle(KucukDialog.Eylemler(close, _send), SayfaDuzeni.Bosluk2, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        AcceptButton = _send;
        CancelButton = close;
        UiTheme.Apply(this);
        Shown += (_, _) => _question.Focus();
    }

    private async Task SorAsync(string message)
    {
        if (!_send.Enabled) return;
        if (message.Length is < 3 or > 800) { KonserMesajKutusu.Show("Sorunu 3–800 karakter arasında yaz.", "Soru gerekli"); return; }
        try
        {
            Mesgul(true);
            _conversation.Text = $"Soru: {message}\r\n\r\nYanıt hazırlanıyor…";
            var reply = await CommunityApiClient.AiSohbetAsync(_session, message);
            if (IsDisposed) return;
            _conversation.Text = $"Soru: {message}\r\n\r\n{reply}";
            _question.Text = "";
        }
        catch (Exception ex) { if (!IsDisposed) _conversation.Text = $"Soru: {message}\r\n\r\nYanıt alınamadı: {ex.Message}"; }
        finally { if (!IsDisposed) { Mesgul(false); _question.Focus(); } }
    }

    private void Mesgul(bool busy)
    {
        UseWaitCursor = busy;
        _send.Enabled = !busy;
        foreach (var button in _ready) button.Enabled = !busy;
    }
}
