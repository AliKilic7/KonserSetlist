using System.Diagnostics;
using System.IO;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmTopluluk : XtraForm
{
    private readonly MemberSession? _session;
    private readonly PanelControl _feed = new() { AutoScroll = true };
    private readonly PanelControl _composer = new() { AutoScroll = true };
    private GlassCardPanel _sidebarCard = null!;
    private readonly TextEdit _title = new();
    private readonly MemoEdit _description = new();
    private readonly ComboBoxEdit _concert = new();
    private readonly LabelControl _selectedFile = new();
    private readonly MemoEdit _assistantPrompt = new();
    private readonly MemoEdit _assistantResponse = new();
    private readonly SimpleButton[] _assistantQuickQuestions = new SimpleButton[3];
    private readonly CheckEdit _aiConsent = new();
    private readonly SimpleButton _upload = new();
    private readonly SimpleButton _suggestTitle = new();
    private readonly SimpleButton _sendPrompt = new();
    private List<CommunityVideo> _videos = [];
    private List<CommunityConcert> _concerts = [];
    private string? _selectedFilePath;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmTopluluk(MemberSession? session)
    {
        _session = session;
        Text = "Çal Bakalım · Konser videoları";
        ClientSize = new Size(1180, 760);
        MinimumSize = new Size(920, 640);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.White;

        // The app's top navigation bar already offers back, the logo and sign-in,
        // so this page no longer repeats them in a second header. Signed-in
        // members keep a single "Hesabım" shortcut to their profile.
        SimpleButton[] headerActions = [];
        if (_session is { IsExpired: false } activeSession)
        {
            var account = new SimpleButton { Text = "Hesabım", Width = 128 };
            UiTheme.SetSvgIcon(account, "svgimages/business%20objects/bo_user.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            account.Click += (_, _) => NavigateToPage?.Invoke(new FrmUyeProfili(activeSession));
            headerActions = [account];
        }
        var top = SayfaDuzeni.BaslikBandi("Topluluk", "Konser videoları",
            "Sahneden anları paylaş, diğer dinleyicilerin videolarını keşfet.", headerActions);

        _feed.Dock = DockStyle.Fill;
        _feed.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _feed.Padding = Padding.Empty;
        _feed.Appearance.BackColor = Color.White;
        _feed.Appearance.Options.UseBackColor = true;

        _composer.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _composer.Padding = new Padding(0, 0, 0, 24);
        _composer.Appearance.BackColor = Color.White;
        _composer.Appearance.Options.UseBackColor = true;
        _sidebarCard = BuildSidebar();
        _composer.Controls.Add(_sidebarCard);
        var content = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        content.Controls.Add(_feed);
        void LayoutColumns()
        {
            int S(int value) => SayfaDuzeni.Olcekle(content, value);
            var wide = content.ClientSize.Width >= S(900);
            _composer.Dock = wide ? DockStyle.Right : DockStyle.Bottom;
            _composer.Width = wide ? S(400) : content.ClientSize.Width;
            _composer.Height = wide ? content.ClientSize.Height : Math.Max(S(240), content.ClientSize.Height * 45 / 100);
            var scrollbar = _composer.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            var sideMargin = wide ? 0 : S(SayfaDuzeni.SayfaKenari);
            _sidebarCard.Width = Math.Max(S(296), _composer.ClientSize.Width - sideMargin - S(SayfaDuzeni.SayfaKenari) - scrollbar);
            _sidebarCard.Location = new Point(sideMargin + _composer.AutoScrollPosition.X, S(SayfaDuzeni.Bosluk3) + _composer.AutoScrollPosition.Y);
            _feed.Dock = wide ? DockStyle.Fill : DockStyle.Top;
            if (!wide) _feed.Height = Math.Max(S(240), content.ClientSize.Height - _composer.Height);
        }
        content.Resize += (_, _) => LayoutColumns();
        content.Controls.Add(_composer);
        LayoutColumns();

        Controls.Add(content);
        Controls.Add(top);
        Load += async (_, _) => await FeedYukleAsync();
        _feed.Resize += (_, _) => { if (_videos.Count > 0) FeedGoster(); };
        UiTheme.Apply(this);
    }

    private GlassCardPanel BuildSidebar()
    {
        var card = new GlassCardPanel { UseAccentFrame = true, Location = new Point(SayfaDuzeni.Bosluk3, SayfaDuzeni.Bosluk3), Size = new Size(320, 960) };
        var signedIn = _session is { IsExpired: false };
        var accountText = SayfaDuzeni.Aciklama(_session is null ? "Konser anını toplulukla paylaş." : $"Oturum: {_session.Email}");

        _title.Properties.MaxLength = 120;
        _title.Properties.NullValuePrompt = "Sahnedeki anı kısaca anlat";
        _title.Properties.NullValuePromptShowForEmptyValue = true;
        _concert.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        var choose = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Video dosyası seç" });
        UiTheme.SetSvgIcon(choose, "svgimages/outlook%20inspired/glyph_video.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        choose.Click += (_, _) => VideoDosyasiSec();
        _selectedFile.AutoSizeMode = LabelAutoSizeMode.None;
        _selectedFile.Appearance.Font = SayfaDuzeni.NotYazisi;
        _selectedFile.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        _selectedFile.Appearance.Options.UseFont = true;
        _selectedFile.Appearance.Options.UseForeColor = true;
        _selectedFile.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisPath;
        _selectedFile.Appearance.Options.UseTextOptions = true;
        _selectedFile.Text = "Dosya seçilmedi";
        _upload.Text = signedIn ? "Videoyu paylaş" : "Giriş yap / Kayıt ol";
        SayfaDuzeni.Birincil(_upload);

        for (var i = 0; i < AssistantQuestions.Length; i++)
        {
            var question = AssistantQuestions[i];
            _assistantQuickQuestions[i] = SayfaDuzeni.Ikincil(new SimpleButton { Text = question, Enabled = signedIn });
            _assistantQuickQuestions[i].Appearance.Font = SayfaDuzeni.NotYazisi;
            _assistantQuickQuestions[i].Appearance.Options.UseFont = true;
            _assistantQuickQuestions[i].Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            _assistantQuickQuestions[i].Appearance.Options.UseTextOptions = true;
            _assistantQuickQuestions[i].Click += async (_, _) => await AsistanaSorAsync(question);
        }
        _assistantPrompt.Properties.NullValuePrompt = "Sorunu yaz…";
        _assistantPrompt.Properties.MaxLength = 800;
        _assistantPrompt.Enabled = signedIn;
        _sendPrompt.Text = "Gönder";
        _sendPrompt.Enabled = signedIn;
        _sendPrompt.Click += async (_, _) => await AsistanaSorAsync();
        _assistantResponse.Properties.ReadOnly = true;
        _assistantResponse.Text = signedIn ? "Konser ve şarkılar hakkında soru sor." : "Asistanı kullanmak için üye girişi yap.";
        var groupRequest = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Grup başvurusu yap" });
        groupRequest.Click += async (_, _) => await GrupBasvurusuAsync();

        var stack = new DikeyYigin(card, SayfaDuzeni.Bosluk3)
            .Ekle(SayfaDuzeni.Baslik("Sen de paylaş", SayfaDuzeni.BolumBasligiYazisi))
            .Ekle(accountText, SayfaDuzeni.Bosluk1)
            .Alan("Video başlığı", _title)
            .Alan("Konser (isteğe bağlı)", _concert)
            .Ekle(choose, SayfaDuzeni.Bosluk2, SayfaDuzeni.IkincilButonYuksekligi)
            .Ekle(_selectedFile, SayfaDuzeni.Bosluk1, 20)
            .Ekle(_upload, SayfaDuzeni.Bosluk2, SayfaDuzeni.BirincilButonYuksekligi)
            .Ekle(SayfaDuzeni.Not("MP4, MOV veya WEBM · en fazla 40 MB. Seri numarası gerekmez. Uygunsuz içerikler yöneticiler ve yapay zekâ tarafından incelenip kaldırılır."), SayfaDuzeni.Bosluk1)
            .Ekle(Ayirici(), SayfaDuzeni.Bosluk3, 1)
            .Ekle(SayfaDuzeni.Baslik("Konser asistanı", SayfaDuzeni.BolumBasligiYazisi), SayfaDuzeni.Bosluk3)
            .Ekle(SayfaDuzeni.Aciklama("Hazır sorulardan birini seç ya da kendi sorunu yaz."), SayfaDuzeni.Bosluk1);
        foreach (var button in _assistantQuickQuestions) stack.Ekle(button, SayfaDuzeni.Bosluk1, SayfaDuzeni.IkincilButonYuksekligi);
        stack.Ekle(_assistantPrompt, SayfaDuzeni.Bosluk2, 72)
            .Ekle(_sendPrompt, SayfaDuzeni.Bosluk1, SayfaDuzeni.IkincilButonYuksekligi)
            .Ekle(_assistantResponse, SayfaDuzeni.Bosluk2, 128)
            .Ekle(Ayirici(), SayfaDuzeni.Bosluk3, 1)
            .Ekle(SayfaDuzeni.Baslik("Grubun mu var?", SayfaDuzeni.BolumBasligiYazisi), SayfaDuzeni.Bosluk3)
            .Ekle(SayfaDuzeni.Aciklama("Grubunu Çal Bakalım'a eklemek için yöneticilere başvur."), SayfaDuzeni.Bosluk1)
            .Ekle(groupRequest, SayfaDuzeni.Bosluk2, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        _upload.Click += async (_, _) => await VideoYukleAsync();
        return card;
    }

    private static readonly string[] AssistantQuestions =
        ["Bu ay hangi konsere gitmeliyim?", "Duman konserinde hangi şarkılar çalınır?", "maNga'nın en sevilen şarkıları hangileri?"];

    private static PanelControl Ayirici()
    {
        var rule = new PanelControl { Height = 1, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.FromArgb(229, 229, 229) } };
        rule.Appearance.Options.UseBackColor = true;
        return rule;
    }

    private async Task FeedYukleAsync()
    {
        try
        {
            _videos = (await CommunityApiClient.VideosAsync(_session)).ToList();
            _concerts = (await CommunityApiClient.ConcertsAsync()).ToList();
            var priorSelection = _concert.SelectedIndex;
            _concert.Properties.Items.Clear();
            _concert.Properties.Items.Add("Konser seçme");
            _concert.Properties.Items.AddRange(_concerts.Select(x => $"{x.Artist} · {x.Name}").ToArray());
            _concert.SelectedIndex = priorSelection >= 0 && priorSelection < _concert.Properties.Items.Count ? priorSelection : 0;
            FeedGoster();
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Videolar yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void FeedGoster()
    {
        int S(int value) => SayfaDuzeni.Olcekle(_feed, value);
        _feed.SuspendLayout();
        foreach (Control old in _feed.Controls.Cast<Control>().ToList()) old.Dispose();
        _feed.Controls.Clear();
        var left = S(SayfaDuzeni.SayfaKenari);
        var scrollbar = SystemInformation.VerticalScrollBarWidth;
        var width = Math.Max(S(320), _feed.ClientSize.Width - left - S(SayfaDuzeni.Bosluk3) - scrollbar);
        var y = S(SayfaDuzeni.Bosluk3);
        var heading = SayfaDuzeni.Etiket(_videos.Count == 0 ? "AKIŞ" : $"AKIŞ · {_videos.Count} VİDEO", SayfaDuzeni.UstEtiketYazisi, Color.FromArgb(104, 104, 104), S(20));
        heading.SetBounds(left, y, width, S(20));
        _feed.Controls.Add(heading);
        y = heading.Bottom + S(SayfaDuzeni.Bosluk2);
        if (_videos.Count == 0)
        {
            var empty = new GlassCardPanel { UseAccentFrame = false, Location = new Point(left, y), Size = new Size(width, S(120)) };
            new DikeyYigin(empty)
                .Ekle(SayfaDuzeni.Baslik("Henüz video yok", SayfaDuzeni.BolumBasligiYazisi))
                .Ekle(SayfaDuzeni.Aciklama("İlk paylaşan sen ol: sağdaki formdan konser videonu yükle."), SayfaDuzeni.Bosluk1)
                .Yerlestir();
            _feed.Controls.Add(empty);
            UiTheme.Apply(empty);
            _feed.ResumeLayout();
            return;
        }

        foreach (var video in _videos.Take(50))
        {
            // Image-led metadata card: a red video tile, then title, meta and actions.
            var card = new GlassCardPanel { UseAccentFrame = false, Location = new Point(left, y), Size = new Size(width, S(168)) };
            var thumb = new PanelControl
            {
                Bounds = new Rectangle(S(24), S(24), S(176), S(120)),
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
                Appearance = { BackColor = Color.FromArgb(244, 241, 236) }
            };
            thumb.Appearance.Options.UseBackColor = true;
            var glyph = new PictureEdit { Bounds = new Rectangle(S(64), S(36), S(48), S(48)), Properties = { SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom } };
            glyph.SvgImage = UiTheme.GetSvgImage("svgimages/outlook%20inspired/glyph_video.svg");
            glyph.SvgImageSize = new Size(S(40), S(40));
            thumb.Controls.Add(glyph);
            var textLeft = thumb.Right + S(SayfaDuzeni.Bosluk3);
            var textWidth = Math.Max(S(160), width - textLeft - S(SayfaDuzeni.Bosluk3));
            var meta = SayfaDuzeni.Etiket((string.IsNullOrWhiteSpace(video.ConcertName) ? "TOPLULUK" : video.ConcertName.ToUpper(new System.Globalization.CultureInfo("tr-TR"))) + $" · {video.UploadedAtUtc.ToLocalTime():dd.MM.yyyy}",
                SayfaDuzeni.UstEtiketYazisi, Color.FromArgb(215, 38, 30), S(20));
            meta.SetBounds(textLeft, S(24), textWidth, S(20));
            var title = SayfaDuzeni.Baslik(video.Title, SayfaDuzeni.BolumBasligiYazisi);
            title.SetBounds(textLeft, meta.Bottom + S(4), textWidth, S(32));
            var stat = SayfaDuzeni.Not($"{video.Likes} beğeni  ·  {video.Comments} yorum");
            stat.SetBounds(textLeft, title.Bottom, textWidth, S(20));
            var buttonTop = card.Height - S(24) - S(40);
            var play = SayfaDuzeni.Birincil(new SimpleButton { Text = "İzle", Bounds = new Rectangle(textLeft, buttonTop, S(104), S(40)) });
            UiTheme.SetSvgIcon(play, "svgimages/xaf/action_debug_start.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            var like = new SimpleButton { Text = video.LikedByMe ? "Beğendin" : "Beğen", Bounds = new Rectangle(play.Right + S(8), buttonTop, S(120), S(40)) };
            UiTheme.SetSvgIcon(like, video.LikedByMe ? "svgimages/outlook%20inspired/unlike.svg" : "svgimages/icon%20builder/shopping_favorites.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            like.ToolTip = video.LikedByMe ? "Beğenmekten vazgeç" : "Beğen";
            var comments = new SimpleButton { Text = "Yorumlar", Bounds = new Rectangle(like.Right + S(8), buttonTop, S(128), S(40)) };
            UiTheme.SetSvgIcon(comments, "svgimages/icon%20builder/actions_comment.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            var report = new SimpleButton { Text = "Şikayet et", Size = new Size(S(128), S(40)), Visible = _session is { IsExpired: false } };
            UiTheme.SetSvgIcon(report, "svgimages/icon%20builder/actions_flag.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            report.Location = new Point(Math.Max(comments.Right + S(8), width - report.Width - S(24)), buttonTop);
            if (report.Right > width - S(8)) report.Visible = false;
            play.Click += async (_, _) => await VideoAc(video);
            like.Click += async (_, _) => await BegeniDegistirAsync(video);
            comments.Click += async (_, _) => await YorumlariAcAsync(video);
            report.Click += async (_, _) => await VideoBildirAsync(video);
            card.Controls.AddRange([thumb, meta, title, stat, play, like, comments, report]);
            _feed.Controls.Add(card);
            UiTheme.Apply(card);
            y += card.Height + S(SayfaDuzeni.Bosluk2);
        }
        var spacer = new LabelControl { Text = "", Bounds = new Rectangle(left, y, 1, S(SayfaDuzeni.Bosluk3)) };
        _feed.Controls.Add(spacer);
        _feed.ResumeLayout();
    }

    private async Task BegeniDegistirAsync(CommunityVideo video)
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        try { await CommunityApiClient.VideoBeğenAsync(_session, video); await FeedYukleAsync(); }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Beğeni kaydedilemedi"); }
    }

    private async Task YorumlariAcAsync(CommunityVideo video)
    {
        try
        {
            var comments = await CommunityApiClient.YorumlariGetirAsync(video, _session);
            using var dialog = new VideoYorumlariDialog(video.Title, comments, _session is not null);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
            await CommunityApiClient.YorumEkleAsync(_session, video, dialog.NewComment);
            await FeedYukleAsync();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Yorumlar yüklenemedi"); }
    }

    private async Task VideoBildirAsync(CommunityVideo video)
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        using var dialog = new VideoSikayetDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { await CommunityApiClient.SikayetEtAsync(_session, video, dialog.Reason); KonserMesajKutusu.Show("Şikayetin admin inceleme kuyruğuna iletildi.", "Bildirim alındı"); }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Bildirim gönderilemedi"); }
    }

    private async Task VideoAc(CommunityVideo video)
    {
        try
        {
            var path = await CommunityApiClient.VideoOynatAsync(video, _session);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video açılamadı"); }
    }

    private async Task BaslikOnerAsync()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        if (string.IsNullOrWhiteSpace(_description.Text) && string.IsNullOrWhiteSpace(_title.Text))
        {
            KonserMesajKutusu.Show("AI önerisi için kısa bir video başlığı veya açıklaması yaz.", "Açıklama gerekli");
            return;
        }
        try
        {
            var suggestions = await CommunityApiClient.AiVideoBasliklariAsync(_session, _title.Text ?? "", _description.Text ?? "");
            var firstLine = suggestions.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            if (firstLine is not null) _title.Text = firstLine;
            KonserMesajKutusu.Show(suggestions, "AI başlık önerileri");
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "AI başlık önerisi alınamadı"); }
    }

    private async Task VideoYukleAsync()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        if (string.IsNullOrWhiteSpace(_title.Text) || _title.Text.Trim().Length < 3) { KonserMesajKutusu.Show("Video başlığı en az 3 karakter olmalı.", "Başlık gerekli"); return; }
        if (string.IsNullOrEmpty(_selectedFilePath) || !File.Exists(_selectedFilePath)) { KonserMesajKutusu.Show("Önce bir video dosyası seç.", "Video dosyası gerekli"); return; }
        if (new FileInfo(_selectedFilePath).Length > 40L * 1024 * 1024) { KonserMesajKutusu.Show("Video en fazla 40 MB olabilir.", "Dosya çok büyük"); return; }
        try
        {
            SetBusy(true);
            var concertId = _concert.SelectedIndex > 0 ? _concerts.ElementAtOrDefault(_concert.SelectedIndex - 1)?.Id : null;
            var result = await CommunityApiClient.UploadVideoAsync(_session, _title.Text.Trim(), concertId, _selectedFilePath, true);
            _title.Text = "";
            _selectedFilePath = null;
            _selectedFile.Text = "";
            KonserMesajKutusu.Show($"{result.Title} alındı. AI ve yönetici incelemesi arka planda sürüyor.", "Video alındı");
            await FeedYukleAsync();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video yüklenemedi"); }
        finally { SetBusy(false); }
    }

    private void VideoDosyasiSec()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        using var dialog = new OpenFileDialog { Title = "Konser videosu seç", Filter = "Video (*.mp4;*.mov;*.webm)|*.mp4;*.mov;*.webm", CheckFileExists = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (new FileInfo(dialog.FileName).Length > 40L * 1024 * 1024) { KonserMesajKutusu.Show("Video en fazla 40 MB olabilir.", "Dosya çok büyük"); return; }
        _selectedFilePath = dialog.FileName;
        _selectedFile.Text = Path.GetFileName(dialog.FileName);
    }

    private async Task AsistanaSorAsync(string? quickQuestion = null)
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        var message = quickQuestion ?? _assistantPrompt.Text?.Trim() ?? "";
        if (message.Length is < 3 or > 800) { KonserMesajKutusu.Show("Sorunu 3–800 karakter arasında yaz.", "Soru gerekli"); return; }
        try
        {
            _sendPrompt.Enabled = false;
            foreach (var button in _assistantQuickQuestions) button.Enabled = false;
            _assistantResponse.Text = $"Soru: {message}\r\n\r\nYanıt hazırlanıyor…";
            _assistantResponse.Text = $"Soru: {message}\r\n\r\n{await CommunityApiClient.AiSohbetAsync(_session, message)}";
            _assistantPrompt.Text = "";
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Asistan yanıt vermedi"); }
        finally { if (!IsDisposed) { _sendPrompt.Enabled = _session is { IsExpired: false }; foreach (var button in _assistantQuickQuestions) button.Enabled = _session is { IsExpired: false }; } }
    }

    private async Task GrupBasvurusuAsync()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        using var dialog = new GrupBasvuruDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            await CommunityApiClient.GroupRequestAsync(_session, dialog.GroupName, dialog.Genre, dialog.Message);
            KonserMesajKutusu.Show("Grup başvurun admin incelemesine iletildi.", "Başvuru alındı");
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Başvuru gönderilemedi"); }
    }

    private void LoginGerekli()
    {
        KonserMesajKutusu.Show("Beğeni, yorum, bildirim ve video paylaşımı için üye girişi gerekli.", "Üye girişi gerekli");
        NavigateToPage?.Invoke(new FrmUyeGirisi());
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _upload.Enabled = _suggestTitle.Enabled = !busy;
    }

    private static LabelControl MakeLabel(string text, int x, int y, int width, int height, float size, bool bold, Color color)
    {
        var label = new LabelControl { Text = text, Location = new Point(x, y), Size = new Size(width, height), AutoSizeMode = LabelAutoSizeMode.None };
        label.Appearance.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        label.Appearance.ForeColor = color;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }
}

internal sealed class VideoSikayetDialog : XtraForm
{
    private readonly ComboBoxEdit _reason = new();
    private readonly MemoEdit _details = new();
    public string Reason => $"{_reason.Text}: {_details.Text?.Trim()}";

    public VideoSikayetDialog()
    {
        Text = "Videoyu şikayet et";
        ClientSize = new Size(480, 300);
        MinimumSize = new Size(480, 300);
        StartPosition = FormStartPosition.CenterParent;
        var heading = new LabelControl { Text = "Şikayet nedeni", Location = new Point(24, 24), Size = new Size(420, 24), AutoSizeMode = LabelAutoSizeMode.None };
        _reason.Location = new Point(24, 56);
        _reason.Size = new Size(420, 38);
        _reason.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _reason.Properties.Items.AddRange(["Uygunsuz içerik", "Taciz veya nefret", "Konserle ilgisiz", "Gizlilik ihlali", "Diğer"]);
        _reason.SelectedIndex = 0;
        _details.Location = new Point(24, 112);
        _details.Size = new Size(420, 96);
        _details.Properties.MaxLength = 450;
        _details.Properties.NullValuePrompt = "Kısa açıklama (isteğe bağlı)";
        _details.Properties.NullValuePromptShowForEmptyValue = true;
        var send = new SimpleButton { Text = "Şikayeti gönder", DialogResult = DialogResult.OK, Location = new Point(264, 232), Size = new Size(180, 40) };
        Controls.AddRange([heading, _reason, _details, send]);
        AcceptButton = send;
        UiTheme.Apply(this);
    }
}

internal sealed class VideoYorumlariDialog : XtraForm
{
    private readonly TextEdit _newComment = new();
    public string NewComment => _newComment.Text?.Trim() ?? "";

    public VideoYorumlariDialog(string title, IReadOnlyList<CommunityComment> comments, bool signedIn)
    {
        Text = "Video yorumları";
        ClientSize = new Size(580, 440);
        MinimumSize = new Size(520, 400);
        StartPosition = FormStartPosition.CenterParent;
        var heading = new LabelControl { Text = title, Location = new Point(24, 20), Size = new Size(520, 36), AutoSizeMode = LabelAutoSizeMode.None };
        heading.Appearance.Font = new Font("Segoe UI", 16, FontStyle.Bold);
        heading.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        heading.Appearance.Options.UseFont = true;
        heading.Appearance.Options.UseForeColor = true;
        var list = new MemoEdit { Location = new Point(24, 68), Size = new Size(520, 240), ReadOnly = true };
        list.Text = comments.Count == 0 ? "Henüz yorum yok. İlk yorumu sen yaz!" : string.Join(Environment.NewLine + Environment.NewLine,
            comments.Select(comment => $"{comment.Author} · {comment.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}\n{comment.Content}"));
        _newComment.Location = new Point(24, 324);
        _newComment.Size = new Size(520, 40);
        _newComment.Enabled = signedIn;
        _newComment.Properties.MaxLength = 500;
        _newComment.Properties.NullValuePrompt = signedIn ? "Yorumunu yaz" : "Yorum için giriş yap";
        _newComment.Properties.NullValuePromptShowForEmptyValue = true;
        var save = new SimpleButton { Text = "Yorum gönder", DialogResult = DialogResult.OK, Location = new Point(372, 376), Size = new Size(172, 40), Enabled = signedIn };
        save.Appearance.BackColor = Color.FromArgb(215, 38, 30);
        save.Appearance.ForeColor = Color.White;
        save.Appearance.Options.UseBackColor = true;
        save.Appearance.Options.UseForeColor = true;
        Controls.AddRange([heading, list, _newComment, save]);
        AcceptButton = save;
        UiTheme.Apply(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK && string.IsNullOrWhiteSpace(NewComment)) DialogResult = DialogResult.Cancel;
        base.OnFormClosing(e);
    }
}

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
        Text = "Grup başvurusu";
        ClientSize = new Size(600, 512);
        MinimumSize = new Size(560, 472);
        StartPosition = FormStartPosition.CenterParent;
        var title = new LabelControl { Text = "Grup başvurusu", Location = new Point(24, 20), Size = new Size(536, 36), AutoSizeMode = LabelAutoSizeMode.None };
        title.Appearance.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        title.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        var explanation = new LabelControl
        {
            Text = "Grupları sadece adminler açar. Grubunu eklemek için başvur; onaylanınca bu hesap grubunun hesabı olur ve panelden şarkılarını, konserlerini ve bilet seri numaralarını yönetirsin.",
            Location = new Point(24, 64), Size = new Size(536, 64), AutoSizeMode = LabelAutoSizeMode.None
        };
        explanation.Appearance.Font = new Font("Segoe UI", 9F);
        explanation.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        explanation.Appearance.Options.UseFont = true;
        explanation.Appearance.Options.UseForeColor = true;
        _name.Location = new Point(24, 144); _name.Size = new Size(536, 40); _name.Properties.NullValuePrompt = "Grup adı"; _name.Properties.NullValuePromptShowForEmptyValue = true; _name.Properties.MaxLength = 120;
        _genre.Location = new Point(24, 200); _genre.Size = new Size(536, 40); _genre.Properties.NullValuePrompt = "Tür (Rock, Pop…)"; _genre.Properties.NullValuePromptShowForEmptyValue = true; _genre.Properties.MaxLength = 80;
        _message.Location = new Point(24, 256); _message.Size = new Size(536, 168); _message.Properties.NullValuePrompt = "Admine mesajın: grubunu tanıt, sosyal medya hesaplarını ekle…"; _message.Properties.NullValuePromptShowForEmptyValue = true; _message.Properties.MaxLength = 1000;
        var send = new SimpleButton { Text = "Başvuruyu gönder", DialogResult = DialogResult.OK, Location = new Point(360, 448), Size = new Size(200, 40) };
        send.Appearance.BackColor = Color.FromArgb(215, 38, 30); send.Appearance.ForeColor = Color.White; send.Appearance.Options.UseBackColor = true; send.Appearance.Options.UseForeColor = true;
        Controls.AddRange([title, explanation, _name, _genre, _message, send]);
        AcceptButton = send;
        UiTheme.Apply(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK && (GroupName.Length < 2 || Message.Length < 10)) DialogResult = DialogResult.Cancel;
        base.OnFormClosing(e);
    }
}
