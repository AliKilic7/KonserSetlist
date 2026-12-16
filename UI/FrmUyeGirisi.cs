using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmUyeGirisi : XtraForm
{
    private readonly TextEdit _email = new();
    private readonly TextEdit _password = new();
    private readonly TextEdit _confirm = new();
    private readonly LabelControl _title = new();
    private readonly LabelControl _description = new();
    private readonly LabelControl _notice = new();
    private readonly SimpleButton _submit = new();
    private readonly SimpleButton _toggle = new();
    private readonly PanelControl _confirmRow = new();
    private bool _registerMode;
    private bool _busy;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<AdminOturumu>? AdminAuthenticated { get; set; }

    public FrmUyeGirisi()
    {
        Text = "Çal Bakalım · Giriş";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 640);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.White;

        var header = new PanelControl { Dock = DockStyle.Top, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.White } };
        header.Appearance.Options.UseBackColor = true;
        var back = new SimpleButton { Text = "Geri", Location = new Point(24, 12), Size = new Size(72, 40) };
        UiTheme.SetSvgIcon(back, "svgimages/arrows/prev.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var brand = new LabelControl { Text = "ÇAL BAKALIM", Location = new Point(120, 20), Size = new Size(220, 24), AutoSizeMode = LabelAutoSizeMode.None };
        brand.Appearance.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        brand.Appearance.ForeColor = Color.FromArgb(215, 38, 30);
        brand.Appearance.Options.UseFont = true;
        brand.Appearance.Options.UseForeColor = true;
        back.Click += (_, _) => BackRequested?.Invoke();
        header.Controls.AddRange([back, brand]);

        var card = new GlassCardPanel { UseAccentFrame = true, Size = new Size(504, 560), Anchor = AnchorStyles.None };
        _title.Text = "Üye girişi";
        _title.Appearance.Font = new Font("Segoe UI", 26, FontStyle.Bold);
        _title.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        _title.Appearance.Options.UseFont = true;
        _title.Appearance.Options.UseForeColor = true;
        _title.Location = new Point(32, 32);
        _title.Size = new Size(440, 48);
        _title.AutoSizeMode = LabelAutoSizeMode.None;

        _description.Text = "Konser videolarını paylaşmak, beğenmek ve yorumlamak için hesabına giriş yap.";
        _description.Location = new Point(32, 88);
        _description.Size = new Size(432, 48);
        _description.AutoSizeMode = LabelAutoSizeMode.None;
        _description.Appearance.Font = new Font("Segoe UI", 10);
        _description.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        _description.Appearance.Options.UseFont = true;
        _description.Appearance.Options.UseForeColor = true;
        _description.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _description.Appearance.Options.UseTextOptions = true;

        var emailLabel = Label("E-posta", 32, 152, 420, 24);
        _email.Location = new Point(32, 180);
        _email.Size = new Size(440, 42);
        _email.Properties.MaxLength = 254;
        _email.Properties.NullValuePrompt = "ornek@eposta.com";
        _email.Properties.NullValuePromptShowForEmptyValue = true;

        var passwordLabel = Label("Parola", 32, 240, 420, 24);
        _password.Location = new Point(32, 268);
        _password.Size = new Size(440, 42);
        _password.Properties.UseSystemPasswordChar = true;
        _password.Properties.MaxLength = 128;

        _confirmRow.Location = new Point(32, 328);
        _confirmRow.Size = new Size(440, 72);
        _confirmRow.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _confirmRow.Appearance.BackColor = Color.Transparent;
        _confirmRow.Appearance.Options.UseBackColor = true;
        _confirmRow.Controls.Add(Label("Parolayı tekrar yaz", 0, 0, 420, 24));
        _confirm.Location = new Point(0, 28);
        _confirm.Size = new Size(440, 42);
        _confirm.Properties.UseSystemPasswordChar = true;
        _confirm.Properties.MaxLength = 128;
        _confirmRow.Controls.Add(_confirm);

        _notice.Location = new Point(32, 340);
        _notice.Size = new Size(440, 46);
        _notice.AutoSizeMode = LabelAutoSizeMode.None;
        _notice.Appearance.Font = new Font("Segoe UI", 9);
        _notice.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        _notice.Appearance.Options.UseFont = true;
        _notice.Appearance.Options.UseForeColor = true;
        _notice.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _notice.Appearance.Options.UseTextOptions = true;

        _submit.Text = "Giriş yap";
        _submit.Location = new Point(32, 408);
        _submit.Size = new Size(440, 48);
        _submit.Appearance.BackColor = Color.FromArgb(215, 38, 30);
        _submit.Appearance.ForeColor = Color.White;
        _submit.Appearance.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _submit.Appearance.Options.UseBackColor = true;
        _submit.Appearance.Options.UseForeColor = true;
        _submit.Appearance.Options.UseFont = true;

        _toggle.Text = "Hesabın yok mu? Üye ol";
        _toggle.Location = new Point(32, 460);
        _toggle.Size = new Size(440, 28);
        _toggle.Appearance.BackColor = Color.Transparent;
        _toggle.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        _toggle.Appearance.Options.UseBackColor = true;
        _toggle.Appearance.Options.UseForeColor = true;

        card.Controls.AddRange([_title, _description, emailLabel, _email, passwordLabel, _password, _confirmRow, _notice, _submit, _toggle]);
        var canvas = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.White } };
        canvas.Appearance.Options.UseBackColor = true;
        canvas.Controls.Add(card);
        void CenterCard()
        {
            card.Location = new Point(Math.Max(24, (canvas.ClientSize.Width - card.Width) / 2), Math.Max(24, (canvas.ClientSize.Height - card.Height) / 2));
        }
        canvas.Resize += (_, _) => CenterCard();
        Controls.Add(canvas);
        Controls.Add(header);
        CenterCard();

        _toggle.Click += (_, _) => SetMode(!_registerMode);
        _submit.Click += async (_, _) => await SubmitAsync();
        AcceptButton = _submit;
        SetMode(false);
        UiTheme.Apply(this);
    }

    private static LabelControl Label(string text, int x, int y, int width, int height)
    {
        var label = new LabelControl { Text = text, Location = new Point(x, y), Size = new Size(width, height), AutoSizeMode = LabelAutoSizeMode.None };
        label.Appearance.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        label.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }

    private void SetMode(bool register)
    {
        _registerMode = register;
        _confirmRow.Visible = register;
        _notice.Location = new Point(32, register ? 404 : 340);
        _submit.Location = new Point(32, register ? 456 : 408);
        _toggle.Location = new Point(32, register ? 512 : 460);
        _title.Text = register ? "Hesap oluştur" : "Giriş";
        _description.Text = register
            ? "Video paylaşmak ve topluluğa katılmak için e-posta adresinle bir hesap oluştur."
            : "Üye veya yönetici hesabınla giriş yap.";
        _submit.Text = register ? "Üye ol" : "Giriş yap";
        _toggle.Text = register ? "Zaten hesabın var mı? Giriş yap" : "Hesabın yok mu? Üye ol";
        _notice.Text = register
            ? "Parolan en az 12 karakter olmalı. E-posta gönderimi kurulu değilse hesap açılışında parola belirleyip giriş yapabilirsin."
            : "E-posta ile giriş yap. Parolanı kimseyle paylaşma.";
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
            NavigateToPage?.Invoke(new FrmTopluluk(session));
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, _registerMode ? "Hesap oluşturulamadı" : "Giriş yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _busy = false;
            UseWaitCursor = false;
            if (!IsDisposed) _submit.Enabled = _toggle.Enabled = true;
        }
    }
}
