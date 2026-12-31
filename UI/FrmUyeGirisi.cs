using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmUyeGirisi : XtraForm
{
    private readonly TextEdit _email = new();
    private readonly TextEdit _password = new SifreAlani();
    private readonly TextEdit _confirm = new SifreAlani();
    private readonly LabelControl _title = new();
    private readonly LabelControl _description = new();
    private readonly LabelControl _notice = new();
    private readonly SimpleButton _submit = new();
    private readonly SimpleButton _toggle = new();
    private LabelControl _confirmLabel = null!;
    private DikeyYigin _stack = null!;
    private bool _registerMode;
    private bool _busy;
    private readonly bool _asistanIcin;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<AdminOturumu>? AdminAuthenticated { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<MemberSession, bool>? MemberAuthenticated { get; set; }

    /// <param name="asistanIcin">Konser asistanı için açıldıysa girişten sonra asistan penceresi açılır.</param>
    public FrmUyeGirisi(bool asistanIcin = false)
    {
        _asistanIcin = asistanIcin;
        Text = "Çal Bakalım · Giriş";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(720, 560);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        KeyPreview = true;

        // Same sign-in composition as the audience and artist screens.
        var eyebrow = SayfaDuzeni.UstEtiket(_asistanIcin ? "Konser asistanı" : "Üye hesabı");
        var heroTitle = SayfaDuzeni.Baslik(_asistanIcin ? "Asistana sormak için giriş yap" : "Hesabınla devam et", SayfaDuzeni.GorunumYazisi);
        var heroInfo = SayfaDuzeni.Aciklama(_asistanIcin
            ? "Giriş yapınca konser asistanı kendiliğinden açılır. Konserler ve şarkılar hakkında soru sorabilirsin."
            : "Konser asistanına soru sor, sanatçı veya grup hesabı için başvur. Yönetici hesapları da buradan giriş yapar.", SayfaDuzeni.GirisYazisi);
        var card = new GlassCardPanel { UseAccentFrame = true, Size = new Size(SayfaDuzeni.KimlikKartGenisligi, 480) };

        _title.Appearance.Font = SayfaDuzeni.KartBasligiYazisi;
        _title.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        _title.Appearance.Options.UseFont = true;
        _title.Appearance.Options.UseForeColor = true;
        _title.AutoSizeMode = LabelAutoSizeMode.None;
        foreach (var text in new[] { _description, _notice })
        {
            text.AutoSizeMode = LabelAutoSizeMode.None;
            text.Appearance.Font = text == _notice ? SayfaDuzeni.NotYazisi : SayfaDuzeni.GovdeYazisi;
            text.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
            text.Appearance.Options.UseFont = true;
            text.Appearance.Options.UseForeColor = true;
            text.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            text.Appearance.Options.UseTextOptions = true;
        }

        _email.Properties.MaxLength = 254;
        _email.Properties.NullValuePrompt = "ornek@eposta.com";
        _email.Properties.NullValuePromptShowForEmptyValue = true;
        _password.Properties.MaxLength = 128;
        _confirm.Properties.MaxLength = 128;
        _confirmLabel = SayfaDuzeni.AlanEtiketi("Parolayı tekrar yaz");

        SayfaDuzeni.Birincil(_submit);
        SayfaDuzeni.Ikincil(_toggle);

        _stack = new DikeyYigin(card)
            .Ekle(_title)
            .Ekle(_description, SayfaDuzeni.Bosluk1)
            .Alan("E-posta", _email)
            .Alan("Parola", _password)
            .Ekle(_confirmLabel, SayfaDuzeni.Bosluk2, 20)
            .Ekle(_confirm, SayfaDuzeni.Bosluk1, SayfaDuzeni.AlanYuksekligi)
            .Ekle(_notice, SayfaDuzeni.Bosluk2)
            .Ekle(_submit, SayfaDuzeni.Bosluk3, SayfaDuzeni.BirincilButonYuksekligi)
            .Ekle(_toggle, SayfaDuzeni.Bosluk1, SayfaDuzeni.IkincilButonYuksekligi);

        var canvas = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        var host = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        canvas.Controls.Add(host);
        Controls.Add(canvas);
        SetMode(false);
        SayfaDuzeni.KimlikDuzeni(host, eyebrow, heroTitle, heroInfo, card);

        _toggle.Click += (_, _) => SetMode(!_registerMode);
        _submit.Click += async (_, _) => await SubmitAsync();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape) return;
            e.Handled = true;
            BackRequested?.Invoke();
        };
        AcceptButton = _submit;
        UiTheme.Apply(this);
    }

    private void SetMode(bool register)
    {
        _registerMode = register;
        _title.Text = register ? "Hesap oluştur" : "Giriş yap";
        _description.Text = register
            ? "Konser asistanını kullanmak ve grup başvurusu yapmak için e-posta adresinle bir hesap oluştur."
            : "Üye veya yönetici hesabınla giriş yap.";
        _submit.Text = register ? "Üye ol" : "Giriş yap";
        _toggle.Text = register ? "Zaten hesabın var mı? Giriş yap" : "Hesabın yok mu? Üye ol";
        _notice.Text = register
            ? "Parolan en az 12 karakter olmalı. E-posta gönderimi kurulu değilse hesap açılışında parola belirleyip giriş yapabilirsin."
            : "E-posta ile giriş yap. Parolanı kimseyle paylaşma.";
        _stack.Goster(_confirmLabel, register);
        _stack.Goster(_confirm, register);
        AcceptButton = _submit;
    }

    private async Task SubmitAsync()
    {
        if (_busy) return;
        var email = _email.Text?.Trim() ?? "";
        var password = _password.Text ?? "";
        if (email.Length is < 5 or > 254 || !System.Net.Mail.MailAddress.TryCreate(email, out var address) || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            KonserMesajKutusu.Show("Geçerli bir e-posta adresi yaz.", "E-posta gerekli");
            _email.Focus();
            return;
        }
        if (_registerMode && password.Length < 12)
        {
            KonserMesajKutusu.Show("Hesap parolası en az 12 karakter olmalı.", "Parola kısa");
            _password.Focus();
            return;
        }
        if (password.Length is < 1 or > 128)
        {
            KonserMesajKutusu.Show("Parola 1–128 karakter arasında olmalı.", "Parola gerekli");
            _password.Focus();
            return;
        }
        if (_registerMode && !string.Equals(_confirm.Text, password, StringComparison.Ordinal))
        {
            KonserMesajKutusu.Show("Parola ve tekrarı aynı değil.", "Parola eşleşmedi");
            _confirm.Focus();
            return;
        }

        try
        {
            _busy = true;
            _submit.Enabled = _toggle.Enabled = false;
            UseWaitCursor = true;
            if (!_registerMode)
            {
                try
                {
                    var adminSession = await BackendApiClient.YoneticiGirisiAsync(email, password);
                    _password.Text = _confirm.Text = "";
                    AdminAuthenticated?.Invoke(adminSession);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    // Admin olmayan hesaplar normal üye girişiyle devam eder.
                }
            }
            var session = _registerMode
                ? await CommunityApiClient.RegisterAsync(email, password)
                : await CommunityApiClient.LoginAsync(email, password);
            // Geri tuşuyla dönülünce parola ekranda kalmasın.
            _password.Text = _confirm.Text = "";
            MemberAuthenticated?.Invoke(session, _asistanIcin);
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, _registerMode ? "Hesap oluşturulamadı" : "Giriş yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _busy = false;
            // Girişten sonra ana sayfaya dönülürken bu sayfa kapanmış olur.
            if (!IsDisposed)
            {
                UseWaitCursor = false;
                _submit.Enabled = _toggle.Enabled = true;
            }
        }
    }
}
