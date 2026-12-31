using System.Diagnostics;
using System.IO;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

internal sealed class FrmTopluluk : XtraForm
{
    private readonly MemberSession? _session;
    internal MemberSession? Oturum => _session;
    internal bool UyeGirisiYapildi => _session is not null;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? GrupPaneliIstendi { get; set; }
    // Skinned scroll hosts: their scrollbars follow the light/dark palette.
    private readonly XtraScrollableControl _feed = new() { AutoScroll = true, AlwaysScrollActiveControlIntoView = false };
    private readonly XtraScrollableControl _composer = new() { AutoScroll = true, AlwaysScrollActiveControlIntoView = false };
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
        // so this page no longer repeats them in a second header. Members whose
        // group was approved get a single shortcut to its artist panel.
        SimpleButton[] headerActions = [];
        if (_session is { IsExpired: false, SanatciAdi: { } groupName })
        {
            var group = new SimpleButton { Text = $"Grubum: {(groupName.Length > 20 ? groupName[..19] + "…" : groupName)}", Width = 240, ToolTip = groupName };
            UiTheme.SetSvgIcon(group, "svgimages/business%20objects/bo_user.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            group.Click += (_, _) => GrupPaneliIstendi?.Invoke();
            headerActions = [group];
        }
        var top = SayfaDuzeni.BaslikBandi("Topluluk", "Konser videoları",
            "Sahneden anları paylaş, diğer dinleyicilerin videolarını keşfet.", headerActions);

        _feed.Dock = DockStyle.Fill;
        _feed.Padding = Padding.Empty;
        _feed.Appearance.BackColor = Color.Transparent;
        _feed.Appearance.Options.UseBackColor = true;

        _composer.Padding = new Padding(0, 0, 0, 24);
        _composer.Appearance.BackColor = Color.Transparent;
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
        var groupRequest = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Sanatçı / grup başvurusu yap" });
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
        var heading = SayfaDuzeni.Etiket(_videos.Count == 0 ? "AKIŞ" : $"AKIŞ · {_videos.Count} VİDEO", SayfaDuzeni.UstEtiketYazisi, UiTheme.MutedTextColor, S(20));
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
            // Narrow feed column (small windows): drop the thumbnail tile and use
            // an icon-only report button so the title and all actions stay visible.
            var compact = width < S(640);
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
            thumb.Visible = !compact;
            var textLeft = compact ? S(SayfaDuzeni.Bosluk3) : thumb.Right + S(SayfaDuzeni.Bosluk3);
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
            UiTheme.SetSvgIcon(like, video.LikedByMe ? "svgimages/diagramicons/check.svg" : "svgimages/icon%20builder/shopping_favorites.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            like.ToolTip = video.LikedByMe ? "Beğenmekten vazgeç" : "Beğen";
            var comments = new SimpleButton { Text = "Yorumlar", Bounds = new Rectangle(like.Right + S(8), buttonTop, S(128), S(40)) };
            UiTheme.SetSvgIcon(comments, "svgimages/icon%20builder/actions_comment.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            var report = new SimpleButton { Text = compact ? "" : "Şikayet et", Size = new Size(compact ? S(40) : S(128), S(40)), Visible = _session is { IsExpired: false } };
            UiTheme.SetSvgIcon(report, "svgimages/icon%20builder/actions_flag.svg", new Size(16, 16), compact ? ImageLocation.MiddleCenter : ImageLocation.MiddleLeft);
            report.ToolTip = "Şikayet et";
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
            KonserMesajKutusu.Show("Sanatçı / grup başvurunuz yönetici incelemesine iletildi.", "Başvuru alındı");
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Başvuru gönderilemedi"); }
    }

    private void LoginGerekli()
    {
        KonserMesajKutusu.Show("Beğeni, yorum, bildirim ve video paylaşımı için üye girişi gerekli.", "Üye girişi gerekli");
        NavigateToPage?.Invoke(new FrmUyeGirisi(videolaraDon: true));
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

/// <summary>Shared shell for the small community dialogs: one card, stacked fields, actions bottom-right.</summary>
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

internal sealed class VideoSikayetDialog : XtraForm
{
    private readonly ComboBoxEdit _reason = new();
    private readonly MemoEdit _details = new();
    public string Reason => $"{_reason.Text}: {_details.Text?.Trim()}";

    public VideoSikayetDialog()
    {
        _reason.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _reason.Properties.Items.AddRange(["Uygunsuz içerik", "Taciz veya nefret", "Konserle ilgisiz", "Gizlilik ihlali", "Diğer"]);
        _reason.SelectedIndex = 0;
        _details.Properties.MaxLength = 450;
        _details.Properties.NullValuePrompt = "Kısa açıklama (isteğe bağlı)";
        _details.Properties.NullValuePromptShowForEmptyValue = true;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var send = SayfaDuzeni.Birincil(new SimpleButton { Text = "Şikayeti gönder", Width = 176, DialogResult = DialogResult.OK });
        KucukDialog.Kur(this, "Videoyu şikayet et", 480)
            .Ekle(SayfaDuzeni.Baslik("Videoyu şikayet et", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Şikayetin admin inceleme kuyruğuna gider."), SayfaDuzeni.Bosluk1)
            .Alan("Şikayet nedeni", _reason)
            .Alan("Açıklama", _details, editorHeight: 96)
            .Ekle(KucukDialog.Eylemler(cancel, send), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        AcceptButton = send;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }
}

internal sealed class VideoYorumlariDialog : XtraForm
{
    private readonly TextEdit _newComment = new();
    public string NewComment => _newComment.Text?.Trim() ?? "";

    public VideoYorumlariDialog(string title, IReadOnlyList<CommunityComment> comments, bool signedIn)
    {
        var list = new MemoEdit { ReadOnly = true };
        list.Text = comments.Count == 0 ? "Henüz yorum yok. İlk yorumu sen yaz!" : string.Join(Environment.NewLine + Environment.NewLine,
            comments.Select(comment => $"{comment.Author} · {comment.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}{Environment.NewLine}{comment.Content}"));
        _newComment.Enabled = signedIn;
        _newComment.Properties.MaxLength = 500;
        _newComment.Properties.NullValuePrompt = signedIn ? "Yorumunu yaz" : "Yorum için giriş yap";
        _newComment.Properties.NullValuePromptShowForEmptyValue = true;
        var close = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Kapat", Width = 112, DialogResult = DialogResult.Cancel });
        var save = SayfaDuzeni.Birincil(new SimpleButton { Text = "Yorum gönder", Width = 160, DialogResult = DialogResult.OK, Enabled = signedIn });
        KucukDialog.Kur(this, "Video yorumları", 600)
            .Ekle(SayfaDuzeni.UstEtiket($"Yorumlar · {comments.Count}"))
            .Ekle(SayfaDuzeni.Baslik(title, SayfaDuzeni.KartBasligiYazisi), SayfaDuzeni.Bosluk1)
            .Ekle(list, SayfaDuzeni.Bosluk2, 224)
            .Alan("Yeni yorum", _newComment)
            .Ekle(KucukDialog.Eylemler(close, save), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        AcceptButton = save;
        CancelButton = close;
        // Opening focused the read-only list, which selected every comment.
        Shown += (_, _) =>
        {
            list.SelectionStart = 0;
            list.SelectionLength = 0;
            if (_newComment.Enabled) _newComment.Focus(); else ActiveControl = null;
        };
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
