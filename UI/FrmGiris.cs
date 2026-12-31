using DevExpress.XtraEditors;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;
using KonserSetlist.Entities;

namespace KonserSetlist.UI;

public partial class FrmGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly List<Control> _history = [];
    private int _historyIndex;
    private AdminOturumu? _adminSession;
    private MemberSession? _memberSession;
    private bool _grupPaneliAciliyor;
    private HomeScrollWheelFilter? _homeScrollWheelFilter;

    public FrmGiris(DbContextOptions<KonserDbContext> options)
    {
        _options = options;
        InitializeComponent();
        Icon = new Icon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "brand-emblem.ico"));
        UiTheme.Apply(this);
        homeScrollBar.ValueChanged += value => homeLayout.Top = -value;
        _homeScrollWheelFilter = new HomeScrollWheelFilter(homePage, delta => homeScrollBar.ScrollBy(delta));
        Application.AddMessageFilter(_homeScrollWheelFilter);
        FormClosed += (_, _) => Application.RemoveMessageFilter(_homeScrollWheelFilter);
        brandLogo.Click += (_, _) => AnaSayfayaDon();
        _history.Add(homePage);
        seyirciBtn.Click += (_, _) => NavigateToPage(new FrmSeyirciGiris(_options));
        sanatciBtn.Click += (_, _) =>
        {
            if (AktifUyeOturumu()?.SanatciAdi is not null) GrupPaneliniAc();
            else if (AcikSanatciPaneli() is { } panel) SayfayiGoster(panel);
            else NavigateToPage(new FrmSanatciGiris(_options));
        };
        backBtn.Click += (_, _) => GoBack();
        forwardBtn.Click += (_, _) => GoForward();
        adminBtn.Click += (_, _) =>
        {
            if (_adminSession is { GecerliMi: true } session)
                NavigateToPage(new FrmAdminPaneli(session, _options));
            else
                SetAdminSession(null);
        };
        memberBtn.Click += (_, _) => NavigateToPage(AktifUyeOturumu() is { } session ? new FrmUyeProfili(session) : new FrmUyeGirisi());
        asistanBtn.Click += (_, _) => AsistaniAc();
        themeBtn.Click += (_, _) =>
        {
            UiTheme.ToggleMode();
            TemaButonunuGuncelle();
        };
        UiTheme.ModeChanged += TemaButonunuGuncelle;
        FormClosed += (_, _) => UiTheme.ModeChanged -= TemaButonunuGuncelle;
        TemaButonunuGuncelle();
        if (homeLayout.Controls.Find("upcomingConcerts", false).FirstOrDefault() is PanelControl upcomingPanel)
            upcomingPanel.Resize += (_, _) => UpcomingKartlariniYerlestir(upcomingPanel);
        Load += (_, _) =>
        {
            AktifKonserleriYukle();
            YaklasanKonserleriYukle();
        };
        UpdateNavigationButtons();
    }

    private void AktifKonserleriYukle()
    {
        try
        {
            using var db = new KonserDbContext(_options);
            var now = DateTime.UtcNow;
            var concerts = db.Konserler
                .AsNoTracking()
                .Include(concert => concert.Sanatci)
                .Where(concert => concert.KonserTarihi.Date >= DateTime.Today)
                .ToList()
                .Where(concert => OylamaZamanPenceresi.MesajGetir(concert, now) is null)
                .OrderBy(concert => concert.KonserTarihi)
                .ToList();

            AcikKonserKartlariniGoster(concerts);
        }
        catch (Exception ex)
        {
            liveConcertSummary.Text = "Konserler şu anda yüklenemedi";
            BosKonserBilgisiGoster("Biletinle giriş yaparak konser listesini yeniden deneyebilirsin.");
            System.Diagnostics.Trace.TraceError($"Ana sayfa konser listesi yüklenemedi: {ex}");
        }
    }

    private void AcikKonserKartlariniGoster(IReadOnlyList<Konser> concerts)
    {
        liveConcertSummary.Text = $"OYLAMASI AÇIK · {concerts.Count} KONSER";
        liveConcerts.SuspendLayout();
        liveConcerts.Controls.Clear();
        if (concerts.Count == 0)
        {
            BosKonserBilgisiGoster("Şu an oylaması açık konser yok.");
            liveConcerts.ResumeLayout();
            return;
        }

        var index = 0;
        foreach (var concert in concerts.Take(3))
        {
            var tile = new PanelControl
            {
                Location = new Point(0, index * 44),
                Size = new Size(liveConcerts.ClientSize.Width, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple,
                Appearance = { BackColor = UiTheme.PaperSurface, BorderColor = UiTheme.Hairline }
            };
            tile.Appearance.Options.UseBackColor = true;
            tile.Appearance.Options.UseBorderColor = true;

            var accent = new PanelControl
            {
                Dock = DockStyle.Left,
                Width = 4,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
                Appearance = { BackColor = Color.FromArgb(224, 45, 32) }
            };
            accent.Appearance.Options.UseBackColor = true;
            var name = new LabelControl
            {
                Text = $"{concert.Sanatci?.Ad ?? "Sanatçı"}",
                Location = new Point(16, 2),
                Size = new Size(tile.Width - 24, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeMode = LabelAutoSizeMode.None,
                Appearance = { Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
            };
            name.Appearance.Options.UseFont = true;
            name.Appearance.Options.UseForeColor = true;
            var details = new LabelControl
            {
                Text = $"{concert.Mekan}  ·  {concert.KonserTarihi:dd.MM.yyyy}",
                Location = new Point(16, 20),
                Size = new Size(tile.Width - 24, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSizeMode = LabelAutoSizeMode.None,
                Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(104, 104, 104) }
            };
            details.Appearance.Options.UseFont = true;
            details.Appearance.Options.UseForeColor = true;
            tile.Controls.AddRange([accent, name, details]);
            liveConcerts.Controls.Add(tile);
            UiTheme.Apply(tile);
            index++;
        }

        liveConcerts.ResumeLayout();
    }

    private void BosKonserBilgisiGoster(string message)
    {
        liveConcerts.Controls.Clear();
        var empty = new LabelControl
        {
            Text = message,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(104, 104, 104) }
        };
        empty.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        empty.Appearance.Options.UseTextOptions = true;
        empty.Appearance.Options.UseFont = true;
        empty.Appearance.Options.UseForeColor = true;
        liveConcerts.Controls.Add(empty);
        UiTheme.Apply(empty);
    }

    private void YaklasanKonserleriYukle()
    {
        var panel = homeLayout.Controls.Find("upcomingConcerts", false).OfType<PanelControl>().FirstOrDefault();
        if (panel is null) return;
        panel.Controls.Clear();
        List<Konser> concerts;
        try
        {
            using var db = new KonserDbContext(_options);
            concerts = db.Konserler.AsNoTracking().Include(item => item.Sanatci)
                .Where(item => item.KonserTarihi.Date >= DateTime.Today)
                .OrderBy(item => item.KonserTarihi).Take(3).ToList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"Yaklaşan konserler yüklenemedi: {ex}");
            concerts = [];
        }

        if (concerts.Count == 0)
        {
            var empty = new LabelControl { Text = "Yaklaşan konser yok.", Dock = DockStyle.Fill };
            panel.Controls.Add(empty);
            UiTheme.Apply(empty);
            return;
        }

        for (var index = 0; index < concerts.Count; index++)
        {
            var concert = concerts[index];
            var tile = new SimpleButton
            {
                Tag = concert.Id,
                Text = $"{concert.KonserTarihi:dd.MM.yyyy}   ·   {concert.Sanatci?.Ad ?? "Sanatçı"}\n{concert.Mekan}",
                Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
            };
            tile.Appearance.Options.UseFont = true;
            tile.Appearance.Options.UseBackColor = true;
            tile.Appearance.Options.UseForeColor = true;
            tile.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            tile.Appearance.Options.UseTextOptions = true;
            tile.Click += (_, _) => NavigateToPage(new FrmSeyirciGiris(_options, (int)tile.Tag));
            panel.Controls.Add(tile);
            // Tiles are created after the form theme pass; style them so they
            // match the active light/dark palette instead of the raw skin.
            UiTheme.Apply(tile);
        }
        UpcomingKartlariniYerlestir(panel);
    }

    private static void UpcomingKartlariniYerlestir(PanelControl panel)
    {
        var tiles = panel.Controls.OfType<SimpleButton>().ToList();
        if (tiles.Count == 0) return;
        // Narrow windows stack the tiles instead of pushing the third one off-screen.
        var threeColumns = panel.ClientSize.Width >= 3 * 240 + 32;
        var width = threeColumns ? (panel.ClientSize.Width - 32) / 3 : panel.ClientSize.Width;
        var tileHeight = threeColumns ? 88 : 64;
        for (var index = 0; index < tiles.Count; index++)
        {
            tiles[index].Location = threeColumns ? new Point(index * (width + 16), 0) : new Point(0, index * (tileHeight + 8));
            tiles[index].Size = new Size(width, tileHeight);
        }
    }

    private void NavigateToPage(XtraForm page)
    {
        // Başka bir hesapla girilince önceki admin oturumu açık kalmamalı.
        if (page is FrmSanatciPaneli or FrmSeyirciOylama) OncekiAdminOturumunuBitir();
        if (_historyIndex < _history.Count - 1)
        {
            foreach (var oldPage in _history.Skip(_historyIndex + 1))
            {
                contentHost.Controls.Remove(oldPage);
                oldPage.Dispose();
            }
            _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
        }

        SetPageNavigation(page);
        _history.Add(page);
        _historyIndex = _history.Count - 1;
        ShowCurrentPage();
    }

    private void AnaSayfayaDon()
    {
        foreach (var page in _history.Skip(1).ToList())
        {
            contentHost.Controls.Remove(page);
            page.Dispose();
        }
        if (_history.Count > 1) _history.RemoveRange(1, _history.Count - 1);
        _historyIndex = 0;
        ShowCurrentPage();
    }

    private void SetPageNavigation(XtraForm page)
    {
        switch (page)
        {
            case FrmSanatciGiris artistLogin:
                artistLogin.NavigateToPage = NavigateToPage;
                artistLogin.BackRequested = GoBack;
                break;
            case FrmSeyirciGiris spectatorLogin:
                spectatorLogin.NavigateToPage = NavigateToPage;
                spectatorLogin.BackRequested = GoBack;
                break;
            case FrmSanatciPaneli artistPanel:
                artistPanel.BackRequested = GoBack;
                break;
            case FrmAdminGiris adminLogin:
                adminLogin.NavigateToPage = NavigateToPage;
                adminLogin.BackRequested = GoBack;
                break;
            case FrmAdminPaneli adminPanel:
                adminPanel.BackRequested = AdminOturumunuKapat;
                adminPanel.NavigateToPage = NavigateToPage;
                break;
            case FrmAdminHesapYonetimi adminAccounts:
                adminAccounts.BackRequested = GoBack;
                break;
            case FrmAdminAiInceleme adminAiReview:
                adminAiReview.BackRequested = GoBack;
                break;
            case FrmSeyirciOylama votingPage:
                votingPage.BackRequested = GoBack;
                break;
            case FrmUyeGirisi memberLogin:
                memberLogin.NavigateToPage = NavigateToPage;
                memberLogin.BackRequested = GoBack;
                memberLogin.AdminAuthenticated = AdminGirisiniTamamla;
                memberLogin.MemberAuthenticated = UyeGirisiniTamamla;
                break;
            case FrmUyeProfili memberProfile:
                memberProfile.BackRequested = GoBack;
                memberProfile.CikisIstendi = UyeOturumunuKapat;
                memberProfile.GrupPaneliIstendi = GrupPaneliniAc;
                break;
        }
    }

    private void TemaButonunuGuncelle()
    {
        // Show the mode you switch *to*: a moon in light mode, a sun in dark mode.
        var dark = UiTheme.IsDarkMode;
        UiTheme.SetSvgIcon(themeBtn, dark ? "svgimages/icon%20builder/weather_sunny.svg" : "svgimages/icon%20builder/weather_moon.svg", new Size(20, 20));
        UiTheme.Apply(themeBtn);
        themeBtn.ToolTip = dark ? "Açık temaya geç" : "Koyu temaya geç";
        themeBtn.AccessibleDescription = themeBtn.ToolTip;
        LogoyuTemayaUyarla(dark);
    }

    private Image? _logoLight;
    private Image? _logoDark;

    /// <summary>
    /// The wordmark is white lettering on a red plate. In dark mode the lettering
    /// turns black so the red plate reads as the brand mark on the anthracite bar.
    /// </summary>
    private void LogoyuTemayaUyarla(bool dark)
    {
        _logoLight ??= brandLogo.Image;
        if (_logoLight is null) return;
        _logoDark ??= SiyahYaziliLogo(_logoLight);
        brandLogo.Image = dark ? _logoDark : _logoLight;
    }

    private static Bitmap SiyahYaziliLogo(Image source)
    {
        var bitmap = new Bitmap(source);
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * data.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (var i = 0; i < bytes.Length; i += 4)
            {
                // BGRA. The red plate has low green; white lettering (and its
                // anti-aliased edge) has high green. Fade lettering toward black.
                var green = bytes[i + 1];
                var t = Math.Clamp((green - 40) / 200f, 0f, 1f);
                if (t <= 0f) continue;
                var keep = 1 - t;
                bytes[i] = (byte)(30 * keep);
                bytes[i + 1] = (byte)(26 * keep);
                bytes[i + 2] = (byte)(210 * keep);
            }
            System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
        return bitmap;
    }

    private void PositionHeaderActions()
    {
        var header = memberBtn.Parent;
        if (header is null) return;
        var right = header.ClientSize.Width - 24;
        memberBtn.Left = right - memberBtn.Width;
        right = memberBtn.Left - 8;
        if (themeBtn is not null)
        {
            themeBtn.Left = right - themeBtn.Width;
            themeBtn.Top = memberBtn.Top;
            right = themeBtn.Left - 8;
        }
        if (adminBtn.Visible)
            adminBtn.Left = right - adminBtn.Width;
    }

    private void AdminGirisiniTamamla(AdminOturumu session)
    {
        // Aynı anda tek hesap açık kalır: admin girişi üye oturumunu bitirir.
        UyeSayfalariniKaldir();
        OturumuBirak();
        SetAdminSession(session);
        NavigateToPage(new FrmAdminPaneli(session, _options));
    }

    private void UyeGirisiniTamamla(MemberSession session, bool asistaniAc)
    {
        OncekiAdminOturumunuBitir();
        SetMemberSession(session);
        // Oy verme ve grup paneli ana sayfada durduğu için girişten sonra oraya dönülür.
        AnaSayfayaDon();
        // Pencere giriş işleminin içinden değil, giriş sayfası kapandıktan sonra açılır.
        if (asistaniAc) BeginInvoke(AsistaniAc);
    }

    private void AdminOturumunuKapat()
    {
        SetAdminSession(null);
        AnaSayfayaDon();
    }

    private void AsistaniAc()
    {
        if (AktifUyeOturumu() is not { } session)
        {
            NavigateToPage(new FrmUyeGirisi(asistanIcin: true));
            return;
        }
        using var dialog = new KonserAsistaniDialog(session);
        dialog.ShowDialog(this);
    }

    /// <summary>E-posta ve şifreyle ayrıca giriş yapmış sanatçının hâlâ açık olan paneli.</summary>
    private FrmSanatciPaneli? AcikSanatciPaneli() => _history.OfType<FrmSanatciPaneli>().LastOrDefault();

    private void SayfayiGoster(Control page)
    {
        _historyIndex = _history.IndexOf(page);
        ShowCurrentPage();
    }

    private MemberSession? AktifUyeOturumu()
    {
        if (_memberSession is { IsExpired: true }) SetMemberSession(null);
        return _memberSession;
    }

    private void SetMemberSession(MemberSession? session)
    {
        _memberSession = session is { IsExpired: false } ? session : null;
        GirisButonunuGuncelle();
    }

    private void GirisButonunuGuncelle()
    {
        // Hangi hesapla girilirse girilsin, oturum açıkken hiçbir düğmede "giriş" yazmaz.
        var girisYapildi = _memberSession is not null || _adminSession is { GecerliMi: true } || AcikSanatciPaneli() is not null;
        memberBtn.Text = _memberSession is not null ? "Hesabım" : girisYapildi ? "Hesap değiştir" : "Giriş";
        memberBtn.Width = SayfaDuzeni.Olcekle(this, memberBtn.Text.Length > 8 ? 136 : 88);
        sanatciBtn.Text = _memberSession?.SanatciAdi is { } groupName
            ? $"Grubum: {(groupName.Length > 32 ? groupName[..31] + "…" : groupName)}"
            : AcikSanatciPaneli() is not null ? "Sanatçı paneli" : girisYapildi ? "Sanatçı hesabına geç" : "Sanatçı girişi";
        PositionHeaderActions();
    }

    private async void GrupPaneliniAc()
    {
        if (_grupPaneliAciliyor) return;
        if (AktifUyeOturumu() is not { } session)
        {
            NavigateToPage(new FrmUyeGirisi());
            return;
        }
        _grupPaneliAciliyor = true;
        try
        {
            var artistSession = await CommunityApiClient.GrupOturumuAcAsync(session);
            // Bu sırada çıkış yapıldıysa ya da pencere kapandıysa panel açılmaz.
            if (IsDisposed || !ReferenceEquals(_memberSession, session)) return;
            // İlk giriş şifresi hâlâ değişmediyse bu adımı sanatçı girişi yürütür.
            NavigateToPage(artistSession.MustChangePasswordAtFirstLogin
                ? new FrmSanatciGiris(_options, artistSession.ArtistId)
                : new FrmSanatciPaneli(_options, artistSession.ArtistId, artistSession));
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Grup paneli açılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _grupPaneliAciliyor = false; }
    }

    private void UyeOturumunuKapat()
    {
        OturumuBirak();
        AnaSayfayaDon();
    }

    private void OturumuBirak()
    {
        if (_memberSession is not { } session) return;
        SetMemberSession(null);
        if (!session.IsExpired) _ = SunucudakiUyeOturumunuKapatAsync(session);
    }

    private static async Task SunucudakiUyeOturumunuKapatAsync(MemberSession session)
    {
        try
        {
            await CommunityApiClient.LogoutAsync(session);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Üye oturumu sunucuda kapatılamadı: {ex.Message}");
        }
    }

    private void UyeSayfalariniKaldir() => GecmistenKaldir(page => page is FrmUyeProfili);

    private void OncekiAdminOturumunuBitir()
    {
        // Geri/ileri düğmeleri de admin sayfalarını yeniden açmasın.
        GecmistenKaldir(page => page is FrmAdminPaneli or FrmAdminHesapYonetimi or FrmAdminAiInceleme);
        if (_adminSession is not { } session) return;
        SetAdminSession(null);
        _ = SunucudakiAdminOturumunuKapatAsync(session);
    }

    private void GecmistenKaldir(Func<Control, bool> kaldirilacak)
    {
        for (var index = _history.Count - 1; index > 0; index--)
        {
            var page = _history[index];
            if (!kaldirilacak(page)) continue;
            _history.RemoveAt(index);
            if (index <= _historyIndex) _historyIndex--;
            contentHost.Controls.Remove(page);
            page.Dispose();
        }
    }

    private static async Task SunucudakiAdminOturumunuKapatAsync(AdminOturumu session)
    {
        try
        {
            await BackendApiClient.YoneticiOturumunuKapatAsync(session);
        }
        catch (Exception ex)
        {
            // Ekrandaki oturum kapandı; sunucudaki kayıt kendi süresi dolunca biter.
            System.Diagnostics.Trace.TraceWarning($"Admin oturumu sunucuda kapatılamadı: {ex.Message}");
        }
    }

    private void SetAdminSession(AdminOturumu? session)
    {
        _adminSession = session;
        adminBtn.Visible = session is { GecerliMi: true };
        GirisButonunuGuncelle();
    }

    private void GoBack()
    {
        if (_historyIndex <= 0) return;
        _historyIndex--;
        ShowCurrentPage();
    }

    private void GoForward()
    {
        if (_historyIndex >= _history.Count - 1) return;
        _historyIndex++;
        ShowCurrentPage();
    }

    private void ShowCurrentPage()
    {
        foreach (Control page in contentHost.Controls)
        {
            if (page is XtraForm form) form.Hide();
            else page.Visible = false;
        }

        var current = _history[_historyIndex];
        if (current is XtraForm childForm)
        {
            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            childForm.ShowInTaskbar = false;
        }
        if (!contentHost.Controls.Contains(current)) contentHost.Controls.Add(current);
        current.Dock = DockStyle.Fill;

        if (current is XtraForm child)
        {
            child.Show();
        }
        else
        {
            current.Visible = true;
        }

        current.BringToFront();
        homeScrollBar.Visible = ReferenceEquals(current, homePage) && homeScrollBar.Maximum > 0;
        UpdateNavigationButtons();
        GirisButonunuGuncelle();
    }

    private sealed class HomeScrollWheelFilter(Control home, Action<int> scroll) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message message)
        {
            if (message.Msg != 0x020A) return false;
            var source = Control.FromHandle(message.HWnd);
            while (source is not null && !ReferenceEquals(source, home)) source = source.Parent;
            if (source is null) return false;
            var delta = unchecked((short)((long)message.WParam >> 16));
            if (delta == 0) return false;
            scroll(-Math.Sign(delta) * 64);
            return true;
        }
    }

    private void UpdateNavigationButtons()
    {
        backBtn.Enabled = _historyIndex > 0;
        forwardBtn.Enabled = _historyIndex < _history.Count - 1;
    }
}

