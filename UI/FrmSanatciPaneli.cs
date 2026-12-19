using System.IO; using Microsoft.EntityFrameworkCore; using DevExpress.XtraEditors; using DevExpress.XtraGrid; using DevExpress.XtraGrid.Views.Grid; using DevExpress.XtraTab; using KonserSetlist.Business; using KonserSetlist.DataAccess; using KonserSetlist.Entities; using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
namespace KonserSetlist.UI;
public partial class FrmSanatciPaneli : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int _sanatciId;
    private readonly ArtistApiSession? _artistApiSession;
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 5000 };
    private bool _settingControls;
    private bool _limitDirty;
    private bool _scheduleDirty;
    private bool _aiRequestRunning;
    private bool _setlistFinalized;
    private int? _loadedConcertId;
    private List<SetlistGridRow> _latestSetlistRows = [];
    private sealed record SetlistGridRow(int Id, string Ad, string Tur, string Tip, string Sure, int Oy, int GecmisOy, int? SetlistSirasi, bool Dahil, bool CalindiMi);
    private sealed record StageSongRow(int SarkiId, bool CalindiMi, string Ad);
    private GridControl RepertuvarGrid => repertuvarGrid;
    private GridView RepertuvarView => repertuvarView;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    public FrmSanatciPaneli(DbContextOptions<KonserDbContext> options, int sanatciId, ArtistApiSession? artistApiSession = null)
    {
        _options = options;
        _sanatciId = sanatciId;
        _artistApiSession = artistApiSession;
        InitializeComponent();
        UiTheme.Apply(this);

        _refreshTimer.Tick += (_, _) =>
        {
            if (!IsDisposed && Visible && WindowState != FormWindowState.Minimized &&
                tabs.SelectedTabPageIndex == 0 && !_limitDirty && !_scheduleDirty && !_aiRequestRunning)
                Yenile(sessiz: true);
        };
        Shown += (_, _) => _refreshTimer.Start();
        FormClosed += (_, _) =>
        {
            _refreshTimer.Stop();
            _refreshTimer.Dispose();
        };

        Load += (_, _) =>
        {
            try
            {
                SanatciAdiniGoster();
                KonserSecenekleriniYukle();
                Yenile();
            }
            catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Yükleme hatası"); }
        };

        konserSec.EditValueChanged += (_, _) => KonserSecimiDegisti();
        biletKonserSec.EditValueChanged += (_, _) => BiletKonserSecimiDegisti();
        biletGecmisYenile.Click += (_, _) => BiletIslemGecmisiniYukle();
        tabs.SelectedPageChanged += (_, _) =>
        {
            if (tabs.SelectedTabPage.Text == "Bilet işlem geçmişi") BiletIslemGecmisiniYukle();
        };
        limit.EditValueChanged += (_, _) =>
        {
            if (_settingControls || _loadedConcertId is null) return;
            _limitDirty = true;
            limitKaydet.Enabled = true;
            limitVazgec.Enabled = true;
        };
        limitKaydet.Click += (_, _) => LimitKaydet();
        limitVazgec.Click += (_, _) => LimitVazgec();
        oylamaBaslangicDuzenle.EditValueChanged += (_, _) => OylamaSaatleriDegisti();
        oylamaBitisDuzenle.EditValueChanged += (_, _) => OylamaSaatleriDegisti();
        oylamaSaatleriKaydet.Click += async (_, _) => await OylamaSaatleriKaydetAsync();
        oylamaSaatleriVazgec.Click += (_, _) => OylamaSaatleriVazgec();
        esitOylarinTamaminiDahilEt.CheckedChanged += (_, _) => EsitOyTercihiDegisti();
        oylamaAcik.CheckedChanged += (_, _) => OylamaAcikligiDegisti();
        setlistKesinlestir.Click += async (_, _) => await SetlistKesinlestirAsync();
        oylamaQrGoster.Click += (_, _) => OylamaQrGoster();
        sarkiCalindiIsaretle.Click += async (_, _) => await SarkiCalindiDurumunuDegistirAsync();
        view.FocusedRowChanged += (_, _) => SeciliSarkiCalindiDugmesiniGuncelle();
        view.CellValueChanged += (_, e) =>
        {
            if (_settingControls || e.Column.FieldName != nameof(SetlistGridRow.Dahil) || _loadedConcertId is null) return;
            SarkiDahilTercihiniKaydet();
        };
        yenile.Click += (_, _) =>
        {
            if (_limitDirty || _scheduleDirty)
            {
                XtraMessageBox.Show("Kaydedilmemiş konser ayarı var. Yenilemeden önce değişikliği kaydedin veya geri alın.", "Kaydedilmemiş değişiklik");
                return;
            }
            Yenile();
        };
        optimize.Click += async (_, _) => await OptimizeAsync();
        setlistAjani.Click += async (_, _) => await SetlistAjaniCalistirAsync();
        ekle.Click += (_, _) => SarkiEkle();
        duzenle.Click += (_, _) => SarkiDuzenle();
        sil.Click += (_, _) => SarkiSil();
        cover.Click += async (_, _) => await CoverOnerAsync();
        pdf.Click += (_, _) => DisariAktar(true);
        excel.Click += (_, _) => DisariAktar(false);
        sifreDegistir.Click += (_, _) => SifreDegistir();
        biletCsvAktar.Click += async (_, _) => await BiletCsvAktarAsync();
        biletCsvSablon.Click += (_, _) => BiletCsvSablonuKaydet();
        biletIptalCsv.Click += async (_, _) => await BiletIptalCsvUygulaAsync();
        konserOlustur.Click += async (_, _) => await KonserOlusturAsync();
    }

    private void SanatciAdiniGoster()
    {
        using var db = new KonserDbContext(_options);
        var artist = db.Sanatcilar.AsNoTracking().Where(x => x.Id == _sanatciId).Select(x => new { x.Ad, x.Tur }).SingleOrDefault();
        if (artist is not null) panelBasligi.Text = artist.Ad;
    }

    private void KonserSecenekleriniYukle(int? secilecekKonserId = null)
    {
        using var db = new KonserDbContext(_options);
        var concerts = db.Konserler
            .Where(k => k.SanatciId == _sanatciId)
            .OrderBy(k => k.KonserTarihi)
            .ThenBy(k => k.KonserAdi)
            .ToList();
        var preferredId = secilecekKonserId ?? (konserSec.EditValue is null ? null : Convert.ToInt32(konserSec.EditValue));
        if (preferredId is null || concerts.All(x => x.Id != preferredId))
            preferredId = concerts.FirstOrDefault()?.Id;

        _settingControls = true;
        try
        {
            konserSec.Properties.DataSource = concerts;
            biletKonserSec.Properties.DataSource = concerts;
            konserSec.EditValue = preferredId;
            biletKonserSec.EditValue = preferredId;
            biletKonserSec.Enabled = concerts.Count > 0;
        }
        finally { _settingControls = false; }
    }

    private async Task KonserOlusturAsync()
    {
        try
        {
            if (_limitDirty || _scheduleDirty)
                throw new InvalidOperationException("Yeni konser oluşturmadan önce seçili konserin kaydedilmemiş ayarlarını sonuçlandırın.");
            var concertDate = yeniKonserTarihi.EditValue is DateTime date
                ? date
                : throw new InvalidOperationException("Konser tarihini seçin.");
            await using var db = new KonserDbContext(_options);
            var concert = await new KonserYonetimServisi(db).KonserOlusturAsync(
                _sanatciId,
                yeniKonserAdi.Text,
                yeniKonserMekani.Text,
                concertDate,
                Convert.ToInt32(yeniKonserLimiti.Value),
                oylamaBaslangicUtc: LocalDateEditToUtc(yeniOylamaBaslangic),
                oylamaBitisUtc: LocalDateEditToUtc(yeniOylamaBitis));

            KonserSecenekleriniYukle(concert.Id);
            yeniKonserAdi.Text = string.Empty;
            yeniKonserMekani.Text = string.Empty;
            yeniKonserTarihi.EditValue = DateTime.Today.AddDays(30);
            yeniOylamaBaslangic.EditValue = null;
            yeniOylamaBitis.EditValue = null;
            yeniKonserLimiti.Value = 15;
            tabs.SelectedTabPageIndex = 0;
            Yenile();
            XtraMessageBox.Show(
                $"‘{concert.KonserAdi}’ konseri planlandı. Biletleri ‘Bilet aktarım kapısı’ sekmesinden ekleyebilirsin.",
                "Konser oluşturuldu");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Konser oluşturulamadı"); }
    }

    private static DateTime? LocalDateEditToUtc(DateEdit edit) => edit.EditValue is DateTime local
        ? DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime()
        : null;

    private void KonserSecimiDegisti()
    {
        if (_settingControls) return;
        if (KonserDegisikliginiEngelle())
        {
            return;
        }
        _settingControls = true;
        biletKonserSec.EditValue = konserSec.EditValue;
        _settingControls = false;
        AiCiktisiniGizle();
        Yenile();
    }

    private void BiletKonserSecimiDegisti()
    {
        if (_settingControls) return;
        if (KonserDegisikliginiEngelle())
        {
            return;
        }
        _settingControls = true;
        konserSec.EditValue = biletKonserSec.EditValue;
        _settingControls = false;
        Yenile();
    }

    private bool KonserDegisikliginiEngelle()
    {
        if (!_limitDirty && !_scheduleDirty) return false;

        _settingControls = true;
        konserSec.EditValue = _loadedConcertId;
        biletKonserSec.EditValue = _loadedConcertId;
        _settingControls = false;
        var changed = _limitDirty && _scheduleDirty
            ? "şarkı limiti ve oylama saatleri"
            : _limitDirty ? "şarkı limiti" : "oylama saatleri";
        XtraMessageBox.Show($"Konser değiştirmeden önce kaydedilmemiş {changed} değişikliğini Kaydet veya Vazgeç ile sonuçlandırın.",
            "Kaydedilmemiş değişiklik");
        return true;
    }

    private void OylamaSaatleriDegisti()
    {
        if (_settingControls || _loadedConcertId is null) return;
        _scheduleDirty = true;
        oylamaSaatleriKaydet.Enabled = !_setlistFinalized;
        oylamaSaatleriVazgec.Enabled = !_setlistFinalized;
    }

    private async Task OylamaSaatleriKaydetAsync()
    {
        if (!_scheduleDirty || _loadedConcertId is null || _setlistFinalized) return;
        try
        {
            await using var db = new KonserDbContext(_options);
            await new KonserYonetimServisi(db).OylamaZamanlariniGuncelleAsync(
                _sanatciId,
                _loadedConcertId.Value,
                LocalDateEditToUtc(oylamaBaslangicDuzenle),
                LocalDateEditToUtc(oylamaBitisDuzenle));
            _scheduleDirty = false;
            Yenile(sessiz: true);
            XtraMessageBox.Show("Oylama saatleri kaydedildi. İki alanı da boş bırakırsan zaman planı kaldırılır.", "Saatler güncellendi");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Oylama saatleri kaydedilemedi"); }
    }

    private void OylamaSaatleriVazgec()
    {
        if (!_scheduleDirty || _loadedConcertId is null) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.AsNoTracking()
                .SingleOrDefault(x => x.Id == _loadedConcertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçili konser bulunamadı.");
            _settingControls = true;
            oylamaBaslangicDuzenle.EditValue = UtcToLocalDateEditValue(concert.OylamaBaslangicUtc);
            oylamaBitisDuzenle.EditValue = UtcToLocalDateEditValue(concert.OylamaBitisUtc);
            _settingControls = false;
            _scheduleDirty = false;
            oylamaSaatleriKaydet.Enabled = false;
            oylamaSaatleriVazgec.Enabled = false;
        }
        catch (Exception ex)
        {
            _settingControls = false;
            XtraMessageBox.Show(ex.Message, "Değişiklik geri alınamadı");
        }
    }

    private void LimitKaydet()
    {
        if (!_limitDirty || _loadedConcertId is null) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.SingleOrDefault(k => k.Id == _loadedConcertId && k.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçili konser bulunamadı veya bu sanatçıya ait değil.");
            concert.MaxSetlistSarkiSayisi = Convert.ToInt32(limit.Value);
            db.SaveChanges();
            _limitDirty = false;
            limitKaydet.Enabled = false;
            limitVazgec.Enabled = false;
            XtraMessageBox.Show("Setlist şarkı limiti kaydedildi.", "Kaydedildi");
            Yenile();
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Limit kaydedilemedi"); }
    }

    private void LimitVazgec()
    {
        if (_loadedConcertId is null) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var savedLimit = db.Konserler
                .Where(k => k.Id == _loadedConcertId && k.SanatciId == _sanatciId)
                .Select(k => (int?)k.MaxSetlistSarkiSayisi)
                .SingleOrDefault();
            if (savedLimit is null) throw new InvalidOperationException("Seçili konser bulunamadı.");
            _settingControls = true;
            limit.Value = savedLimit.Value;
            _settingControls = false;
            _limitDirty = false;
            limitKaydet.Enabled = false;
            limitVazgec.Enabled = false;
            Yenile();
        }
        catch (Exception ex)
        {
            _settingControls = false;
            XtraMessageBox.Show(ex.Message, "Değişiklik geri alınamadı");
        }
    }
    private void EsitOyTercihiDegisti()
    {
        if (_settingControls || _loadedConcertId is null) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.SingleOrDefault(x => x.Id == _loadedConcertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçili konser bulunamadı.");
            concert.EsitOylarinTamaminiDahilEt = esitOylarinTamaminiDahilEt.Checked;
            db.SaveChanges();
            Yenile(sessiz: true);
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Eşit oy seçeneği kaydedilemedi"); }
    }

    private void OylamaAcikligiDegisti()
    {
        if (_settingControls || _loadedConcertId is null) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.SingleOrDefault(x => x.Id == _loadedConcertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçili konser bulunamadı.");
            concert.OylamaAcikMi = oylamaAcik.Checked;
            db.SaveChanges();
            Yenile(sessiz: true);
            XtraMessageBox.Show(concert.OylamaAcikMi
                ? "Seyirci oylaması açıldı. Daha önce oy kullanan biletler tekrar kullanılamaz."
                : "Seyirci oylaması kapatıldı. Yeni oylar kaydedilmeyecek.", "Oylama durumu güncellendi");
        }
        catch (Exception ex)
        {
            _settingControls = true;
            oylamaAcik.Checked = !oylamaAcik.Checked;
            _settingControls = false;
            XtraMessageBox.Show(ex.Message, "Oylama durumu değiştirilemedi");
        }
    }

    private void OylamaQrGoster()
    {
        if (_loadedConcertId is not int concertId) return;
        try
        {
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.AsNoTracking().SingleOrDefault(x => x.Id == concertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Konser bulunamadı.");
            var (kokAdres, sorun, yerelAg) = OylamaQrBaglantisi.KokAdresiBul();
            if (kokAdres is null)
            {
                XtraMessageBox.Show(sorun ?? "Telefonla oylama adresi oluşturulamadı.", "Telefonla oylama");
                return;
            }
            if (yerelAg && !SeyirciAgSunucusu.AcikMi(kokAdres))
            {
                // Ağ erişimi varsayılan olarak kapalıdır; sanatçı her oturumda bilerek açar.
                if (XtraMessageBox.Show(
                        "Telefonla oylama için bu bilgisayar, bağlı olduğu Wi-Fi ağındaki cihazlara yalnız oy sayfasını açacak. " +
                        "Bağlantı şifresiz (HTTP) olduğu için bunu yalnız güvendiğiniz bir ağda yapın: ev, konser mekânı veya kendi telefonunuzun hotspot'u. " +
                        "Kafe, otel gibi herkese açık ağlarda açmayın.\n\nYönetici, sanatçı ve video işlemleri ağa açılmaz. Uygulama kapanınca oy sayfası da kapanır.\n\nTelefonla oylama açılsın mı?",
                        "Telefonla oylamayı aç",
                        System.Windows.Forms.MessageBoxButtons.YesNo,
                        System.Windows.Forms.MessageBoxIcon.Warning) != System.Windows.Forms.DialogResult.Yes)
                    return;
                var oncekiImlec = Cursor.Current;
                Cursor.Current = Cursors.WaitCursor;
                string? hata;
                try { hata = SeyirciAgSunucusu.Ac(kokAdres); }
                finally { Cursor.Current = oncekiImlec; }
                if (hata is not null)
                {
                    XtraMessageBox.Show(hata, "Telefonla oylama");
                    return;
                }
            }
            var oylamaUyarisi = OylamaZamanPenceresi.MesajGetir(concert, DateTime.UtcNow);
            using var dialog = new OylamaQrDialog(OylamaQrBaglantisi.AdresOlustur(kokAdres, concert.Id), concert.KonserAdi, oylamaUyarisi);
            var owner = Application.OpenForms.OfType<FrmGiris>().FirstOrDefault();
            if (owner is null) dialog.ShowDialog(); else dialog.ShowDialog(owner);
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Telefonla oylama"); }
    }

    private async Task SetlistKesinlestirAsync()
    {
        if (_loadedConcertId is null || _setlistFinalized) return;
        if (XtraMessageBox.Show(
                "Bu işlem oylamayı kapatır ve mevcut oy sırasını bu konser için kalıcı olarak sabitler. Kesinleştirildikten sonra setlist sırası, şarkı seçimi ve oylama değiştirilemez. Devam edilsin mi?",
                "Setlisti kesinleştir",
                System.Windows.Forms.MessageBoxButtons.YesNo,
                System.Windows.Forms.MessageBoxIcon.Warning) != System.Windows.Forms.DialogResult.Yes)
            return;

        try
        {
            await using var db = new KonserDbContext(_options);
            var count = await new SetlistKesinlestirmeServisi(db).KesinlestirAsync(_sanatciId, _loadedConcertId.Value);
            Yenile(sessiz: true);
            XtraMessageBox.Show($"Setlist kesinleştirildi. {count} şarkı kayda alındı; oylama kapatıldı.", "Setlist kilitlendi");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Setlist kesinleştirilemedi"); }
    }

    private void SarkiDahilTercihiniKaydet()
    {
        if (_setlistFinalized) return;
        try
        {
            var rowHandle = view.FocusedRowHandle;
            if (rowHandle < 0) return;
            var songId = Convert.ToInt32(view.GetRowCellValue(rowHandle, nameof(SetlistGridRow.Id)));
            var include = Convert.ToBoolean(view.GetRowCellValue(rowHandle, nameof(SetlistGridRow.Dahil)));
            using var db = new KonserDbContext(_options);
            new SetlistYoneticisi(db).SarkiTercihiniKaydet(_loadedConcertId!.Value, songId, include);
            Yenile(sessiz: true);
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Şarkı seçimi kaydedilemedi"); }
    }

    private async Task SarkiCalindiDurumunuDegistirAsync()
    {
        if (!_setlistFinalized || _loadedConcertId is null || view.GetFocusedRow() is not SetlistGridRow selectedSong) return;
        try
        {
            await using var db = new KonserDbContext(_options);
            await new SetlistSahneYonetimiServisi(db).CalinmaDurumunuAyarlaAsync(
                _sanatciId, _loadedConcertId.Value, selectedSong.Id, !selectedSong.CalindiMi);
            Yenile(sessiz: true);
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Sahne durumu kaydedilemedi"); }
    }

    private void SeciliSarkiCalindiDugmesiniGuncelle()
    {
        if (sarkiCalindiIsaretle is null || view is null) return;
        var selectedSong = view.GetFocusedRow() as SetlistGridRow;
        var isInFinalizedSetlist = selectedSong?.SetlistSirasi is not null;
        sarkiCalindiIsaretle.Visible = _setlistFinalized;
        sarkiCalindiIsaretle.Enabled = _setlistFinalized && isInFinalizedSetlist;
        sarkiCalindiIsaretle.Text = selectedSong?.CalindiMi == true ? "Çalındı işaretini kaldır" : "Şarkı çalındı";
    }
    private async void SifreDegistir(){try{using var dialog=new SifreDegistirmeDialog();var owner=Application.OpenForms.OfType<FrmGiris>().FirstOrDefault();if(dialog.ShowDialog(owner)!=DialogResult.OK)return;await using var db=new KonserDbContext(_options);var changed=await new SanatciSifreDegistirmeServisi(db).SifreDegistirAsync(_sanatciId,dialog.EskiSifre,dialog.YeniSifre,dialog.TekrarSifre);if(!changed.Basarili){XtraMessageBox.Show(changed.Mesaj,"Şifre değiştirilemedi");return;}Program.BiletPdfGuncelle(_options);XtraMessageBox.Show("Şifreniz değiştirildi ve bilet PDF'si yenilendi.","İşlem tamamlandı");}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Şifre değiştirilemedi");}}
    private void Yenile(bool sessiz = false)
    {
        if ((_limitDirty || _scheduleDirty) && konserSec.EditValue is not null &&
            Convert.ToInt32(konserSec.EditValue) == _loadedConcertId)
        {
            if (!sessiz)
                XtraMessageBox.Show("Kaydedilmemiş konser ayarları var. Yenilemeden önce Kaydet veya Vazgeç'i seçin.", "Kaydedilmemiş değişiklik");
            return;
        }
        try
        {
            var focusedRowId = view.GetFocusedRowCellValue("Id") is object value ? Convert.ToInt32(value) : (int?)null;
            var previousTopRow = view.TopRowIndex;
            using var db = new KonserDbContext(_options);
            var songs = db.Sarkilar.AsNoTracking().Where(s => s.SanatciId == _sanatciId).ToList();
            RepertuvarGrid.DataSource = songs.Select(s => new { s.Id, s.Ad, s.Tur, Tip = s is CoverSarki ? "Cover" : "Orijinal", Sure = s.SureFormatliGetir() }).ToList();
            GridBasliklariniDuzenle(RepertuvarView, oySayisiVar: false);
            setlistSure.Text = "";
            var selectedConcertId = konserSec.EditValue is null ? (int?)null : Convert.ToInt32(konserSec.EditValue);
            var concert = selectedConcertId is null ? null : db.Konserler
                .SingleOrDefault(k => k.Id == selectedConcertId && k.SanatciId == _sanatciId);

            _settingControls = true;
            _loadedConcertId = concert?.Id;
            _setlistFinalized = concert is not null && db.KesinlesmisSetlistSarkilari.Any(x => x.KonserId == concert.Id);
            _limitDirty = false;
            _scheduleDirty = false;
            limit.Enabled = concert is not null && !_setlistFinalized;
            limitKaydet.Enabled = false;
            limitVazgec.Enabled = false;
            if (concert is not null) limit.Value = concert.MaxSetlistSarkiSayisi;
            else limit.Value = 15;
            esitOylarinTamaminiDahilEt.Enabled = concert is not null && !_setlistFinalized;
            esitOylarinTamaminiDahilEt.Checked = concert?.EsitOylarinTamaminiDahilEt ?? false;
            oylamaAcik.Enabled = concert is not null && !_setlistFinalized;
            oylamaAcik.Checked = !_setlistFinalized && (concert?.OylamaAcikMi ?? false);
            oylamaBaslangicDuzenle.Enabled = concert is not null && !_setlistFinalized;
            oylamaBitisDuzenle.Enabled = concert is not null && !_setlistFinalized;
            oylamaSaatleriKaydet.Enabled = false;
            oylamaSaatleriVazgec.Enabled = false;
            oylamaBaslangicDuzenle.EditValue = UtcToLocalDateEditValue(concert?.OylamaBaslangicUtc);
            oylamaBitisDuzenle.EditValue = UtcToLocalDateEditValue(concert?.OylamaBitisUtc);
            setlistKesinlestir.Visible = concert is not null && !_setlistFinalized;
            setlistKesinlestir.Enabled = concert is not null && !_setlistFinalized;
            oylamaQrGoster.Visible = concert is not null && !_setlistFinalized;
            oylamaQrGoster.Enabled = concert is not null && !_setlistFinalized;
            sarkiCalindiIsaretle.Visible = _setlistFinalized;
            sarkiCalindiIsaretle.Enabled = false;
            _settingControls = false;

            if (concert is null)
            {
                grid.DataSource = Array.Empty<object>();
                _latestSetlistRows = [];
                setlistKesinlestir.Enabled = false;
                biletDurumu.Text = "";
                oylamaDurumLabel.Text = "Konser seçilmedi.";
                oyKullanimDegeri.Text = toplamOyDegeri.Text = setlistSayisiDegeri.Text = "—";
                return;
            }

            var ticketSummary = new KonserBiletDurumuServisi(db).BuKonserIcinGetir(concert.Id);
            biletDurumu.Text = $"Biletler: {ticketSummary.AktifBiletSayisi:N0}   ·   Oy kullanan: {ticketSummary.OyKullananBiletSayisi:N0}   ·   Bekleyen: {ticketSummary.BekleyenBiletSayisi:N0}";
            oyKullanimDegeri.Text = $"{ticketSummary.OyKullananBiletSayisi:N0} / {ticketSummary.AktifBiletSayisi:N0}";

            var setlistManager = new SetlistYoneticisi(db);
            var candidates = setlistManager.SetlistAdaylariniGetir(concert);
            var setlist = setlistManager.DinamikSetlistGetir(concert);
            var stageSongs = _setlistFinalized
                ? db.KesinlesmisSetlistSarkilari.AsNoTracking().Where(x => x.KonserId == concert.Id)
                    .OrderBy(x => x.Sira).Select(x => new StageSongRow(x.SarkiId, x.CalindiMi, x.Sarki!.Ad)).ToList()
                : new List<StageSongRow>();
            var playedSongIds = stageSongs.Where(x => x.CalindiMi).Select(x => x.SarkiId).ToHashSet();
            toplamOyDegeri.Text = $"{candidates.Sum(x => x.Oy):N0}";
            setlistSayisiDegeri.Text = $"{setlist.Count} / {concert.MaxSetlistSarkiSayisi}";
            var setlistRanks = setlist.Select((song, index) => (song.Id, Rank: index + 1)).ToDictionary(x => x.Id, x => x.Rank);
            var votingStatus = OylamaZamanPenceresi.DurumOzetGetir(concert, DateTime.UtcNow);
            oylamaDurumLabel.Text = votingStatus;
            var nextSong = stageSongs.FirstOrDefault(x => !x.CalindiMi)?.Ad;
            setlistSure.Text = _setlistFinalized
                ? $"KESİN SETLİST · {playedSongIds.Count}/{stageSongs.Count} şarkı çalındı · {(nextSong is null ? "Set tamamlandı" : $"Sıradaki: {nextSong}")} · Toplam süre: {SetlistSureHesaplayici.Formatla(SetlistSureHesaplayici.ToplamSaniye(setlist))}"
                : $"Setlist {setlist.Count}/{concert.MaxSetlistSarkiSayisi} şarkı · Toplam süre: {SetlistSureHesaplayici.Formatla(SetlistSureHesaplayici.ToplamSaniye(setlist))} · İndirmeden önce aday listesindeki işaretleri kaldırarak şarkı eleyebilirsiniz.";
            var rows = candidates.Select(x => new SetlistGridRow(
                x.Sarki.Id, x.Sarki.Ad, x.Sarki.Tur, x.Sarki is CoverSarki ? "Cover" : "Orijinal",
                x.Sarki.SureFormatliGetir(), x.Oy, x.GecmisOy,
                setlistRanks.TryGetValue(x.Sarki.Id, out var rank) ? rank : null, x.Dahil,
                playedSongIds.Contains(x.Sarki.Id))).ToList();
            _latestSetlistRows = rows.Where(x => x.SetlistSirasi.HasValue).OrderBy(x => x.SetlistSirasi).ToList();
            grid.DataSource = rows;
            GridBasliklariniDuzenle(view, oySayisiVar: true);
            view.Columns[nameof(SetlistGridRow.GecmisOy)].Caption = "Geçmiş oy";
            view.Columns[nameof(SetlistGridRow.SetlistSirasi)].Caption = "Setlist sırası";
            view.Columns[nameof(SetlistGridRow.Dahil)].Caption = "Adaylara dahil";
            view.Columns[nameof(SetlistGridRow.CalindiMi)].Caption = "Çalındı";
            foreach (DevExpress.XtraGrid.Columns.GridColumn column in view.Columns)
                column.OptionsColumn.AllowEdit = false;
            view.Columns[nameof(SetlistGridRow.Dahil)].OptionsColumn.AllowEdit = !_setlistFinalized;
            view.Columns[nameof(SetlistGridRow.Dahil)].OptionsColumn.FixedWidth = true;
            view.Columns[nameof(SetlistGridRow.Dahil)].Width = 100;
            view.Columns[nameof(SetlistGridRow.GecmisOy)].Visible = false;
            view.Columns[nameof(SetlistGridRow.CalindiMi)].Visible = _setlistFinalized;
            view.Columns[nameof(SetlistGridRow.CalindiMi)].OptionsColumn.AllowEdit = false;
            view.Columns[nameof(SetlistGridRow.SetlistSirasi)].VisibleIndex = 0;
            view.Columns[nameof(SetlistGridRow.Dahil)].VisibleIndex = 1;
            view.Columns[nameof(SetlistGridRow.Oy)].VisibleIndex = 2;
            view.Columns[nameof(SetlistGridRow.Ad)].VisibleIndex = 3;
            view.Columns[nameof(SetlistGridRow.Id)].Visible = false;
            setlistKesinlestir.Enabled = !_setlistFinalized && setlist.Count > 0;
            if (focusedRowId is not null)
            {
                var restoredRow = view.LocateByValue("Id", focusedRowId.Value);
                if (restoredRow >= 0) view.FocusedRowHandle = restoredRow;
            }
            if (setlist.Count > 0) view.TopRowIndex = Math.Clamp(previousTopRow, 0, setlist.Count - 1);
            view.BestFitColumns();
            UiTheme.CompactNumericColumns(view);
            SeciliSarkiCalindiDugmesiniGuncelle();
            RepertuvarView.BestFitColumns();
        }
        catch (Exception ex)
        {
            _settingControls = false;
            if (sessiz) System.Diagnostics.Trace.TraceWarning($"Otomatik setlist yenilemesi başarısız: {ex}");
            else XtraMessageBox.Show(ex.Message, "Setlist yenilenemedi");
        }
    }

    private void BiletIslemGecmisiniYukle()
    {
        try
        {
            if (biletKonserSec.EditValue is null)
            {
                biletIslemGrid.DataSource = Array.Empty<object>();
                return;
            }

            var concertId = Convert.ToInt32(biletKonserSec.EditValue);
            using var db = new KonserDbContext(_options);
            var records = db.BiletIslemKayitlari.AsNoTracking()
                .Where(record => record.SanatciId == _sanatciId && record.KonserId == concertId)
                .OrderByDescending(record => record.IslemTarihiUtc)
                .ThenByDescending(record => record.Id)
                .Take(100)
                .Select(record => new
                {
                    record.IslemTarihiUtc,
                    record.IslemTuru,
                    record.EslesenBiletSayisi,
                    record.DegisenBiletSayisi
                })
                .ToList()
                .Select(record => new
                {
                    IslemZamani = DateTime.SpecifyKind(record.IslemTarihiUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    Islem = record.IslemTuru == KonserSetlist.Entities.BiletIslemTuru.Aktarim ? "CSV aktarımı" : "İptal / iade",
                    EslesenBiletSayisi = record.EslesenBiletSayisi,
                    DegisenBiletSayisi = record.DegisenBiletSayisi
                })
                .ToList();
            biletIslemGrid.DataSource = records;
            if (biletIslemView.Columns["IslemZamani"] is { } timestamp) timestamp.Caption = "İşlem zamanı";
            if (biletIslemView.Columns["Islem"] is { } action) action.Caption = "İşlem";
            if (biletIslemView.Columns["EslesenBiletSayisi"] is { } matched) matched.Caption = "Eşleşen";
            if (biletIslemView.Columns["DegisenBiletSayisi"] is { } changed) changed.Caption = "Yeni işlem gören";
            biletIslemView.BestFitColumns();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Bilet işlem geçmişi yüklenemedi");
        }
    }

    private static DateTime? UtcToLocalDateEditValue(DateTime? utc) => utc is { } value
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
        : null;
    private static void GridBasliklariniDuzenle(GridView gridView, bool oySayisiVar)
    {
        gridView.Columns["Id"].Visible = false;
        gridView.Columns["Ad"].Caption = "Şarkı";
        gridView.Columns["Tur"].Caption = "Tür";
        gridView.Columns["Tip"].Caption = "Kayıt türü";
        gridView.Columns["Sure"].Caption = "Süre";
        if (oySayisiVar) gridView.Columns["Oy"].Caption = "Oy";
    }
    private void AiCiktisiniGoster(string text)
    {
        output.Text = text;
        output.Visible = true;
    }

    private void AiCiktisiniGizle()
    {
        output.Text = string.Empty;
        output.Visible = false;
    }

    private Task OptimizeAsync() => AiIstekCalistirAsync(async () =>
    {
        try
        {
            if (konserSec.EditValue is null) { XtraMessageBox.Show("Önce konser seçin."); return; }
            using var db = new KonserDbContext(_options);
            var concert = db.Konserler.SingleOrDefault(x => x.Id == Convert.ToInt32(konserSec.EditValue) && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçili konser bulunamadı.");
            var songs = new SetlistYoneticisi(db).DinamikSetlistGetir(concert);
            if (_artistApiSession is null)
            {
                AiCiktisiniGoster("AI erişimi için adminin oluşturduğu e-posta bağlı grup hesabıyla giriş yapın. AI anahtarı bu bilgisayarda tutulmaz.");
                return;
            }
            var answer = await BackendApiClient.ArtistSetlistAdviceAsync(_artistApiSession, concert.Id, songs.Select(x => x.Id).ToList());
            if (answer.StartsWith("Gemini ", StringComparison.Ordinal))
            {
                AiCiktisiniGoster(answer);
                return;
            }

            var order = SetlistSahneSiraCozumleyici.Coz(answer, songs);
            var songsById = songs.ToDictionary(song => song.Id);
            AiCiktisiniGoster(string.Join(Environment.NewLine + Environment.NewLine, order.Select((item, index) =>
                $"{index + 1:00}. {songsById[item.SarkiId].Ad} · {songsById[item.SarkiId].SureFormatliGetir()}\n{item.GecisNedeni}")));
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "AI hatası"); }
    });

    /// <summary>
    /// Setlist ajanı oyları ve repertuvarı kendisi okuyup bir taslak hazırlar. Taslak yalnız gösterilir;
    /// setlist, şarkı tercihleri veya oylar değiştirilmez. Sanatçı uygun görürse kendi seçimleriyle uygular.
    /// </summary>
    private Task SetlistAjaniCalistirAsync() => AiIstekCalistirAsync(async () =>
    {
        try
        {
            if (konserSec.EditValue is null) { XtraMessageBox.Show("Önce konser seçin."); return; }
            if (_artistApiSession is null)
            {
                AiCiktisiniGoster("AI erişimi için adminin oluşturduğu e-posta bağlı grup hesabıyla giriş yapın. AI anahtarı bu bilgisayarda tutulmaz.");
                return;
            }
            AiCiktisiniGoster("Setlist ajanı çalışıyor: oyları ve repertuvarı okuyor, taslak hazırlıyor…");
            var result = await BackendApiClient.ArtistSetlistAgentAsync(_artistApiSession, Convert.ToInt32(konserSec.EditValue));
            var nl = Environment.NewLine;
            var text = new System.Text.StringBuilder();
            if (result.Draft is { } draft)
            {
                text.Append($"AJAN TASLAĞI · {draft.Songs.Count} şarkı · {draft.TotalDuration}{nl}");
                if (!string.IsNullOrWhiteSpace(draft.Summary)) text.Append(draft.Summary).Append(nl);
                text.Append(nl);
                for (var i = 0; i < draft.Songs.Count; i++)
                {
                    var song = draft.Songs[i];
                    text.Append($"{i + 1:00}. {song.Name} · {song.Duration} · {song.Votes} oy{nl}");
                    if (!string.IsNullOrWhiteSpace(song.Reason)) text.Append($"    {song.Reason}{nl}");
                }
                text.Append(nl);
            }
            else
            {
                text.Append("Ajan bu çalıştırmada geçerli bir taslak üretemedi.").Append(nl).Append(nl);
            }
            text.Append(result.Report).Append(nl).Append(nl);
            text.Append("Bu taslak yalnızca öneridir; setlist ve oylar değiştirilmedi. Uygun görürsen şarkıları tablodaki \"Dahil\" seçimiyle düzenleyip kesinleştirebilirsin.");
            AiCiktisiniGoster(text.ToString());
        }
        catch (Exception ex)
        {
            AiCiktisiniGizle();
            XtraMessageBox.Show(ex.Message, "Setlist ajanı");
        }
    });

    private Task CoverOnerAsync() => AiIstekCalistirAsync(async () =>
    {
        try
        {
            if (_artistApiSession is null)
            {
                AiCiktisiniGoster("AI erişimi için adminin oluşturduğu e-posta bağlı grup hesabıyla giriş yapın. AI anahtarı bu bilgisayarda tutulmaz.");
                return;
            }
            AiCiktisiniGoster(await BackendApiClient.ArtistCoverSuggestionsAsync(_artistApiSession));
            tabs.SelectedTabPageIndex = 0;
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "AI hatası"); }
    });

    private async Task AiIstekCalistirAsync(Func<Task> request)
    {
        if (_aiRequestRunning) return;
        _aiRequestRunning = true;
        optimize.Enabled = false;
        setlistAjani.Enabled = false;
        cover.Enabled = false;
        UseWaitCursor = true;
        try { await request(); }
        finally
        {
            _aiRequestRunning = false;
            if (!IsDisposed)
            {
                UseWaitCursor = false;
                optimize.Enabled = true;
                setlistAjani.Enabled = true;
                cover.Enabled = true;
            }
        }
    }
    private void SarkiEkle()
    {
        try
        {
            var ad = KonserGirdiKutusu.Show("Şarkı adını yaz.", "Repertuvara ekle");
            if (string.IsNullOrWhiteSpace(ad)) return;
            var sureMetni = KonserGirdiKutusu.Show("Şarkı süresini dakika:saniye biçiminde yaz (ör. 4:12).", "Şarkı süresi", "3:30");
            if (sureMetni is null) return;
            if (!TimeSpan.TryParseExact(sureMetni.Trim(), @"m\:ss", System.Globalization.CultureInfo.InvariantCulture, out var sure) || sure <= TimeSpan.Zero)
                throw new InvalidOperationException("Süreyi dakika:saniye biçiminde girin; örnek: 4:12.");

            var isCover = XtraMessageBox.Show(
                "Bu kayıt bir cover mı?", "Şarkı türü", MessageBoxButtons.YesNo) == DialogResult.Yes;
            using var db = new KonserDbContext(_options);
            var tur = db.Sanatcilar.Find(_sanatciId)?.Tur
                ?? throw new InvalidOperationException("Sanatçı hesabı bulunamadı.");
            var sureSaniye = checked((int)sure.TotalSeconds);

            if (isCover)
            {
                var orig = KonserGirdiKutusu.Show("Şarkının orijinal sanatçısını yaz.", "Cover bilgisi");
                if (orig is null) return;
                var not = KonserGirdiKutusu.Show("Grubun düzenlemesini kısaca açıkla.", "Düzenleme notu");
                if (not is null) return;
                if (string.IsNullOrWhiteSpace(orig) || string.IsNullOrWhiteSpace(not))
                    throw new InvalidOperationException("Cover sanatçısı ve düzenleme notu zorunludur.");
                db.Sarkilar.Add(new CoverSarki
                {
                    Ad = ad,
                    Tur = tur,
                    SanatciId = _sanatciId,
                    SureSaniye = sureSaniye,
                    OrijinalSanatci = orig,
                    DuzenlemeNotu = not
                });
            }
            else
            {
                db.Sarkilar.Add(new OrijinalSarki { Ad = ad, Tur = tur, SanatciId = _sanatciId, SureSaniye = sureSaniye });
            }

            db.SaveChanges();
            Yenile();
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Kayıt eklenemedi"); }
    }
    private async void SarkiSil(){try{var row=RepertuvarView.GetFocusedRowCellValue("Id");if(row is null)return;if(XtraMessageBox.Show("Seçili şarkıyı repertuvardan silmek istiyor musunuz?","Şarkıyı sil",System.Windows.Forms.MessageBoxButtons.YesNo,System.Windows.Forms.MessageBoxIcon.Question)!=System.Windows.Forms.DialogResult.Yes)return;using var db=new KonserDbContext(_options);await new RepertuvarYonetimServisi(db).SarkiSilAsync(_sanatciId,Convert.ToInt32(row));Yenile();}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Silme hatası");}}
    private async void SarkiDuzenle()
    {
        try
        {
            var row = RepertuvarView.GetFocusedRowCellValue("Id");
            if (row is null) return;
            using var db = new KonserDbContext(_options);
            var song = db.Sarkilar.SingleOrDefault(x => x.Id == Convert.ToInt32(row) && x.SanatciId == _sanatciId);
            if (song is null) return;

            var ad = KonserGirdiKutusu.Show("Şarkı adını yaz.", "Şarkıyı düzenle", song.Ad);
            if (string.IsNullOrWhiteSpace(ad)) return;
            var sureMetni = KonserGirdiKutusu.Show("Şarkı süresini dakika:saniye biçiminde yaz (ör. 4:12).", "Şarkı süresi", song.SureFormatliGetir());
            if (sureMetni is null) return;
            if (!TimeSpan.TryParseExact(sureMetni.Trim(), @"m\:ss", System.Globalization.CultureInfo.InvariantCulture, out var sure) || sure <= TimeSpan.Zero)
                throw new InvalidOperationException("Süreyi dakika:saniye biçiminde girin; örnek: 4:12.");

            await new RepertuvarYonetimServisi(db).SarkiBilgisiGuncelleAsync(
                _sanatciId, song.Id, ad, checked((int)sure.TotalSeconds));
            Yenile();
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Güncelleme hatası"); }
    }
    private void DisariAktar(bool toPdf)
    {
        try
        {
            if (_loadedConcertId is null) { XtraMessageBox.Show("Önce konser seçin.", "Konser seçilmedi"); return; }
            if (_limitDirty || _scheduleDirty) { XtraMessageBox.Show("Dışa aktarmadan önce kaydedilmemiş konser ayarlarını sonuçlandırın.", "Kaydedilmemiş değişiklik"); return; }
            using var dialog = new SaveFileDialog { Filter = toPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx", FileName = "setlist" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var candidates = grid.DataSource;
            try
            {
                grid.DataSource = _latestSetlistRows;
                if (toPdf) view.ExportToPdf(dialog.FileName); else view.ExportToXlsx(dialog.FileName);
            }
            finally { grid.DataSource = candidates; }
            XtraMessageBox.Show($"Setlist dışa aktarıldı. { _latestSetlistRows.Count} şarkı dosyaya eklendi.", "Dışa aktarma tamamlandı");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Dışa aktarma hatası"); }
    }

    private async Task BiletCsvAktarAsync()
    {
        if (konserSec.EditValue is null)
        {
            XtraMessageBox.Show("Önce biletleri bağlayacağınız konseri seçin.", "Konser seçilmedi");
            return;
        }

        var concertId = Convert.ToInt32(konserSec.EditValue);
        try
        {
            using var dialog = new OpenFileDialog { Filter = "CSV dosyası (*.csv)|*.csv|Tüm dosyalar (*.*)|*.*", Title = "Bilet sağlayıcısından alınan seri numaralarını seçin" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (new FileInfo(dialog.FileName).Length > BiletCsvAktarimServisi.EnFazlaCsvBoyutuBayt)
                throw new InvalidOperationException("CSV dosyası en fazla 2 MB olabilir.");
            await using var db = new KonserDbContext(_options);
            var concert = await db.Konserler.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == concertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçilen konser bu sanatçıya ait değil veya bulunamadı.");
            var csv = await File.ReadAllTextAsync(dialog.FileName);
            var importer = new BiletCsvAktarimServisi(db);
            var preview = await importer.CsvdenOnizleAsync(_sanatciId, concertId, csv);
            var answer = XtraMessageBox.Show(
                $"'{Path.GetFileName(dialog.FileName)}' dosyasındaki {preview.BiletSayisi:N0} seri numarası şu konsere aktarılacak:\n" +
                $"{concert.KonserAdi} · {concert.Mekan} · {concert.KonserTarihi:dd.MM.yyyy}\n\n" +
                $"Örnekler: {string.Join(", ", preview.OrnekSeriNolari)}\n\n" +
                "Yalnızca yetkili bilet sağlayıcınızdan aldığınız seri numaralarını aktarın. Hatalı veya tekrar eden satır varsa dosyanın tamamı reddedilir.",
                "Biletleri içe aktar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            var imported = await importer.CsvdenAktarAsync(_sanatciId, concertId, csv);
            var pdfUpdated = Program.BiletPdfGuncelle(_options);
            var pdfStatus = pdfUpdated
                ? "Bilet PDF'si de güncellendi."
                : "Biletler kaydedildi; PDF güncellenemedi. Biletleriniz veritabanında kayıtlıdır. PDF'yi uygulamayı yeniden açarak yenileyin.";
            Yenile(sessiz: true);
            XtraMessageBox.Show($"{imported:N0} bilet ‘{concert.KonserAdi}’ konserine aktarıldı.\n{pdfStatus}", "Aktarım tamamlandı");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Biletler aktarılamadı"); }
    }

    private void BiletCsvSablonuKaydet()
    {
        try
        {
            using var dialog = new SaveFileDialog { Filter = "CSV dosyası (*.csv)|*.csv", FileName = "bilet-seri-numaralari-sablonu.csv", AddExtension = true, DefaultExt = "csv" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(dialog.FileName, BiletCsvAktarimServisi.CsvSablonu, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            XtraMessageBox.Show("Şablon kaydedildi. Seri numaralarını SeriNo sütununun altına yazıp CSV olarak aktarabilirsiniz.", "Şablon hazır");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Şablon kaydedilemedi"); }
    }

    private async Task BiletIptalCsvUygulaAsync()
    {
        if (konserSec.EditValue is null)
        {
            XtraMessageBox.Show("İptal listesini uygulayacağınız konseri seçin.", "Konser seçilmedi");
            return;
        }

        var concertId = Convert.ToInt32(konserSec.EditValue);
        try
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "CSV dosyası (*.csv)|*.csv|Tüm dosyalar (*.*)|*.*",
                Title = "Sağlayıcıdan aldığınız iptal/iade seri numaralarını seçin"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (new FileInfo(dialog.FileName).Length > 2_000_000)
                throw new InvalidOperationException("CSV dosyası en fazla 2 MB olabilir.");

            await using var db = new KonserDbContext(_options);
            var service = new BiletIptalCsvServisi(db);
            var concert = await db.Konserler.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == concertId && x.SanatciId == _sanatciId)
                ?? throw new InvalidOperationException("Seçilen konser bu sanatçıya ait değil veya bulunamadı.");
            var csv = await File.ReadAllTextAsync(dialog.FileName);
            var preview = await service.CsvdenOnizleAsync(_sanatciId, concertId, csv);
            var answer = XtraMessageBox.Show(
                $"Hedef konser: {concert.KonserAdi} · {concert.Mekan} · {concert.KonserTarihi:dd.MM.yyyy}\n" +
                $"Sağlayıcı iptal/iade listesinde {preview.EslesenBiletSayisi:N0} bilet bulundu.\n" +
                $"Yeni iptal edilecek: {preview.YeniIptalEdilecekBiletSayisi:N0}\n" +
                $"Zaten iptal edilmiş: {preview.ZatenGecersizBiletSayisi:N0}\n\n" +
                $"Örnekler: {string.Join(", ", preview.OrnekSeriNolari)}\n\n" +
                "Onaylandığında biletler silinmez; oy geçmişi korunur ve bu biletlerle yeni işlem yapılamaz. Devam edilsin mi?",
                "Bilet iptallerini doğrula", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            var result = await service.CsvdenUygulaAsync(_sanatciId, concertId, csv);
            var pdfUpdated = Program.BiletPdfGuncelle(_options);
            Yenile(sessiz: true);
            var pdfStatus = pdfUpdated ? "Bilet PDF'si yenilendi." : "Biletler güncellendi; PDF sonraki açılışta yenilenebilir.";
            XtraMessageBox.Show(
                $"{result.IptalEdilenBiletSayisi:N0} bilet iptal edildi. {result.ZatenGecersizBiletSayisi:N0} bilet zaten iptal durumundaydı.\n{pdfStatus}",
                "İptal listesi uygulandı");
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "İptal listesi uygulanamadı");
        }
    }
}

internal sealed class SifreDegistirmeDialog : XtraForm
{
    private readonly TextEdit eski = new(), yeni = new(), tekrar = new();
    public string EskiSifre => eski.Text;
    public string YeniSifre => yeni.Text;
    public string TekrarSifre => tekrar.Text;

    public SifreDegistirmeDialog(bool ilkGiris = false)
    {
        foreach (var editor in new[] { eski, yeni, tekrar }) editor.Properties.UseSystemPasswordChar = true;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        var ok = SayfaDuzeni.Birincil(new SimpleButton { Text = "Şifreyi kaydet", Width = 160, DialogResult = DialogResult.OK });
        // Shared small-dialog layout: secondary action first, primary (red) rightmost.
        KucukDialog.Kur(this, ilkGiris ? "İlk giriş · yeni şifre" : "Şifre değiştir", 520)
            .Ekle(SayfaDuzeni.UstEtiket("Hesap güvenliği"))
            .Ekle(SayfaDuzeni.Baslik(ilkGiris ? "İlk şifreni belirle" : "Şifreni yenile", SayfaDuzeni.KartBasligiYazisi), SayfaDuzeni.Bosluk1)
            .Ekle(SayfaDuzeni.Aciklama(ilkGiris
                ? "Hesabını korumak için yeni ve kişisel bir şifre oluştur. Bu değişikliği yapmadan yönetim paneline geçemezsin."
                : "Şifren en az 8 karakter olmalı. Yeni şifreni onaylamak için iki alana da aynı şekilde yaz."), SayfaDuzeni.Bosluk1)
            .Alan("Başlangıç / mevcut şifre", eski)
            .Alan("Yeni şifre · en az 8 karakter", yeni)
            .Alan("Yeni şifreyi tekrar yaz", tekrar)
            .Ekle(KucukDialog.Eylemler(cancel, ok), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        ShowInTaskbar = false;
        AcceptButton = ok;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }
}
