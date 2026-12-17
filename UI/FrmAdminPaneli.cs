using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using KonserSetlist.DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public sealed class FrmAdminPaneli : XtraForm
{
    private readonly AdminOturumu _session;
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly TemaGridKaydirma _gridScroll;
    private readonly MemoEdit _aiOutput;
    private readonly SimpleButton _addGroup;
    private readonly SimpleButton _refresh;
    private readonly SimpleButton _ai;
    private readonly SimpleButton _backup;
    private readonly SimpleButton _accounts;
    private readonly SimpleButton _review;
    private readonly SimpleButton _logout;
    private readonly MemoEdit _chatHistory = new();
    private readonly TextEdit _chatInput = new();
    private readonly SimpleButton _chatSend = new();
    private bool _chatRunning;
    private bool _aiRunning;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }

    internal FrmAdminPaneli(AdminOturumu session, DbContextOptions<KonserDbContext> options)
    {
        _session = session;
        _options = options;
        Text = "Çal Bakalım · Admin paneli";
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(960, 640);
        BackColor = Color.FromArgb(9, 12, 27);
        Font = new Font("Segoe UI", 10F);

        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 104,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(16, 18, 37) }
        };
        header.Appearance.Options.UseBackColor = true;
        var title = new LabelControl
        {
            Text = "Admin merkezi",
            Location = new Point(24, 16),
            Size = new Size(480, 38),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        var subtitle = new LabelControl
        {
            Text = "Grup hesapları ve konser hareketleri",
            Location = new Point(24, 58),
            Size = new Size(264, 24),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(184, 190, 211) }
        };
        subtitle.Appearance.Options.UseFont = true;
        subtitle.Appearance.Options.UseForeColor = true;
        _addGroup = CreateButton("Grup hesabı oluştur", 8, 184, "svgimages/actions/add.svg", Color.FromArgb(191, 48, 111));
        _refresh = CreateButton("Verileri yenile", 200, 152, "svgimages/actions/refresh.svg", Color.FromArgb(73, 59, 128));
        _ai = CreateButton("AI yönetici asistanı", 360, 184, "svgimages/miscellaneous/smarttag.svg", Color.FromArgb(73, 59, 128));
        _backup = new SimpleButton
        {
            Text = "Şifreli yedek",
            Size = new Size(152, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.FromArgb(42, 38, 64), ForeColor = Color.White }
        };
        _backup.Appearance.Options.UseFont = true;
        _backup.Appearance.Options.UseBackColor = true;
        _backup.Appearance.Options.UseForeColor = true;
        _accounts = CreateButton("Hesaplar ve başvurular", 704, 184, "svgimages/actions/add.svg", Color.FromArgb(42, 38, 64));
        _logout = CreateButton("Çıkış", 552, 88, "svgimages/outlook%20inspired/close.svg", Color.FromArgb(42, 38, 64));
        _addGroup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _ai.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _backup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _accounts.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _logout.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        void PositionButtons()
        {
            var compact = header.ClientSize.Width < 1500;
            var top = compact ? 72 : 32;
            var headerHeight = compact ? 128 : 104;
            if (header.Height != headerHeight) header.Height = headerHeight;
            title.Location = new Point(24, compact ? 8 : 16);
            subtitle.Location = new Point(24, compact ? 48 : 58);
            _logout.Location = new Point(header.ClientSize.Width - _logout.Width - 24, top);
            _accounts.Location = new Point(_logout.Left - _accounts.Width - 8, top);
            _backup.Location = new Point(_accounts.Left - _backup.Width - 8, top);
            _ai.Location = new Point(_backup.Left - _ai.Width - 8, top);
            _refresh.Location = new Point(_ai.Left - _refresh.Width - 8, top);
            _addGroup.Location = new Point(_refresh.Left - _addGroup.Width - 8, top);
        }
        header.Controls.AddRange([title, subtitle, _addGroup, _refresh, _ai, _backup, _accounts, _logout]);
        header.Resize += (_, _) => PositionButtons();
        PositionButtons();

        var body = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        var reviewBar = new PanelControl { Dock = DockStyle.Top, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _review = CreateButton("AI ve video inceleme", 236, 184, "svgimages/miscellaneous/smarttag.svg", Color.FromArgb(42, 38, 64));
        _review.Location = new Point(8, 4);
        _review.Click += (_, _) => NavigateToPage?.Invoke(new FrmAdminAiInceleme(_session));
        reviewBar.Controls.Add(_review);
        var assistant = new PanelControl { Dock = DockStyle.Bottom, Height = 320, Padding = new Padding(16), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple };
        var assistantTitle = new LabelControl { Text = "AI Yardımcı", Location = new Point(16, 8), Size = new Size(320, 28), Appearance = { Font = new Font("Segoe UI", 16F, FontStyle.Bold) } };
        var assistantHint = new LabelControl { Text = "Setlist önerisi, şarkı sırası ve içerik kontrolü için sor.", Location = new Point(16, 40), Size = new Size(720, 24) };
        var quickPrompts = new[]
        {
            "Duman konseri için 12 şarkılık setlist öner", "Oylamaya göre bis şarkısı öner",
            "maNga Zorlu PSM için konser açıklaması yaz", "Riskli veya inceleme bekleyen videoları listele"
        };
        for (var i = 0; i < quickPrompts.Length; i++)
        {
            var prompt = quickPrompts[i];
            var button = new SimpleButton { Text = prompt, Location = new Point(16 + (i % 2) * 460, 72 + (i / 2) * 40), Size = new Size(448, 36) };
            button.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            button.Appearance.Options.UseTextOptions = true;
            button.Click += async (_, _) => await AdminSohbetGonderAsync(prompt);
            assistant.Controls.Add(button);
        }
        _chatHistory.Location = new Point(16, 160);
        _chatHistory.Size = new Size(920, 88);
        _chatHistory.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _chatHistory.Properties.ReadOnly = true;
        _chatHistory.Text = "AI önerileri danışma niteliğindedir. Moderasyon kararını admin verir.";
        _chatInput.Location = new Point(16, 256);
        _chatInput.Size = new Size(760, 40);
        _chatInput.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _chatInput.Properties.NullValuePrompt = "Sorunu yaz…";
        _chatInput.Properties.MaxLength = 1000;
        _chatSend.Text = "Gönder";
        _chatSend.Location = new Point(784, 256);
        _chatSend.Size = new Size(120, 40);
        _chatSend.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        _chatSend.Click += async (_, _) => await AdminSohbetGonderAsync();
        assistant.Controls.AddRange([assistantTitle, assistantHint, _chatHistory, _chatInput, _chatSend]);
        _grid = new GridControl { Dock = DockStyle.Fill };
        _view = new GridView(_grid)
        {
            OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False, EnableAppearanceOddRow = true },
            OptionsBehavior = { Editable = false, ReadOnly = true },
            RowHeight = 38
        };
        _grid.MainView = _view;
        _grid.ViewCollection.Add(_view);
        _view.Appearance.Row.BackColor = Color.FromArgb(23, 25, 48);
        _view.Appearance.Row.ForeColor = Color.White;
        _view.Appearance.OddRow.BackColor = Color.FromArgb(29, 31, 56);
        _view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _view.Appearance.HeaderPanel.ForeColor = Color.White;
        _view.Appearance.HeaderPanel.BackColor = Color.FromArgb(73, 59, 128);
        _view.Appearance.HeaderPanel.Options.UseFont = true;
        _view.Appearance.HeaderPanel.Options.UseForeColor = true;
        _view.Appearance.HeaderPanel.Options.UseBackColor = true;

        _aiOutput = new MemoEdit
        {
            Dock = DockStyle.Bottom,
            Height = 176,
            Visible = false,
            Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple }
        };
        body.Controls.Add(_grid);
        body.Controls.Add(_aiOutput);
        body.Controls.Add(assistant);
        body.Controls.Add(reviewBar);
        _gridScroll = new TemaGridKaydirma(body, _grid, _view);
        Controls.Add(body);
        Controls.Add(header);
        FormClosed += (_, _) => _gridScroll.Dispose();
        UiTheme.Apply(this);

        _addGroup.Click += async (_, _) => await CreateGroupAsync();
        _refresh.Click += async (_, _) => await RefreshDataAsync();
        _ai.Click += async (_, _) => await AskAiAsync();
        _backup.Click += async (_, _) => await VeritabaniYedeginiDisariAktarAsync();
        _accounts.Click += (_, _) => NavigateToPage?.Invoke(new FrmAdminHesapYonetimi(_session));
        _logout.Click += async (_, _) => await LogoutAsync();
        Load += async (_, _) => await RefreshDataAsync();
    }

    private static SimpleButton CreateButton(string text, int x, int width, string svg, Color color)
    {
        var button = new SimpleButton
        {
            Text = text,
            Location = new Point(x, 28),
            Size = new Size(width, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = color, ForeColor = Color.White }
        };
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        UiTheme.SetSvgIcon(button, svg, new Size(18, 18), ImageLocation.MiddleLeft);
        button.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
        return button;
    }

    private async Task RefreshDataAsync()
    {
        try
        {
            OturumuDogrula();
            _grid.DataSource = await BackendApiClient.GruplariGetirAsync(_session);
            _view.BestFitColumns();
            if (_view.Columns[nameof(GrupOzetSatiri.Id)] is { } idColumn) idColumn.Visible = false;
            if (_view.Columns[nameof(GrupOzetSatiri.Eposta)] is { } emailColumn) emailColumn.Visible = false;
            SetColumnCaption(nameof(GrupOzetSatiri.Ad), "Sanatçı / grup");
            SetColumnCaption(nameof(GrupOzetSatiri.Tur), "Tür");
            SetColumnCaption(nameof(GrupOzetSatiri.KonserSayisi), "Konser sayısı");
            SetColumnCaption(nameof(GrupOzetSatiri.SarkiSayisi), "Şarkı sayısı");
            SetColumnCaption(nameof(GrupOzetSatiri.BiletSayisi), "Bilet sayısı");
            SetColumnCaption(nameof(GrupOzetSatiri.OySayisi), "Oy sayısı");
            _view.BestFitColumns();
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Yönetim verileri yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SetColumnCaption(string fieldName, string caption)
    {
        if (_view.Columns[fieldName] is { } column) column.Caption = caption;
    }

    private async Task CreateGroupAsync()
    {
        try
        {
            OturumuDogrula();
            var name = KonserGirdiKutusu.Show("Yeni grubun adını yazın.", "Grup hesabı oluştur", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            var genre = KonserGirdiKutusu.Show("Grubun müzik türünü yazın.", "Müzik türü", "Alternatif Rock");
            var email = KonserGirdiKutusu.Show("İlk giriş davetinin gönderileceği grup e-posta adresini yazın.", "Grup e-posta adresi", "");
            if (string.IsNullOrWhiteSpace(email)) return;
            var normalizedName = name.Trim();
            var group = await BackendApiClient.GrupOlusturAsync(
                _session,
                normalizedName,
                string.IsNullOrWhiteSpace(genre) ? "Belirtilmedi" : genre.Trim(),
                email.Trim());
            await RefreshDataAsync();
            var deliveryMessage = group.InvitationEmailSent
                ? $"Davet e-postası {group.Email} adresine gönderildi. İlk girişte geçici parolayı yenilemeleri gerekir."
                : $"E-posta gönderimi yapılandırılmamış veya başarısız oldu. Tek seferlik geçici parolayı gruba güvenli kanaldan iletin; ilk girişte değiştirmeleri gerekir.\n\nGeçici parola: {group.TemporaryPassword}";
            KonserMesajKutusu.Show($"Grup hesabı oluşturuldu.\n\n{deliveryMessage}", "Hesap hazır");
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Grup hesabı oluşturulamadı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task AskAiAsync()
    {
        if (_aiRunning) return;
        try
        {
            OturumuDogrula();
            _aiRunning = true;
            _ai.Enabled = false;
            _aiOutput.Text = await BackendApiClient.YoneticiOzetiAlAsync(_session);
            _aiOutput.Visible = true;
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "AI asistanı yanıt vermedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _aiRunning = false;
            if (!IsDisposed) _ai.Enabled = true;
        }
    }

    private async Task AdminSohbetGonderAsync(string? quickPrompt = null)
    {
        var message = quickPrompt ?? _chatInput.Text?.Trim() ?? "";
        if (message.Length is < 3 or > 1000)
        {
            KonserMesajKutusu.Show("Soruyu 3–1000 karakter arasında yazın.", "Soru gerekli", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_chatRunning) return;
        try
        {
            OturumuDogrula();
            _chatRunning = true;
            _chatSend.Enabled = false;
            _chatHistory.Text += $"\r\n\r\nAdmin: {message}\r\nAI: Yanıt hazırlanıyor…";
            var reply = await BackendApiClient.AdminAiSohbetAsync(_session, message);
            _chatHistory.Text = $"AI önerileri danışma niteliğindedir. Moderasyon kararını admin verir.\r\n\r\nAdmin: {message}\r\nAI: {reply}";
            _chatInput.Text = "";
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "AI Yardımcı yanıt vermedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _chatRunning = false;
            if (!IsDisposed) _chatSend.Enabled = true;
        }
    }

    private async Task VeritabaniYedeginiDisariAktarAsync()
    {
        OturumuDogrula();
        if (KonserMesajKutusu.Show(
                "Yedek, bilet seri numaraları ve hesap bilgileri içerebilir. Dışa aktarım AES-GCM ile şifrelenir; başka bilgisayarda açabilmek için belirleyeceğiniz parolayı yedekten ayrı ve güvenli saklayın. Parola unutulursa yedek kurtarılamaz. Devam edilsin mi?",
                "Yedek verisi hakkında",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        using var passwordDialog = new YedekSifreDialog();
        if (passwordDialog.ShowDialog(this) != DialogResult.OK) return;

        using var dialog = new SaveFileDialog
        {
            Title = "Veritabanı yedeğini kaydet",
            Filter = "Şifreli Çal Bakalım yedeği (*.ksbackup)|*.ksbackup",
            DefaultExt = "ksbackup",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"konser-setlist-yedek-{DateTime.Now:yyyyMMdd-HHmmss}.ksbackup"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _backup.Enabled = false;
        try
        {
            await using var db = new KonserDbContext(_options);
            var databasePath = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
            var exportedPath = await Task.Run(() => SqliteVeritabaniYedeklemeServisi.YedegiDisariAktar(databasePath, dialog.FileName, passwordDialog.Password));
            KonserMesajKutusu.Show(
                $"Şifreli ve doğrulanmış veritabanı yedeği kaydedildi:\n{exportedPath}\n\nKurtarma parolasını dosyadan ayrı ve güvenli saklayın.",
                "Yedek hazır");
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Yedek dışa aktarılamadı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { if (!IsDisposed) _backup.Enabled = true; }
    }

    private async Task LogoutAsync()
    {
        _logout.Enabled = false;
        try
        {
            await BackendApiClient.YoneticiOturumunuKapatAsync(_session);
            BackRequested?.Invoke();
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Admin çıkışı yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed) _logout.Enabled = true;
        }
    }

    private void OturumuDogrula()
    {
        if (!_session.GecerliMi)
        {
            Close();
            throw new UnauthorizedAccessException("Admin oturumu sona erdi. Yeniden giriş yapın.");
        }
    }
}
