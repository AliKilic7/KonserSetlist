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

        var header = new PanelControl { Dock = DockStyle.Top, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.White } };
        header.Appearance.Options.UseBackColor = true;
        var back = new SimpleButton { Text = "Geri", Size = new Size(76, 40), Location = new Point(24, 12) };
        UiTheme.SetSvgIcon(back, "svgimages/arrows/prev.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        back.Click += (_, _) => BackRequested?.Invoke();
        var brand = new LabelControl { Text = "ÇAL BAKALIM", Location = new Point(120, 20), Size = new Size(220, 24), AutoSizeMode = LabelAutoSizeMode.None };
        brand.Appearance.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        brand.Appearance.ForeColor = Color.FromArgb(215, 38, 30);
        brand.Appearance.Options.UseFont = true;
        brand.Appearance.Options.UseForeColor = true;
        var signIn = new SimpleButton { Text = _session is null ? "Giriş yap / Kayıt ol" : "Hesap", Size = new Size(160, 40), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        signIn.Location = new Point(Width - signIn.Width - 32, 12);
        signIn.Click += (_, _) =>
        {
            if (_session is null || _session.IsExpired) NavigateToPage?.Invoke(new FrmUyeGirisi());
            else NavigateToPage?.Invoke(new FrmUyeProfili(_session));
        };
        header.Resize += (_, _) => signIn.Left = header.ClientSize.Width - signIn.Width - 24;
        header.Controls.AddRange([back, brand, signIn]);

        var top = new PanelControl { Dock = DockStyle.Top, Height = 116, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(32, 20, 32, 16) };
        var overline = MakeLabel("TOPLULUK", 0, 0, 400, 20, 9, true, Color.FromArgb(215, 38, 30));
        var pageTitle = MakeLabel("Konser videoları", 0, 24, 800, 48, 28, true, Color.FromArgb(20, 20, 20));
        var subtitle = MakeLabel("Sahneden anları paylaş, diğer dinleyicilerin videolarını keşfet.", 0, 78, 760, 24, 10, false, Color.FromArgb(104, 104, 104));
        top.Controls.AddRange([overline, pageTitle, subtitle]);

        _feed.Dock = DockStyle.Fill;
        _feed.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _feed.Padding = new Padding(24, 8, 24, 24);
        _feed.Appearance.BackColor = Color.White;
        _feed.Appearance.Options.UseBackColor = true;

        _composer.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _composer.Padding = new Padding(20);
        _composer.Appearance.BackColor = Color.White;
        _composer.Appearance.Options.UseBackColor = true;
        _sidebarCard = BuildSidebar();
        _composer.Controls.Add(_sidebarCard);
        var content = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        content.Controls.Add(_feed);
        void LayoutColumns()
        {
            var wide = content.ClientSize.Width >= 900;
            _composer.Dock = wide ? DockStyle.Right : DockStyle.Bottom;
            _composer.Width = wide ? 368 : content.ClientSize.Width;
            _composer.Height = wide ? content.ClientSize.Height : 210;
            _sidebarCard.Width = Math.Max(328, _composer.ClientSize.Width - 40);
            _feed.Dock = wide ? DockStyle.Fill : DockStyle.Top;
            if (!wide) _feed.Height = Math.Max(320, content.ClientSize.Height - _composer.Height);
        }
        content.Resize += (_, _) => LayoutColumns();
        content.Controls.Add(_composer);
        LayoutColumns();

        Controls.Add(content);
        Controls.Add(top);
        Controls.Add(header);
        Load += async (_, _) => await FeedYukleAsync();
        _feed.Resize += (_, _) => { if (_videos.Count > 0) FeedGoster(); };
        UiTheme.Apply(this);
    }

    private GlassCardPanel BuildSidebar()
    {
        var card = new GlassCardPanel { UseAccentFrame = true, Location = new Point(16, 12), Size = new Size(328, 840), Padding = new Padding(16), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        var title = MakeLabel("Sen de paylaş", 16, 12, 300, 32, 18, true, Color.FromArgb(20, 20, 20));
        var accountText = MakeLabel(_session is null ? "Konser anını toplulukla paylaş." : $"Oturum: {_session.Email}", 16, 48, 300, 36, 9, false, Color.FromArgb(104, 104, 104));
        accountText.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        accountText.Appearance.Options.UseTextOptions = true;

        var titleLabel = MakeLabel("Video başlığı", 16, 92, 300, 20, 9, true, Color.FromArgb(20, 20, 20));
        _title.Location = new Point(16, 116);
        _title.Size = new Size(300, 38);
        _title.Properties.MaxLength = 120;
        _title.Properties.NullValuePrompt = "Sahnedeki anı kısaca anlat";
        _title.Properties.NullValuePromptShowForEmptyValue = true;

        var concertLabel = MakeLabel("Konser (isteğe bağlı)", 16, 164, 300, 20, 9, true, Color.FromArgb(20, 20, 20));
        _concert.Location = new Point(16, 188);
        _concert.Size = new Size(300, 38);
        _concert.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        var choose = new SimpleButton { Text = "Video dosyası seç", Location = new Point(16, 244), Size = new Size(300, 38) };
        choose.Click += (_, _) => VideoDosyasiSec();
        _selectedFile.Location = new Point(16, 288);
        _selectedFile.Size = new Size(300, 32);
        _selectedFile.AutoSizeMode = LabelAutoSizeMode.None;
        _selectedFile.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _selectedFile.Appearance.Options.UseTextOptions = true;
        _upload.Text = _session is null ? "Giriş yap / Kayıt ol" : "Videoyu paylaş";
        _upload.Location = new Point(16, 332);
        _upload.Size = new Size(300, 42);
        _upload.Appearance.BackColor = Color.FromArgb(215, 38, 30);
        _upload.Appearance.ForeColor = Color.White;
        _upload.Appearance.Options.UseBackColor = true;
        _upload.Appearance.Options.UseForeColor = true;

        var notice = MakeLabel("MP4, MOV veya WEBM · en fazla 40 MB. Seri numarası gerekmez.", 16, 388, 300, 38, 8, false, Color.FromArgb(104, 104, 104));
        notice.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        notice.Appearance.Options.UseTextOptions = true;
        var footer = MakeLabel("Uygunsuz içerikler yöneticiler ve yapay zeka tarafından incelenip kaldırılır.", 16, 436, 300, 48, 8, false, Color.FromArgb(104, 104, 104));
        footer.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        footer.Appearance.Options.UseTextOptions = true;
        var assistantTitle = MakeLabel("Konser Asistanı", 16, 496, 300, 28, 16, true, Color.FromArgb(20, 20, 20));
        var questions = new[] { "Bu ay hangi konsere gitmeliyim?", "Duman konserinde hangi şarkılar çalınır?", "maNga'nın en sevilen şarkıları hangileri?" };
        for (var i = 0; i < questions.Length; i++)
        {
            var question = questions[i];
            _assistantQuickQuestions[i] = new SimpleButton { Text = question, Location = new Point(16, 532 + i * 40), Size = new Size(300, 36), Enabled = _session is { IsExpired: false } };
            _assistantQuickQuestions[i].Click += async (_, _) => await AsistanaSorAsync(question);
        }
        _assistantPrompt.Location = new Point(16, 660);
        _assistantPrompt.Size = new Size(300, 64);
        _assistantPrompt.Properties.NullValuePrompt = "Sorunu yaz…";
        _assistantPrompt.Properties.MaxLength = 800;
        _assistantPrompt.Enabled = _session is { IsExpired: false };
        _sendPrompt.Text = "Gönder";
        _sendPrompt.Location = new Point(16, 732);
        _sendPrompt.Size = new Size(300, 36);
        _sendPrompt.Enabled = _session is { IsExpired: false };
        _sendPrompt.Click += async (_, _) => await AsistanaSorAsync();
        _assistantResponse.Location = new Point(16, 776);
        _assistantResponse.Size = new Size(300, 112);
        _assistantResponse.Properties.ReadOnly = true;
        _assistantResponse.Text = _session is { IsExpired: false } ? "Konser ve şarkılar hakkında soru sor." : "Asistanı kullanmak için üye girişi yap.";
        card.Size = new Size(328, 904);
        card.Controls.AddRange([title, accountText, titleLabel, _title, concertLabel, _concert, choose,
            _selectedFile, _upload, notice, footer, assistantTitle, _assistantPrompt, _sendPrompt, _assistantResponse]);
        card.Controls.AddRange(_assistantQuickQuestions);
        _upload.Click += async (_, _) => await VideoYukleAsync();
        return card;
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
        _feed.SuspendLayout();
        foreach (Control old in _feed.Controls) old.Dispose();
        _feed.Controls.Clear();
        var y = 8;
        if (_videos.Count == 0)
        {
            var empty = new GlassCardPanel { UseAccentFrame = false, Location = new Point(16, y), Size = new Size(Math.Max(300, _feed.ClientSize.Width - 56), 104) };
            var label = MakeLabel("Henüz video yok. İlk paylaşan sen ol!", 24, 32, empty.Width - 48, 32, 11, false, Color.FromArgb(104, 104, 104));
            empty.Controls.Add(label);
            _feed.Controls.Add(empty);
            _feed.ResumeLayout();
            return;
        }

        foreach (var video in _videos.Take(50))
        {
            var width = Math.Max(300, _feed.ClientSize.Width - 56);
            var card = new GlassCardPanel { UseAccentFrame = false, Location = new Point(16, y), Size = new Size(width, 164) };
            var title = MakeLabel(video.Title, 20, 16, width - 40, 32, 16, true, Color.FromArgb(20, 20, 20));
            var details = MakeLabel($"Topluluk üyesi{(string.IsNullOrWhiteSpace(video.ConcertName) ? "" : " · " + video.ConcertName)} · {video.UploadedAtUtc.ToLocalTime():dd.MM.yyyy}", 20, 52, width - 40, 24, 9, false, Color.FromArgb(104, 104, 104));
            var stat = MakeLabel($"♥ {video.Likes}   ·   Yorum {video.Comments}", 20, 84, width - 40, 24, 9, true, Color.FromArgb(104, 104, 104));
            var play = new SimpleButton { Text = "Videoyu izle", Location = new Point(20, 116), Size = new Size(124, 34) };
            UiTheme.SetSvgIcon(play, "svgimages/media/play.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            var like = new SimpleButton { Text = video.LikedByMe ? "Beğenmekten vazgeç" : "Beğen", Location = new Point(152, 116), Size = new Size(140, 34) };
            var comments = new SimpleButton { Text = "Yorumlar", Location = new Point(300, 116), Size = new Size(116, 34) };
            var report = new SimpleButton { Text = "Şikayet Et", Anchor = AnchorStyles.Top | AnchorStyles.Right, Size = new Size(104, 34), Visible = _session is { IsExpired: false } };
            report.Location = new Point(width - report.Width - 20, 116);
            play.Click += async (_, _) => await VideoAc(video);
            like.Click += async (_, _) => await BegeniDegistirAsync(video);
            comments.Click += async (_, _) => await YorumlariAcAsync(video);
            report.Click += async (_, _) => await VideoBildirAsync(video);
            card.Controls.AddRange([title, details, stat, play, like, comments, report]);
            _feed.Controls.Add(card);
            y += card.Height + 16;
        }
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
        Text = "Sanatçı / grup başvurusu";
        ClientSize = new Size(600, 512);
        MinimumSize = new Size(560, 472);
        StartPosition = FormStartPosition.CenterParent;
        var title = new LabelControl { Text = "Sanatçı / grup başvurusu", Location = new Point(24, 20), Size = new Size(536, 36), AutoSizeMode = LabelAutoSizeMode.None };
        title.Appearance.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        title.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        var explanation = new LabelControl
        {
            Text = "Sanatçı veya grubunu eklemek için başvur. Onaylanınca bu e-posta hesabı sanatçı paneline bağlanır; şarkılarını, konserlerini ve bilet işlemlerini yönetebilirsin.",
            Location = new Point(24, 64), Size = new Size(536, 64), AutoSizeMode = LabelAutoSizeMode.None
        };
        explanation.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        explanation.Appearance.Options.UseTextOptions = true;
        explanation.Appearance.Font = new Font("Segoe UI", 9F);
        explanation.Appearance.ForeColor = Color.FromArgb(104, 104, 104);
        explanation.Appearance.Options.UseFont = true;
        explanation.Appearance.Options.UseForeColor = true;
        _name.Location = new Point(24, 144); _name.Size = new Size(536, 40); _name.Properties.NullValuePrompt = "Sanatçı veya grup adı"; _name.Properties.NullValuePromptShowForEmptyValue = true; _name.Properties.MaxLength = 120;
        _genre.Location = new Point(24, 200); _genre.Size = new Size(536, 40); _genre.Properties.NullValuePrompt = "Tür (Rock, Pop…)"; _genre.Properties.NullValuePromptShowForEmptyValue = true; _genre.Properties.MaxLength = 80;
        _message.Location = new Point(24, 256); _message.Size = new Size(536, 168); _message.Properties.NullValuePrompt = "Yöneticiye not: sanatçı veya grubunu tanıt…"; _message.Properties.NullValuePromptShowForEmptyValue = true; _message.Properties.MaxLength = 1000;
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
