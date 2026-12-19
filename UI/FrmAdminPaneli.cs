using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using KonserSetlist.Business;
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

        // Header: same band as every content page; only account-level actions live here.
        _accounts = CreateButton("Hesaplar ve başvurular", 208, "svgimages/business%20objects/bo_user.svg", primary: false);
        _backup = CreateButton("Şifreli yedek", 160, "svgimages/export/export.svg", primary: false);
        _logout = CreateButton("Çıkış", 104, "svgimages/outlook%20inspired/close.svg", primary: false);
        var header = SayfaDuzeni.BaslikBandi("Yönetim", "Admin merkezi", $"{session.Eposta} · Sanatçı / grup hesapları, video incelemesi ve AI yardımcı", _accounts, _backup, _logout);

        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(48, 16, 48, 24) };
        var tabs = new DevExpress.XtraTab.XtraTabControl { Dock = DockStyle.Fill };
        var groupsPage = new DevExpress.XtraTab.XtraTabPage { Text = "Grup hesapları", Padding = new Padding(0, 16, 0, 0) };
        var aiPage = new DevExpress.XtraTab.XtraTabPage { Text = "AI ve inceleme", Padding = new Padding(0, 16, 0, 0) };
        tabs.TabPages.AddRange([groupsPage, aiPage]);

        // Groups tab: toolbar (refresh + primary create) above the grid card.
        var groupsToolbar = new PanelControl { Dock = DockStyle.Top, Height = 56, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        var groupsTitle = SayfaDuzeni.Baslik("Gruplar ve konser hareketleri", SayfaDuzeni.BolumBasligiYazisi);
        _refresh = CreateButton("Verileri yenile", 160, "svgimages/icon%20builder/actions_refresh.svg", primary: false);
        _addGroup = CreateButton("Grup hesabı oluştur", 200, "svgimages/icon%20builder/actions_add.svg", primary: true);
        groupsToolbar.Controls.AddRange([groupsTitle, _refresh, _addGroup]);
        groupsToolbar.Resize += (_, _) =>
        {
            int S(int value) => SayfaDuzeni.Olcekle(groupsToolbar, value);
            _addGroup.SetBounds(groupsToolbar.ClientSize.Width - S(200), 0, S(200), S(40));
            _refresh.SetBounds(_addGroup.Left - S(8) - S(160), 0, S(160), S(40));
            groupsTitle.SetBounds(0, S(4), Math.Max(S(120), _refresh.Left - S(16)), S(32));
        };
        _grid = new GridControl { Dock = DockStyle.Fill };
        _view = new GridView(_grid)
        {
            OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False },
            OptionsBehavior = { Editable = false, ReadOnly = true },
            RowHeight = 40
        };
        _grid.MainView = _view;
        _grid.ViewCollection.Add(_view);
        // Row/header colors come from UiTheme.StyleGrid.
        var gridCard = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        gridCard.Controls.Add(_grid);
        groupsPage.Controls.Add(gridCard);
        groupsPage.Controls.Add(groupsToolbar);

        // AI tab: review shortcuts, status summary and the assistant chat.
        var aiToolbar = new PanelControl { Dock = DockStyle.Top, Height = 56, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        _review = CreateButton("AI ve video inceleme", 216, "svgimages/miscellaneous/ai.svg", primary: true);
        _review.Click += (_, _) => NavigateToPage?.Invoke(new FrmAdminAiInceleme(_session));
        _ai = CreateButton("AI durum özeti", 176, "svgimages/miscellaneous/ai.svg", primary: false);
        aiToolbar.Controls.AddRange([_review, _ai]);
        aiToolbar.Resize += (_, _) =>
        {
            int S(int value) => SayfaDuzeni.Olcekle(aiToolbar, value);
            _review.SetBounds(0, 0, S(216), S(40));
            _ai.SetBounds(_review.Right + S(8), 0, S(176), S(40));
        };
        _aiOutput = new MemoEdit
        {
            Dock = DockStyle.Top,
            Height = 160,
            Visible = false,
            Properties = { ReadOnly = true, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple }
        };
        var aiOutputGap = new PanelControl { Dock = DockStyle.Top, Height = 16, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        _aiOutput.VisibleChanged += (_, _) => aiOutputGap.Visible = _aiOutput.Visible;
        aiOutputGap.Visible = false;

        var assistant = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var assistantTitle = SayfaDuzeni.Baslik("AI yardımcı", SayfaDuzeni.BolumBasligiYazisi);
        var assistantHint = SayfaDuzeni.Aciklama("Setlist önerisi, şarkı sırası ve içerik kontrolü için sor. Öneriler danışma niteliğindedir; kararı admin verir.");
        var quickPrompts = new[]
        {
            "Duman konseri için 12 şarkılık setlist öner", "Oylamaya göre bis şarkısı öner",
            "maNga Zorlu PSM için konser açıklaması yaz", "Riskli veya inceleme bekleyen videoları listele"
        };
        var promptButtons = quickPrompts.Select(prompt =>
        {
            var button = SayfaDuzeni.Ikincil(new SimpleButton { Text = prompt });
            button.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            button.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
            button.Appearance.Options.UseTextOptions = true;
            button.ToolTip = prompt;
            button.Click += async (_, _) => await AdminSohbetGonderAsync(prompt);
            return button;
        }).ToArray();
        _chatHistory.Properties.ReadOnly = true;
        _chatHistory.Text = "AI önerileri danışma niteliğindedir. Moderasyon kararını admin verir.";
        _chatInput.Properties.NullValuePrompt = "Sorunu yaz…";
        _chatInput.Properties.NullValuePromptShowForEmptyValue = true;
        _chatInput.Properties.MaxLength = 1000;
        _chatSend.Text = "Gönder";
        SayfaDuzeni.Birincil(_chatSend);
        _chatSend.Click += async (_, _) => await AdminSohbetGonderAsync();
        assistant.Controls.AddRange([assistantTitle, assistantHint, _chatHistory, _chatInput, _chatSend]);
        assistant.Controls.AddRange(promptButtons);
        void LayoutAssistant()
        {
            int S(int value) => SayfaDuzeni.Olcekle(assistant, value);
            var left = S(24);
            var width = assistant.ClientSize.Width - 2 * left;
            assistantTitle.SetBounds(left, S(24), width, S(28));
            assistantHint.SetBounds(left, assistantTitle.Bottom + S(4), width, SayfaDuzeni.MetinYuksekligi(assistantHint, width));
            var y = assistantHint.Bottom + S(16);
            var columnWidth = (width - S(8)) / 2;
            for (var i = 0; i < promptButtons.Length; i++)
                promptButtons[i].SetBounds(left + (i % 2) * (columnWidth + S(8)), y + (i / 2) * S(48), columnWidth, S(40));
            y += S(96);
            var inputTop = assistant.ClientSize.Height - S(24) - S(40);
            _chatSend.SetBounds(left + width - S(128), inputTop, S(128), S(40));
            _chatInput.SetBounds(left, inputTop, width - S(128) - S(8), S(40));
            _chatHistory.SetBounds(left, y, width, Math.Max(S(64), inputTop - S(16) - y));
        }
        assistant.Resize += (_, _) => LayoutAssistant();
        assistant.DpiChangedAfterParent += (_, _) => LayoutAssistant();
        aiPage.Controls.Add(assistant);
        aiPage.Controls.Add(aiOutputGap);
        aiPage.Controls.Add(_aiOutput);
        aiPage.Controls.Add(aiToolbar);

        body.Controls.Add(tabs);
        Controls.Add(body);
        Controls.Add(header);
        UiTheme.Apply(this);

        _addGroup.Click += async (_, _) => await CreateGroupAsync();
        _refresh.Click += async (_, _) => await RefreshDataAsync();
        _ai.Click += async (_, _) => await AskAiAsync();
        _backup.Click += async (_, _) => await VeritabaniYedeginiDisariAktarAsync();
        _accounts.Click += (_, _) => NavigateToPage?.Invoke(new FrmAdminHesapYonetimi(_session));
        _logout.Click += async (_, _) => await LogoutAsync();
        Load += async (_, _) =>
        {
            await RefreshDataAsync();
            await GuvenlikUyarisiniGosterAsync();
        };
    }

    private static SimpleButton CreateButton(string text, int width, string svg, bool primary)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, SayfaDuzeni.IkincilButonYuksekligi) };
        if (primary) SayfaDuzeni.Birincil(button);
        else SayfaDuzeni.Ikincil(button);
        UiTheme.SetSvgIcon(button, svg, new Size(16, 16), ImageLocation.MiddleLeft);
        button.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
        return button;
    }

    private async Task RefreshDataAsync()
    {
        try
        {
            OturumuDogrula();
            _grid.DataSource = await BackendApiClient.GruplariGetirAsync(_session);
            UiTheme.ApplyTurkishCaptions(_view);
            if (_view.Columns[nameof(GrupOzetSatiri.Eposta)] is { } emailColumn) emailColumn.Visible = false;
            _view.BestFitColumns();
            UiTheme.CompactNumericColumns(_view);
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Yönetim verileri yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Son 24 saatte şüpheli giriş veya erişim denemesi varsa yöneticiyi panel açılışında uyarır.</summary>
    private async Task GuvenlikUyarisiniGosterAsync()
    {
        try
        {
            var ozet = await BackendApiClient.GuvenlikOzetiGetirAsync(_session);
            if (!ozet.UyariGerekli || IsDisposed) return;
            KonserMesajKutusu.Show(
                "Son 24 saatte güvenlik günlüğüne şunlar kaydedildi:\n\n" +
                $"• Başarısız giriş denemesi: {ozet.BasarisizGiris}\n" +
                $"• Kilitli hesaba giriş denemesi: {ozet.KilitliHesapDenemesi}\n" +
                $"• Yetkisiz erişim veya hatalı bilet denemesi: {ozet.YetkisizErisim}\n" +
                $"• Hız sınırına takılan istek: {ozet.HizSiniri}\n\n" +
                "Bunlar size ait değilse ilgili hesapların parolalarını değiştirin. Ayrıntılar veri klasöründeki logs\\guvenlik-*.log dosyalarında.",
                "Güvenlik uyarısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or InvalidOperationException or UnauthorizedAccessException or TaskCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning($"Güvenlik özeti alınamadı: {ex.Message}");
        }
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
