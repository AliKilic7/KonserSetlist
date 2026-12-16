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
    private readonly MemoEdit _assistantPrompt = new();
    private readonly MemoEdit _assistantResponse = new();
    private readonly CheckEdit _aiConsent = new();
    private readonly SimpleButton _upload = new();
    private readonly SimpleButton _suggestTitle = new();
    private readonly SimpleButton _sendPrompt = new();
    private List<CommunityVideo> _videos = [];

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
        var signIn = new SimpleButton { Text = _session is null ? "Üye girişi" : "Hesap", Size = new Size(128, 40), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        signIn.Location = new Point(Width - signIn.Width - 32, 12);
        signIn.Click += (_, _) =>
        {
            if (_session is null || _session.IsExpired) NavigateToPage?.Invoke(new FrmUyeGirisi());
            else KonserMesajKutusu.Show(_session.Email, "Oturum açık");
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
        var accountText = MakeLabel(_session is null ? "Video paylaşmak için üye hesabıyla giriş yap." : $"Oturum: {_session.Email}", 16, 48, 300, 36, 9, false, Color.FromArgb(104, 104, 104));
        accountText.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        accountText.Appearance.Options.UseTextOptions = true;

        var titleLabel = MakeLabel("Video başlığı", 16, 92, 300, 20, 9, true, Color.FromArgb(20, 20, 20));
        _title.Location = new Point(16, 116);
        _title.Size = new Size(300, 38);
        _title.Properties.MaxLength = 120;
        _title.Properties.NullValuePrompt = "Sahnedeki anı kısaca anlat";
        _title.Properties.NullValuePromptShowForEmptyValue = true;

        var descriptionLabel = MakeLabel("Açıklama (isteğe bağlı)", 16, 164, 300, 20, 9, true, Color.FromArgb(20, 20, 20));
        _description.Location = new Point(16, 188);
        _description.Size = new Size(300, 72);
        _description.Properties.MaxLength = 700;
        _description.Properties.NullValuePrompt = "Video için bağlam veya anı ekle";
        _description.Properties.NullValuePromptShowForEmptyValue = true;

        _suggestTitle.Text = "AI ile başlık öner";
        _suggestTitle.Location = new Point(16, 272);
        _suggestTitle.Size = new Size(300, 38);
        UiTheme.SetSvgIcon(_suggestTitle, "svgimages/miscellaneous/smarttag.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        _aiConsent.Text = "Video AI güvenlik ön incelemesine gönderilsin";
        _aiConsent.Location = new Point(16, 320);
        _aiConsent.Size = new Size(300, 32);
        _aiConsent.Properties.Appearance.Font = new Font("Segoe UI", 8.5F);
        _aiConsent.Properties.Appearance.Options.UseFont = true;

        _upload.Text = _session is null ? "Giriş yapıp paylaş" : "Video dosyası seç ve paylaş";
        _upload.Location = new Point(16, 360);
        _upload.Size = new Size(300, 42);
        _upload.Appearance.BackColor = Color.FromArgb(215, 38, 30);
        _upload.Appearance.ForeColor = Color.White;
        _upload.Appearance.Options.UseBackColor = true;
        _upload.Appearance.Options.UseForeColor = true;

        var notice = MakeLabel("MP4, MOV veya WebM · en fazla 40 MB · bilet seri numarası gerekmez. Paylaşımlar admin incelemesinden sonra görünür.", 16, 412, 300, 54, 8, false, Color.FromArgb(104, 104, 104));
        notice.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        notice.Appearance.Options.UseTextOptions = true;

        var groupRequest = new SimpleButton { Text = "Grup oluşturulması için başvur", Location = new Point(16, 476), Size = new Size(300, 38) };
        groupRequest.Click += async (_, _) => await GrupBasvurusuAsync();

        var assistantTitle = MakeLabel("Konser asistanı", 16, 532, 300, 28, 16, true, Color.FromArgb(20, 20, 20));
        var assistantHint = MakeLabel("Konser, şarkı ve setlist hakkında sor.", 16, 562, 300, 22, 9, false, Color.FromArgb(104, 104, 104));
        _assistantPrompt.Location = new Point(16, 592);
        _assistantPrompt.Size = new Size(300, 64);
        _assistantPrompt.Properties.MaxLength = 800;
        _assistantPrompt.Properties.NullValuePrompt = "Sorunu yaz…";
        _assistantPrompt.Properties.NullValuePromptShowForEmptyValue = true;
        _sendPrompt.Text = "Sor";
        _sendPrompt.Location = new Point(16, 664);
        _sendPrompt.Size = new Size(300, 38);
        _sendPrompt.Click += async (_, _) => await AsistanaSorAsync();
        _assistantResponse.Location = new Point(16, 712);
        _assistantResponse.Size = new Size(300, 100);
        _assistantResponse.Properties.ReadOnly = true;
        _assistantResponse.Properties.ScrollBars = ScrollBars.Vertical;
        card.Controls.AddRange([title, accountText, titleLabel, _title, descriptionLabel, _description,
            _suggestTitle, _aiConsent, _upload, notice, groupRequest, assistantTitle, assistantHint,
            _assistantPrompt, _sendPrompt, _assistantResponse]);
        _suggestTitle.Click += async (_, _) => await BaslikOnerAsync();
        _upload.Click += async (_, _) => await VideoYukleAsync();
        return card;
    }

    private async Task FeedYukleAsync()
    {
        try
        {
            _videos = (await CommunityApiClient.VideosAsync(_session)).ToList();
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
            var details = MakeLabel($"{video.Artist ?? "Konser topluluğu"}{(string.IsNullOrWhiteSpace(video.ConcertName) ? "" : " · " + video.ConcertName)} · {video.UploadedAtUtc.ToLocalTime():dd.MM.yyyy}", 20, 52, width - 40, 24, 9, false, Color.FromArgb(104, 104, 104));
            var stat = MakeLabel($"♥ {video.Likes}   ·   Yorum {video.Comments}", 20, 84, width - 40, 24, 9, true, Color.FromArgb(104, 104, 104));
            var play = new SimpleButton { Text = "Videoyu izle", Location = new Point(20, 116), Size = new Size(124, 34) };
            UiTheme.SetSvgIcon(play, "svgimages/media/play.svg", new Size(16, 16), ImageLocation.MiddleLeft);
            var like = new SimpleButton { Text = video.LikedByMe ? "Beğenmekten vazgeç" : "Beğen", Location = new Point(152, 116), Size = new Size(140, 34) };
            var comments = new SimpleButton { Text = "Yorumlar", Location = new Point(300, 116), Size = new Size(116, 34) };
            var report = new SimpleButton { Text = "Bildir", Anchor = AnchorStyles.Top | AnchorStyles.Right, Size = new Size(88, 34) };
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
        var reason = KonserGirdiKutusu.Show("Bu videoyu neden bildiriyorsun? Kısa bir açıklama yaz.", "Video bildir", "");
        if (string.IsNullOrWhiteSpace(reason)) return;
        try { await CommunityApiClient.SikayetEtAsync(_session, video, reason.Trim()); KonserMesajKutusu.Show("Bildirimin admin inceleme kuyruğuna iletildi.", "Bildirim alındı"); }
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
        if (!_aiConsent.Checked) { KonserMesajKutusu.Show("Video AI güvenlik ön incelemesine gitmeden paylaşılmaz. Devam etmek için kutuyu işaretle.", "AI inceleme onayı gerekli"); return; }
        if (string.IsNullOrWhiteSpace(_title.Text) || _title.Text.Trim().Length < 3) { KonserMesajKutusu.Show("Video başlığı en az 3 karakter olmalı.", "Başlık gerekli"); return; }
        using var dialog = new OpenFileDialog { Title = "Konser videosu seç", Filter = "Video (*.mp4;*.mov;*.webm)|*.mp4;*.mov;*.webm", CheckFileExists = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (new FileInfo(dialog.FileName).Length > 40L * 1024 * 1024) { KonserMesajKutusu.Show("Video en fazla 40 MB olabilir.", "Dosya çok büyük"); return; }
        try
        {
            SetBusy(true);
            var result = await CommunityApiClient.UploadVideoAsync(_session, _title.Text.Trim(), null, dialog.FileName, true);
            _title.Text = _description.Text = "";
            KonserMesajKutusu.Show($"{result.Title} admin incelemesine gönderildi. İnceleme tamamlanınca video listede görünür.", "Video alındı");
            await FeedYukleAsync();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video yüklenemedi"); }
        finally { SetBusy(false); }
    }

    private async Task AsistanaSorAsync()
    {
        var message = _assistantPrompt.Text?.Trim() ?? "";
        if (message.Length is < 3 or > 800) { KonserMesajKutusu.Show("Sorunu 3–800 karakter arasında yaz.", "Soru gerekli"); return; }
        try
        {
            _sendPrompt.Enabled = false;
            _assistantResponse.Text = await CommunityApiClient.AiSohbetAsync(_session, message);
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Asistan yanıt vermedi"); }
        finally { if (!IsDisposed) _sendPrompt.Enabled = true; }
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
        ClientSize = new Size(560, 430);
        MinimumSize = new Size(520, 390);
        StartPosition = FormStartPosition.CenterParent;
        var title = new LabelControl { Text = "Grup başvurusu", Location = new Point(24, 20), Size = new Size(500, 36), AutoSizeMode = LabelAutoSizeMode.None };
        title.Appearance.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        title.Appearance.ForeColor = Color.FromArgb(20, 20, 20);
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        _name.Location = new Point(24, 76); _name.Size = new Size(500, 40); _name.Properties.NullValuePrompt = "Grup adı"; _name.Properties.NullValuePromptShowForEmptyValue = true; _name.Properties.MaxLength = 120;
        _genre.Location = new Point(24, 132); _genre.Size = new Size(500, 40); _genre.Properties.NullValuePrompt = "Tür (Rock, Pop…)"; _genre.Properties.NullValuePromptShowForEmptyValue = true; _genre.Properties.MaxLength = 80;
        _message.Location = new Point(24, 188); _message.Size = new Size(500, 150); _message.Properties.NullValuePrompt = "Admin'e mesajın: grubunu tanıt, sosyal medya hesaplarını ekle…"; _message.Properties.NullValuePromptShowForEmptyValue = true; _message.Properties.MaxLength = 1000;
        var send = new SimpleButton { Text = "Başvuruyu gönder", DialogResult = DialogResult.OK, Location = new Point(324, 360), Size = new Size(200, 42) };
        send.Appearance.BackColor = Color.FromArgb(215, 38, 30); send.Appearance.ForeColor = Color.White; send.Appearance.Options.UseBackColor = true; send.Appearance.Options.UseForeColor = true;
        Controls.AddRange([title, _name, _genre, _message, send]);
        AcceptButton = send;
        UiTheme.Apply(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK && (GroupName.Length < 2 || Message.Length < 10)) DialogResult = DialogResult.Cancel;
        base.OnFormClosing(e);
    }
}
