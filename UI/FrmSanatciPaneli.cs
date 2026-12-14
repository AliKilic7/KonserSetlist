using System.IO; using Microsoft.EntityFrameworkCore; using DevExpress.XtraEditors; using DevExpress.XtraGrid; using DevExpress.XtraGrid.Views.Grid; using DevExpress.XtraTab; using KonserSetlist.Business; using KonserSetlist.DataAccess; using KonserSetlist.Entities;
namespace KonserSetlist.UI;
public partial class FrmSanatciPaneli : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int _sanatciId;
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 5000 };
    private bool _settingControls;
    private bool _limitDirty;
    private bool _aiRequestRunning;
    private int? _loadedConcertId;
    private GridControl RepertuvarGrid => repertuvarGrid;
    private GridView RepertuvarView => repertuvarView;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }
    public FrmSanatciPaneli(DbContextOptions<KonserDbContext> options, int sanatciId)
    {
        _options = options;
        _sanatciId = sanatciId;
        InitializeComponent();
        UiTheme.Apply(this);

        _refreshTimer.Tick += (_, _) =>
        {
            if (!IsDisposed && Visible && WindowState != FormWindowState.Minimized &&
                tabs.SelectedTabPageIndex == 0 && !_limitDirty && !_aiRequestRunning)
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
                using var db = new KonserDbContext(_options);
                konserSec.Properties.DataSource = db.Konserler
                    .Where(k => k.SanatciId == _sanatciId)
                    .OrderBy(k => k.KonserTarihi)
                    .ToList();
                Yenile();
            }
            catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Yükleme hatası"); }
        };

        konserSec.EditValueChanged += (_, _) => KonserSecimiDegisti();
        limit.EditValueChanged += (_, _) =>
        {
            if (_settingControls || _loadedConcertId is null) return;
            _limitDirty = true;
            limitKaydet.Enabled = true;
            limitVazgec.Enabled = true;
        };
        limitKaydet.Click += (_, _) => LimitKaydet();
        limitVazgec.Click += (_, _) => LimitVazgec();
        yenile.Click += (_, _) =>
        {
            if (_limitDirty)
            {
                XtraMessageBox.Show("Kaydedilmemiş şarkı limiti değişikliği var. Yenilemeden önce Kaydet veya Vazgeç'i seçin.", "Kaydedilmemiş değişiklik");
                return;
            }
            Yenile();
        };
        optimize.Click += async (_, _) => await OptimizeAsync();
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
    }

    private void KonserSecimiDegisti()
    {
        if (_settingControls) return;
        if (_limitDirty)
        {
            _settingControls = true;
            konserSec.EditValue = _loadedConcertId;
            _settingControls = false;
            XtraMessageBox.Show("Konser değiştirmeden önce şarkı limiti değişikliğini Kaydet veya Vazgeç ile sonuçlandırın.", "Kaydedilmemiş değişiklik");
            return;
        }
        Yenile();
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
    private async void SifreDegistir(){try{using var dialog=new SifreDegistirmeDialog();var owner=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f is FrmGiris);if(dialog.ShowDialog(owner)!=DialogResult.OK)return;await using var db=new KonserDbContext(_options);var changed=await new SanatciSifreDegistirmeServisi(db).SifreDegistirAsync(_sanatciId,dialog.EskiSifre,dialog.YeniSifre,dialog.TekrarSifre);if(!changed.Basarili){XtraMessageBox.Show(changed.Mesaj,"Şifre değiştirilemedi");return;}Program.BiletPdfGuncelle(_options);XtraMessageBox.Show("Şifreniz değiştirildi ve bilet PDF'si yenilendi.","İşlem tamamlandı");}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Şifre değiştirilemedi");}}
    private void Yenile(bool sessiz = false)
    {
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
            _limitDirty = false;
            limit.Enabled = concert is not null;
            limitKaydet.Enabled = false;
            limitVazgec.Enabled = false;
            if (concert is not null) limit.Value = concert.MaxSetlistSarkiSayisi;
            else limit.Value = 15;
            _settingControls = false;

            if (concert is null)
            {
                grid.DataSource = Array.Empty<object>();
                biletDurumu.Text = "";
                return;
            }

            var ticketSummary = new KonserBiletDurumuServisi(db).BuKonserIcinGetir(concert.Id);
            biletDurumu.Text = $"Biletler: {ticketSummary.AktifBiletSayisi:N0}   ·   Oy kullanan: {ticketSummary.OyKullananBiletSayisi:N0}   ·   Bekleyen: {ticketSummary.BekleyenBiletSayisi:N0}";

            var setlistManager = new SetlistYoneticisi(db);
            var setlist = setlistManager.DinamikSetlistGetir(concert);
            var voteCounts = setlistManager.OySayilariniGetir(concert);
            setlistSure.Text = $"Setlist toplam şarkı süresi: {SetlistSureHesaplayici.Formatla(SetlistSureHesaplayici.ToplamSaniye(setlist))}";
            grid.DataSource = setlist.Select(s => new { s.Id, s.Ad, s.Tur, Tip = s is CoverSarki ? "Cover" : "Orijinal", Sure = s.SureFormatliGetir(), Oy = voteCounts.GetValueOrDefault(s.Id) }).ToList();
            GridBasliklariniDuzenle(view, oySayisiVar: true);
            if (focusedRowId is not null)
            {
                var restoredRow = view.LocateByValue("Id", focusedRowId.Value);
                if (restoredRow >= 0) view.FocusedRowHandle = restoredRow;
            }
            if (setlist.Count > 0) view.TopRowIndex = Math.Clamp(previousTopRow, 0, setlist.Count - 1);
            view.BestFitColumns();
            RepertuvarView.BestFitColumns();
        }
        catch (Exception ex)
        {
            _settingControls = false;
            if (sessiz) System.Diagnostics.Trace.TraceWarning($"Otomatik setlist yenilemesi başarısız: {ex}");
            else XtraMessageBox.Show(ex.Message, "Setlist yenilenemedi");
        }
    }
    private static void GridBasliklariniDuzenle(GridView gridView, bool oySayisiVar)
    {
        gridView.Columns["Id"].Visible = false;
        gridView.Columns["Ad"].Caption = "Şarkı";
        gridView.Columns["Tur"].Caption = "Tür";
        gridView.Columns["Tip"].Caption = "Kayıt türü";
        gridView.Columns["Sure"].Caption = "Süre";
        if (oySayisiVar) gridView.Columns["Oy"].Caption = "Oy";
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
            output.Text = await Program.AiServisi().SetlistOptimizeEtAsync(concert, songs);
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "AI hatası"); }
    });

    private Task CoverOnerAsync() => AiIstekCalistirAsync(async () =>
    {
        try
        {
            using var db = new KonserDbContext(_options);
            var artist = db.Sanatcilar.Include(x => x.Sarkilar).Single(x => x.Id == _sanatciId);
            output.Text = await Program.AiServisi().CoverOnerisiGetirAsync(artist);
            tabs.SelectedTabPageIndex = 0;
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "AI hatası"); }
    });

    private async Task AiIstekCalistirAsync(Func<Task> request)
    {
        if (_aiRequestRunning) return;
        _aiRequestRunning = true;
        optimize.Enabled = false;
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
                cover.Enabled = true;
            }
        }
    }
    private void SarkiEkle(){try{var ad=XtraInputBox.Show("Şarkı adı","Repertuvara ekle","");if(string.IsNullOrWhiteSpace(ad))return;var sureMetni=XtraInputBox.Show("Şarkı süresi (dakika:saniye, ör. 4:12)","Repertuvara ekle","3:30");if(!TimeSpan.TryParseExact(sureMetni?.Trim(),@"m\:ss",System.Globalization.CultureInfo.InvariantCulture,out var sure)||sure<=TimeSpan.Zero)throw new InvalidOperationException("Süreyi dakika:saniye biçiminde girin; örnek: 4:12.");var sureSaniye=checked((int)sure.TotalSeconds);var isCover=XtraMessageBox.Show("Bu kayıt bir cover mı?","Şarkı türü",System.Windows.Forms.MessageBoxButtons.YesNo)==System.Windows.Forms.DialogResult.Yes;using var db=new KonserDbContext(_options);var tur=db.Sanatcilar.Find(_sanatciId)!.Tur;if(isCover){var orig=XtraInputBox.Show("Orijinal sanatçı","Cover bilgisi","");var not=XtraInputBox.Show("Düzenleme notu","Cover bilgisi","");if(string.IsNullOrWhiteSpace(orig)||string.IsNullOrWhiteSpace(not))throw new InvalidOperationException("Cover sanatçısı ve düzenleme notu zorunludur.");db.Sarkilar.Add(new CoverSarki{Ad=ad,Tur=tur,SanatciId=_sanatciId,SureSaniye=sureSaniye,OrijinalSanatci=orig,DuzenlemeNotu=not});}else db.Sarkilar.Add(new OrijinalSarki{Ad=ad,Tur=tur,SanatciId=_sanatciId,SureSaniye=sureSaniye});db.SaveChanges();Yenile();}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Kayıt eklenemedi");}}
    private async void SarkiSil(){try{var row=RepertuvarView.GetFocusedRowCellValue("Id");if(row is null)return;if(XtraMessageBox.Show("Seçili şarkıyı repertuvardan silmek istiyor musunuz?","Şarkıyı sil",System.Windows.Forms.MessageBoxButtons.YesNo,System.Windows.Forms.MessageBoxIcon.Question)!=System.Windows.Forms.DialogResult.Yes)return;using var db=new KonserDbContext(_options);await new RepertuvarYonetimServisi(db).SarkiSilAsync(_sanatciId,Convert.ToInt32(row));Yenile();}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Silme hatası");}}
    private async void SarkiDuzenle(){try{var row=RepertuvarView.GetFocusedRowCellValue("Id");if(row is null)return;using var db=new KonserDbContext(_options);var s=db.Sarkilar.SingleOrDefault(x=>x.Id==Convert.ToInt32(row)&&x.SanatciId==_sanatciId);if(s is null)return;var ad=XtraInputBox.Show("Şarkı adı","Şarkıyı düzenle",s.Ad);if(string.IsNullOrWhiteSpace(ad))return;var sureMetni=XtraInputBox.Show("Şarkı süresi (dakika:saniye)","Şarkıyı düzenle",s.SureFormatliGetir());if(!TimeSpan.TryParseExact(sureMetni?.Trim(),@"m\:ss",System.Globalization.CultureInfo.InvariantCulture,out var sure)||sure<=TimeSpan.Zero)throw new InvalidOperationException("Süreyi dakika:saniye biçiminde girin; örnek: 4:12.");await new RepertuvarYonetimServisi(db).SarkiBilgisiGuncelleAsync(_sanatciId,s.Id,ad,checked((int)sure.TotalSeconds));Yenile();}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Güncelleme hatası");}}
    private void DisariAktar(bool toPdf){try{using var dialog=new SaveFileDialog{Filter=toPdf?"PDF (*.pdf)|*.pdf":"Excel (*.xlsx)|*.xlsx",FileName="setlist"};if(dialog.ShowDialog()!=DialogResult.OK)return;if(toPdf)view.ExportToPdf(dialog.FileName);else view.ExportToXlsx(dialog.FileName);}catch(Exception ex){XtraMessageBox.Show(ex.Message,"Dışa aktarma hatası");}}

    private async Task BiletCsvAktarAsync()
    {
        if (konserSec.EditValue is null)
        {
            XtraMessageBox.Show("Önce biletleri bağlayacağınız konseri seçin.", "Konser seçilmedi");
            return;
        }

        try
        {
            using var dialog = new OpenFileDialog { Filter = "CSV dosyası (*.csv)|*.csv|Tüm dosyalar (*.*)|*.*", Title = "Bilet sağlayıcısından alınan seri numaralarını seçin" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (new FileInfo(dialog.FileName).Length > BiletCsvAktarimServisi.EnFazlaCsvBoyutuBayt)
                throw new InvalidOperationException("CSV dosyası en fazla 2 MB olabilir.");
            var csv = await File.ReadAllTextAsync(dialog.FileName);
            await using var db = new KonserDbContext(_options);
            var importer = new BiletCsvAktarimServisi(db);
            var preview = await importer.CsvdenOnizleAsync(_sanatciId, Convert.ToInt32(konserSec.EditValue), csv);
            var answer = XtraMessageBox.Show(
                $"'{Path.GetFileName(dialog.FileName)}' dosyasındaki {preview.BiletSayisi:N0} seri numarası seçili konsere aktarılacak.\n\n" +
                $"Örnekler: {string.Join(", ", preview.OrnekSeriNolari)}\n\n" +
                "Yalnızca yetkili bilet sağlayıcınızdan aldığınız seri numaralarını aktarın. Hatalı veya tekrar eden satır varsa dosyanın tamamı reddedilir.",
                "Biletleri içe aktar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            var imported = await importer.CsvdenAktarAsync(_sanatciId, Convert.ToInt32(konserSec.EditValue), csv);
            var pdfUpdated = Program.BiletPdfGuncelle(_options);
            var pdfStatus = pdfUpdated
                ? "Bilet PDF'si de güncellendi."
                : "Biletler kaydedildi; PDF güncellenemedi. Biletleriniz veritabanında kayıtlıdır. PDF'yi uygulamayı yeniden açarak yenileyin.";
            XtraMessageBox.Show($"{imported:N0} bilet seçili konsere aktarıldı.\n{pdfStatus}", "Aktarım tamamlandı");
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

            var csv = await File.ReadAllTextAsync(dialog.FileName);
            await using var db = new KonserDbContext(_options);
            var service = new BiletIptalCsvServisi(db);
            var concertId = Convert.ToInt32(konserSec.EditValue);
            var preview = await service.CsvdenOnizleAsync(_sanatciId, concertId, csv);
            var answer = XtraMessageBox.Show(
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
        Text = ilkGiris ? "İlk giriş · yeni şifre" : "Şifre değiştir";
        ClientSize = new Size(620, 620);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(9, 12, 27);
        Font = new Font("Segoe UI", 10F);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(30, 24, 30, 24) };
        var brand = MakeLabel("KONSER SETLİST  ·  HESAP GÜVENLİĞİ", new Point(32, 24), new Size(460, 24), 9F, FontStyle.Bold, Color.FromArgb(246, 167, 205));
        var title = MakeLabel(ilkGiris ? "İlk şifreni belirle" : "Şifreni yenile", new Point(32, 61), new Size(470, 40), 22F, FontStyle.Bold, Color.White);
        var subtitle = MakeLabel(
            ilkGiris ? "Hesabını korumak için yeni ve kişisel bir şifre oluştur." : "Yeni şifreni belirleyerek hesabının güvenliğini koru.",
            new Point(34, 108), new Size(470, 34), 10.5F, FontStyle.Regular, Color.FromArgb(203, 205, 225));
        var close = new SimpleButton
        {
            Text = "×",
            Size = new Size(38, 36),
            Location = new Point(492, 18),
            DialogResult = DialogResult.Cancel,
            Appearance = { BackColor = Color.FromArgb(45, 40, 68), ForeColor = Color.White, Font = new Font("Segoe UI", 19F) }
        };
        close.Appearance.Options.UseBackColor = true;
        close.Appearance.Options.UseForeColor = true;
        close.Appearance.Options.UseFont = true;

        var oldLabel = MakeLabel("Başlangıç / mevcut şifre", new Point(34, 157), new Size(470, 21), 9.5F, FontStyle.Bold, Color.FromArgb(218, 216, 235));
        ConfigurePasswordEditor(eski, new Point(32, 182));
        var newLabel = MakeLabel("Yeni şifre  ·  en az 8 karakter", new Point(34, 237), new Size(470, 21), 9.5F, FontStyle.Bold, Color.FromArgb(218, 216, 235));
        ConfigurePasswordEditor(yeni, new Point(32, 262));
        var repeatLabel = MakeLabel("Yeni şifreyi tekrar yaz", new Point(34, 317), new Size(470, 21), 9.5F, FontStyle.Bold, Color.FromArgb(218, 216, 235));
        ConfigurePasswordEditor(tekrar, new Point(32, 342));
        var info = MakeLabel(
            ilkGiris ? "İlk girişte bu değişikliği yapmadan yönetim paneline geçemezsin." : "Şifren en az 8 karakter olmalı. Yeni şifreni onaylamak için iki alana da aynı şekilde yaz.",
            new Point(34, 402), new Size(468, 48), 9.5F, FontStyle.Regular, Color.FromArgb(196, 190, 221));

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };
        var ok = new SimpleButton
        {
            Text = "Şifreyi kaydet",
            Size = new Size(142, 42),
            DialogResult = DialogResult.OK,
            Appearance = { BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) }
        };
        ok.Appearance.Options.UseBackColor = true;
        ok.Appearance.Options.UseForeColor = true;
        ok.Appearance.Options.UseFont = true;
        var cancel = new SimpleButton
        {
            Text = "Vazgeç",
            Size = new Size(112, 42),
            DialogResult = DialogResult.Cancel,
            Appearance = { BackColor = Color.FromArgb(61, 52, 96), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) }
        };
        cancel.Appearance.Options.UseBackColor = true;
        cancel.Appearance.Options.UseForeColor = true;
        cancel.Appearance.Options.UseFont = true;
        actions.Controls.Add(ok);
        actions.Controls.Add(cancel);

        card.Controls.AddRange([brand, title, subtitle, close, oldLabel, eski, newLabel, yeni, repeatLabel, tekrar, info, actions]);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
        AcceptButton = ok;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }

    private static LabelControl MakeLabel(string text, Point location, Size size, float fontSize, FontStyle fontStyle, Color color)
    {
        var label = new LabelControl
        {
            Text = text,
            Location = location,
            Size = size,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", fontSize, fontStyle), ForeColor = color }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }

    private static void ConfigurePasswordEditor(TextEdit editor, Point location)
    {
        editor.Location = location;
        editor.Size = new Size(468, 38);
        editor.Properties.UseSystemPasswordChar = true;
    }
}
