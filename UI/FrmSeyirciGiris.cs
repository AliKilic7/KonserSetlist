using DevExpress.XtraEditors;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public partial class FrmSeyirciGiris : XtraForm
{
    private sealed record AktifKonserSatiri(int Id, string Etiket);

    // Shared across page instances so going back and reopening the page does not reset the limit.
    private static readonly GirisDenemeSiniri SeriDenemeSiniri = new();

    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int? _selectedConcertId;
    private bool _dogrulaniyor;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSeyirciGiris(DbContextOptions<KonserDbContext> options, int? selectedConcertId = null)
    {
        _options = options;
        _selectedConcertId = selectedConcertId;
        InitializeComponent();
        UiTheme.Apply(this);
        AcceptButton = null;
        girisBtn.NotifyDefault(false);
        girisBtn.Click += async (_, _) => await BiletleGirAsync();
        // Back lives in the app's top bar; Esc keeps the keyboard shortcut.
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape) return;
            e.Handled = true;
            BackRequested?.Invoke();
        };
        Load += (_, _) => KonserleriYukle();
        seriNo.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.V || e.Shift && e.KeyCode == Keys.Insert)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        var pastedSerial = new string(Clipboard.GetText()
                            .Where(character => !char.IsWhiteSpace(character))
                            .ToArray());
                        if (!string.IsNullOrEmpty(pastedSerial))
                            seriNo.SelectedText = pastedSerial;
                    }
                }
                catch (Exception ex)
                {
                    XtraMessageBox.Show($"Panodan seri numarası yapıştırılamadı: {ex.Message}", "Yapıştırma hatası");
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                _ = BiletleGirAsync();
            }
        };
    }

    private void KonserleriYukle()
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
                .Select(concert => new AktifKonserSatiri(
                    concert.Id,
                    $"{concert.Sanatci?.Ad ?? "Sanatçı"} · {concert.KonserAdi} · {concert.Mekan} · {concert.KonserTarihi:dd.MM.yyyy}"))
                .ToList();

            konserSec.Properties.DataSource = concerts;
            if (_selectedConcertId is int selectedId && concerts.Any(item => item.Id == selectedId))
                konserSec.EditValue = selectedId;
            konserSec.Properties.NullText = concerts.Count == 0
                ? "Şu anda açık oylama yok"
                : "Oylaması açık konseri seçin";
            girisBtn.Enabled = concerts.Count > 0;
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Konserler yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            girisBtn.Enabled = false;
        }
    }

    private async Task BiletleGirAsync()
    {
        if (_dogrulaniyor) return;
        if (konserSec.EditValue is not int selectedConcertId)
        {
            XtraMessageBox.Show("Önce oylaması açık konseri seç.", "Konser seçilmedi");
            konserSec.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(seriNo.Text))
        {
            XtraMessageBox.Show("Biletindeki seri numarasını gir.", "Seri numarası gerekli");
            seriNo.Focus();
            return;
        }

        try
        {
            if (SeriDenemeSiniri.KalanBekleme is { } wait && wait > TimeSpan.Zero)
            {
                XtraMessageBox.Show(GirisDenemeSiniri.BeklemeMesaji(wait), "Lütfen bekleyin");
                return;
            }

            _dogrulaniyor = true;
            girisBtn.Enabled = false;
            UseWaitCursor = true;
            // Bilet doğrulama ve oy, IOyKanali üzerinden yürür: önce API, API'ye ulaşılamazsa yerel veritabanı.
            var kanal = BackendApiClient.SeyirciOyKanaliOlustur(_options);
            OyOturumu oturum;
            try
            {
                oturum = await kanal.BiletDogrulaAsync(selectedConcertId, seriNo.Text);
            }
            catch (BiletDogrulanamadiException)
            {
                // API tüm red nedenleri için aynı genel mesajı döndürdüğünden her reddedilen deneme sayılır.
                SeriDenemeSiniri.HataKaydet();
                throw;
            }
            SeriDenemeSiniri.BasariKaydet();
            if (oturum.YedekKanalKullanildi)
                XtraMessageBox.Show("Oy sunucusuna şu anda ulaşılamıyor. Oyun bu bilgisayardaki veritabanına kaydedilecek.", "Yerel veritabanı kullanılıyor");
            NavigateToPage?.Invoke(new FrmSeyirciOylama(_options, kanal, oturum));
        }
        catch (BiletDogrulanamadiException ex) { XtraMessageBox.Show(ex.Message, "Bilet doğrulanamadı"); }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Seyirci girişi hatası"); }
        finally
        {
            _dogrulaniyor = false;
            UseWaitCursor = false;
            if (!IsDisposed) girisBtn.Enabled = konserSec.Properties.DataSource is System.Collections.ICollection { Count: > 0 };
        }
    }
}
