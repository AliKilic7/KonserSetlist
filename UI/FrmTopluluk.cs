using System.Diagnostics;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>
/// Videos page. The videos use the whole page width as a responsive card grid;
/// sharing, the assistant and the group application open from the page header.
/// </summary>
internal sealed class FrmTopluluk : XtraForm
{
    private const int EnCokKart = 50;
    private readonly MemberSession? _session;
    internal MemberSession? Oturum => _session;
    internal bool UyeGirisiYapildi => _session is not null;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? GrupPaneliIstendi { get; set; }
    // Skinned scroll host: its scrollbar follows the light/dark palette.
    private readonly XtraScrollableControl _feed = new() { Dock = DockStyle.Fill, AutoScroll = true, AlwaysScrollActiveControlIntoView = false };
    private readonly PanelControl _filters = new() { Dock = DockStyle.Top, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
    private readonly TextEdit _search = new();
    private readonly ComboBoxEdit _concertFilter = new();
    private readonly ComboBoxEdit _sort = new();
    private readonly LabelControl _count = SayfaDuzeni.Etiket("", SayfaDuzeni.NotYazisi, UiTheme.MutedTextColor, 20);
    private readonly List<GlassCardPanel> _cards = [];
    private readonly LabelControl _spacer = new() { Text = "", AutoSizeMode = LabelAutoSizeMode.None };
    private GlassCardPanel? _message;
    private List<CommunityVideo> _videos = [];
    private List<CommunityConcert> _concerts = [];
    private List<int> _filterConcertIds = [];
    private bool _filtersUpdating;
    private bool _layoutRunning;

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

        var share = SayfaDuzeni.Birincil(new SimpleButton { Text = "Video paylaş", Width = 160 });
        UiTheme.SetSvgIcon(share, "svgimages/outlook%20inspired/glyph_video.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        share.Click += async (_, _) => await VideoPaylasAsync();
        var assistant = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Konser asistanı", Width = 176 });
        UiTheme.SetSvgIcon(assistant, "svgimages/icon%20builder/actions_comment.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        assistant.Click += (_, _) => AsistaniAc();
        // Members whose group was approved go to its panel; everyone else can apply.
        var group = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Grup başvurusu", Width = 176, ToolTip = "Sanatçı veya grubunu Çal Bakalım'a eklemek için başvur" });
        if (_session is { IsExpired: false, SanatciAdi: { } groupName })
        {
            group.Text = $"Grubum: {(groupName.Length > 20 ? groupName[..19] + "…" : groupName)}";
            group.Width = 240;
            group.ToolTip = groupName;
            group.Click += (_, _) => GrupPaneliIstendi?.Invoke();
        }
        else group.Click += async (_, _) => await GrupBasvurusuAsync();
        UiTheme.SetSvgIcon(group, "svgimages/business%20objects/bo_user.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var top = SayfaDuzeni.BaslikBandi("Topluluk", "Konser videoları",
            "Sahneden anları izle, beğen ve kendi videonu paylaş.", group, assistant, share);

        _feed.Appearance.BackColor = Color.Transparent;
        _feed.Appearance.Options.UseBackColor = true;
        FiltreleriKur();

        Controls.Add(_feed);
        Controls.Add(_filters);
        Controls.Add(top);
        Load += async (_, _) => await FeedYukleAsync();
        _feed.Resize += (_, _) => KartlariYerlestir();
        _feed.DpiChangedAfterParent += (_, _) => KartlariYerlestir();
        UiTheme.Apply(this);
    }

    private void FiltreleriKur()
    {
        _filters.Appearance.Options.UseBackColor = true;
        _search.Properties.AutoHeight = false;
        _search.Properties.NullValuePrompt = "Video, sanatçı veya konser ara";
        _search.Properties.NullValuePromptShowForEmptyValue = true;
        // Rebuild the grid once typing pauses, not on every key.
        _search.Properties.EditValueChangedFiringMode = DevExpress.XtraEditors.Controls.EditValueChangedFiringMode.Buffered;
        _search.Properties.EditValueChangedDelay = 250;
        foreach (var (combo, name) in new[] { (_concertFilter, "Konsere göre süz"), (_sort, "Sıralama") })
        {
            combo.Properties.AutoHeight = false;
            combo.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            combo.AccessibleName = combo.ToolTip = name;
        }
        _search.AccessibleName = "Videolarda ara";
        _concertFilter.Properties.Items.Add("Tüm konserler");
        _concertFilter.SelectedIndex = 0;
        _sort.Properties.Items.AddRange(new[] { "En yeni", "En çok beğenilen", "En çok yorumlanan" });
        _sort.SelectedIndex = 0;
        _count.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        _filters.Controls.AddRange([_search, _concertFilter, _sort, _count]);
        _search.EditValueChanged += (_, _) => FeedGoster();
        _concertFilter.SelectedIndexChanged += (_, _) => FeedGoster();
        _sort.SelectedIndexChanged += (_, _) => FeedGoster();

        void Layout()
        {
            int S(int value) => SayfaDuzeni.Olcekle(_filters, value);
            var left = S(SayfaDuzeni.SayfaKenari);
            var width = _filters.ClientSize.Width - 2 * left;
            int gap = S(SayfaDuzeni.Bosluk1), top = S(SayfaDuzeni.Bosluk3), height = S(SayfaDuzeni.AlanYuksekligi);
            int concertWidth = S(216), sortWidth = S(176), countWidth = S(144);
            var searchSpace = width - concertWidth - sortWidth - 2 * gap;
            _count.Visible = searchSpace - countWidth - S(SayfaDuzeni.Bosluk3) >= S(200);
            var searchWidth = _count.Visible ? Math.Min(S(400), searchSpace - countWidth - S(SayfaDuzeni.Bosluk3)) : searchSpace;
            _search.SetBounds(left, top, Math.Max(S(160), searchWidth), height);
            _concertFilter.SetBounds(_search.Right + gap, top, concertWidth, height);
            _sort.SetBounds(_concertFilter.Right + gap, top, sortWidth, height);
            _count.SetBounds(left + width - countWidth, top + (height - S(20)) / 2, countWidth, S(20));
            if (_filters.Height != top + height) _filters.Height = top + height;
        }
        _filters.Resize += (_, _) => Layout();
        _filters.DpiChangedAfterParent += (_, _) => Layout();
        Layout();
    }

    private async Task FeedYukleAsync()
    {
        try
        {
            if (_videos.Count == 0) _count.Text = "Yükleniyor…";
            var videos = (await CommunityApiClient.VideosAsync(_session)).ToList();
            var concerts = (await CommunityApiClient.ConcertsAsync()).ToList();
            if (IsDisposed) return;
            _videos = videos;
            _concerts = concerts;
            KonserSuzgeciniDoldur();
            FeedGoster();
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            KartlariTemizle();
            _count.Text = "";
            MesajGoster("Videolar yüklenemedi", ex.Message, "Yeniden dene", async () => await FeedYukleAsync());
        }
    }

    /// <summary>Lists only concerts that have a video, so no filter choice leads to an empty page.</summary>
    private void KonserSuzgeciniDoldur()
    {
        var selected = SeciliKonserId();
        var options = _videos.Where(video => video.ConcertId is not null)
            .GroupBy(video => video.ConcertId!.Value)
            .Select(items => (Id: items.Key, Name: $"{items.First().Artist} · {items.First().ConcertName}"))
            .OrderBy(item => item.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true)).ToList();
        _filtersUpdating = true;
        try
        {
            _filterConcertIds = options.Select(item => item.Id).ToList();
            _concertFilter.Properties.Items.Clear();
            _concertFilter.Properties.Items.Add("Tüm konserler");
            _concertFilter.Properties.Items.AddRange(options.Select(item => item.Name).ToArray());
            _concertFilter.SelectedIndex = selected is int id ? _filterConcertIds.IndexOf(id) + 1 : 0;
        }
        finally { _filtersUpdating = false; }
    }

    private int? SeciliKonserId() =>
        _concertFilter.SelectedIndex > 0 && _concertFilter.SelectedIndex <= _filterConcertIds.Count ? _filterConcertIds[_concertFilter.SelectedIndex - 1] : null;

    private void FeedGoster()
    {
        if (_filtersUpdating || IsDisposed) return;
        // A like or comment rebuilds the grid: stay at the same scroll position.
        var scroll = -_feed.AutoScrollPosition.Y;
        var shown = VideoAkisi.Suz(_videos, _search.Text, SeciliKonserId(), (VideoSiralamasi)Math.Max(0, _sort.SelectedIndex));
        _count.Text = _videos.Count == 0 ? "" : shown.Count > EnCokKart ? $"İlk {EnCokKart} / {shown.Count} video" : $"{shown.Count} video";
        _feed.SuspendLayout();
        try
        {
            KartlariTemizle();
            if (_videos.Count == 0)
                MesajGoster("Henüz video yok", "İlk paylaşan sen ol: konser videonu yükle, incelemeden sonra burada görünsün.", "Video paylaş", async () => await VideoPaylasAsync());
            else if (shown.Count == 0)
                MesajGoster("Aramana uyan video yok", "Başka bir kelime dene ya da süzgeçleri temizle.", "Süzgeçleri temizle", SuzgeciTemizle);
            foreach (var video in shown.Take(EnCokKart))
            {
                var card = KartOlustur(video);
                _cards.Add(card);
                _feed.Controls.Add(card);
                UiTheme.Apply(card);
            }
        }
        finally { _feed.ResumeLayout(); }
        KartlariYerlestir();
        _feed.AutoScrollPosition = new Point(0, scroll);
    }

    private void SuzgeciTemizle()
    {
        _filtersUpdating = true;
        _search.Text = "";
        _concertFilter.SelectedIndex = 0;
        _filtersUpdating = false;
        FeedGoster();
    }

    private void KartlariTemizle()
    {
        foreach (var card in _cards) card.Dispose();
        _cards.Clear();
        _message?.Dispose();
        _message = null;
    }

    /// <summary>Empty, no-match and error state: one card with the next step on it.</summary>
    private void MesajGoster(string title, string text, string action, Action run)
    {
        var button = SayfaDuzeni.Ikincil(new SimpleButton { Text = action, Width = 192 });
        button.Click += (_, _) => run();
        _message = new GlassCardPanel { UseAccentFrame = false };
        new DikeyYigin(_message)
            .Ekle(SayfaDuzeni.Baslik(title, SayfaDuzeni.BolumBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama(text), SayfaDuzeni.Bosluk1)
            .Ekle(SayfaDuzeni.AracCubugu([button], [], bottomGap: 0), SayfaDuzeni.Bosluk2, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        _feed.Controls.Add(_message);
        UiTheme.Apply(_message);
        KartlariYerlestir();
    }

    private void KartlariYerlestir()
    {
        if (_layoutRunning || _feed.ClientSize.Width <= 0) return;
        _layoutRunning = true;
        try
        {
            int S(int value) => SayfaDuzeni.Olcekle(_feed, value);
            int left = S(SayfaDuzeni.SayfaKenari), gap = S(SayfaDuzeni.Bosluk3);
            // Always leave room for the scrollbar inside the right margin, so its
            // appearance never changes the column width.
            var width = Math.Max(S(240), _feed.Width - 2 * left);
            var origin = _feed.AutoScrollPosition;
            var y = gap;
            if (_message is not null)
            {
                _message.SetBounds(left + origin.X, y + origin.Y, width, _message.Height);
                y = _message.Bottom - origin.Y + gap;
            }
            var columns = VideoAkisi.SutunSayisi(width, gap, S(280));
            var cardWidth = (width - gap * (columns - 1)) / columns;
            for (var index = 0; index < _cards.Count; index++)
            {
                var card = _cards[index];
                var column = index % columns;
                card.SetBounds(left + column * (cardWidth + gap) + origin.X, y + origin.Y, cardWidth, KartYuksekligi(cardWidth));
                if (column == columns - 1 || index == _cards.Count - 1) y += card.Height + gap;
            }
            // Keeps a bottom margin under the last row while scrolling.
            if (_spacer.Parent is null) _feed.Controls.Add(_spacer);
            _spacer.SetBounds(left + origin.X, y + origin.Y, 1, S(SayfaDuzeni.Bosluk1));
        }
        finally { _layoutRunning = false; }
    }

    private int KartYuksekligi(int width) => AfisYuksekligi(width) + SayfaDuzeni.Olcekle(_feed, 16 + 20 + 4 + 56 + 4 + 20 + 16 + 40 + 16);
    private static int AfisYuksekligi(int width) => width * 9 / 16;

    private GlassCardPanel KartOlustur(CommunityVideo video)
    {
        var card = new GlassCardPanel { UseAccentFrame = false };
        var poster = new VideoAfisi(video.Id, video.Artist) { AccessibleName = $"{video.Title} videosunu izle" };
        var concert = SayfaDuzeni.UstEtiket(string.IsNullOrWhiteSpace(video.ConcertName) ? "Topluluk" : video.ConcertName);
        var title = SayfaDuzeni.Baslik(video.Title, SayfaDuzeni.BolumBasligiYazisi);
        title.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        title.ToolTip = video.Title;
        var date = SayfaDuzeni.Not(video.UploadedAtUtc.ToLocalTime().ToString("d MMMM yyyy", new System.Globalization.CultureInfo("tr-TR")));
        var play = SayfaDuzeni.Ikincil(new SimpleButton { Text = "İzle" });
        UiTheme.SetSvgIcon(play, "svgimages/xaf/action_debug_start.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var like = new SimpleButton { Text = $"{video.Likes}", ToolTip = video.LikedByMe ? "Beğenmekten vazgeç" : "Beğen" };
        like.AccessibleName = $"{like.ToolTip}, {video.Likes} beğeni";
        // Red marks a video this member already liked.
        if (video.LikedByMe) SayfaDuzeni.Birincil(like); else SayfaDuzeni.Ikincil(like);
        UiTheme.SetSvgIcon(like, "svgimages/icon%20builder/shopping_favorites.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var comments = SayfaDuzeni.Ikincil(new SimpleButton { Text = $"{video.Comments}", ToolTip = "Yorumları aç", AccessibleName = $"Yorumları aç, {video.Comments} yorum" });
        UiTheme.SetSvgIcon(comments, "svgimages/icon%20builder/actions_comment.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var canReport = _session is { IsExpired: false };
        var report = SayfaDuzeni.Ikincil(new SimpleButton { Text = "", ToolTip = "Şikayet et", AccessibleName = "Şikayet et", Visible = canReport });
        UiTheme.SetSvgIcon(report, "svgimages/icon%20builder/actions_flag.svg", new Size(16, 16));
        poster.Click += async (_, _) => await VideoAc(video);
        play.Click += async (_, _) => await VideoAc(video);
        like.Click += async (_, _) => await BegeniDegistirAsync(video);
        comments.Click += async (_, _) => await YorumlariAcAsync(video);
        report.Click += async (_, _) => await VideoBildirAsync(video);
        card.Controls.AddRange([poster, concert, title, date, play, like, comments, report]);

        void Layout()
        {
            int S(int value) => SayfaDuzeni.Olcekle(card, value);
            var frame = Math.Max(1, S(1)) + 1;
            var posterHeight = AfisYuksekligi(card.Width);
            poster.SetBounds(frame, frame, Math.Max(1, card.Width - 2 * frame), Math.Max(1, posterHeight - frame));
            int left = S(16), width = Math.Max(1, card.Width - 2 * S(16)), gap = S(8), height = S(40);
            concert.SetBounds(left, posterHeight + S(16), width, S(20));
            title.SetBounds(left, concert.Bottom + S(4), width, S(56));
            date.SetBounds(left, title.Bottom + S(4), width, S(20));
            var y = date.Bottom + S(16);
            var x = left + width;
            if (canReport) { x -= height; report.SetBounds(x, y, height, height); x -= gap; }
            x -= S(64); comments.SetBounds(x, y, S(64), height); x -= gap;
            x -= S(64); like.SetBounds(x, y, S(64), height); x -= gap;
            play.SetBounds(left, y, Math.Max(1, x - left), height);
        }
        card.Resize += (_, _) => Layout();
        Layout();
        return card;
    }

    private async Task VideoPaylasAsync()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        using var dialog = new VideoPaylasDialog(_session, _concerts);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Sonuc is not { } result) return;
        KonserMesajKutusu.Show($"{result.Title} alındı. İnceleme bitince bu sayfada yayınlanacak.", "Video alındı");
        await FeedYukleAsync();
    }

    private void AsistaniAc()
    {
        if (_session is null || _session.IsExpired) { LoginGerekli(); return; }
        using var dialog = new KonserAsistaniDialog(_session);
        dialog.ShowDialog(this);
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
            using var dialog = new VideoYorumlariDialog(video.Title, comments, _session is { IsExpired: false });
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (dialog.GirisIstendi) { NavigateToPage?.Invoke(new FrmUyeGirisi(videolaraDon: true)); return; }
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
        KonserMesajKutusu.Show("Beğeni, yorum, video paylaşımı, konser asistanı ve grup başvurusu için üye girişi gerekli.", "Üye girişi gerekli");
        NavigateToPage?.Invoke(new FrmUyeGirisi(videolaraDon: true));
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
    private readonly bool _signedIn;
    public string NewComment => _newComment.Text?.Trim() ?? "";
    /// <summary>A signed-out reader pressed "Giriş yap".</summary>
    public bool GirisIstendi => !_signedIn && DialogResult == DialogResult.OK;

    public VideoYorumlariDialog(string title, IReadOnlyList<CommunityComment> comments, bool signedIn)
    {
        _signedIn = signedIn;
        var list = new MemoEdit { ReadOnly = true };
        list.Text = comments.Count == 0 ? "Henüz yorum yok. İlk yorumu sen yaz!" : string.Join(Environment.NewLine + Environment.NewLine,
            comments.Select(comment => $"{comment.Author} · {comment.CreatedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}{Environment.NewLine}{comment.Content}"));
        _newComment.Enabled = signedIn;
        _newComment.Properties.MaxLength = 500;
        _newComment.Properties.NullValuePrompt = signedIn ? "Yorumunu yaz" : "Yorum için giriş yap";
        _newComment.Properties.NullValuePromptShowForEmptyValue = true;
        var close = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Kapat", Width = 112, DialogResult = DialogResult.Cancel });
        var save = SayfaDuzeni.Birincil(new SimpleButton { Text = signedIn ? "Yorum gönder" : "Giriş yap", Width = 160, DialogResult = DialogResult.OK });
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
        if (_signedIn && DialogResult == DialogResult.OK && string.IsNullOrWhiteSpace(NewComment)) DialogResult = DialogResult.Cancel;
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