internal sealed class YedekSifreDialog : XtraForm
{
    private readonly TextEdit _password = new SifreAlani();
    private readonly TextEdit _confirmation = new SifreAlani();
    public string Password => _password.Text;

    public YedekSifreDialog()
    {
        _password.Properties.NullValuePrompt = "En az 12 karakter";
        _password.Properties.NullValuePromptShowForEmptyValue = true;
        _confirmation.Properties.NullValuePrompt = "Parolayı tekrar yazın";
        _confirmation.Properties.NullValuePromptShowForEmptyValue = true;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var accept = SayfaDuzeni.Birincil(new SimpleButton { Text = "Devam et", Width = 128 });
        // Same small-dialog layout as the community dialogs: card, labelled
        // fields, 24px gap, then the action row with its own bottom margin.
        KucukDialog.Kur(this, "Yedek parolası oluştur", 520)
            .Ekle(SayfaDuzeni.Baslik("Yedeği koruyacak parola", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("En az 12 karakter kullanın. Bu parola yedek dosyasında saklanmaz."), SayfaDuzeni.Bosluk1)
            .Alan("Yedek parolası", _password)
            .Alan("Parola tekrarı", _confirmation)
            .Ekle(KucukDialog.Eylemler(cancel, accept), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        ShowInTaskbar = false;
        accept.Click += (_, _) =>
        {
            if (_password.Text.Length < 12)
            {
                KonserMesajKutusu.Show("Yedek parolası en az 12 karakter olmalıdır.", "Parola çok kısa");
                _password.Focus();
                return;
            }
            if (!string.Equals(_password.Text, _confirmation.Text, StringComparison.Ordinal))
            {
                KonserMesajKutusu.Show("Yazdığınız parolalar aynı değil.", "Parola eşleşmedi");
                _confirmation.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        AcceptButton = accept;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }
}
