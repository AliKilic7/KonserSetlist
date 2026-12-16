using DevExpress.XtraEditors;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public partial class FrmSeyirciGiris : XtraForm
{
    private sealed record AktifKonserSatiri(int Id, string Etiket);

    // Shared across page instances so going back and reopening the page does not reset the limit.
    private static readonly GirisDenemeSiniri SeriDenemeSiniri = new();

    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int? _selectedConcertId;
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
        try
        {
            if (konserSec.EditValue is not int selectedConcertId)
            {
                XtraMessageBox.Show("Önce oylaması açık konseri seç.", "Konser seçilmedi");
                konserSec.Focus();
                return;
            }

            if (SeriDenemeSiniri.KalanBekleme is { } wait && wait > TimeSpan.Zero)
            {
                XtraMessageBox.Show(GirisDenemeSiniri.BeklemeMesaji(wait), "Lütfen bekleyin");
                return;
            }

            using var db = new KonserDbContext(_options);
            var serial = seriNo.Text.Trim().ToUpperInvariant();
            var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(serial);
            if (ticket is null)
            {
                SeriDenemeSiniri.HataKaydet();
                XtraMessageBox.Show("Bu seri numarasına ait bilet bulunamadı.", "Geçersiz bilet");
                return;
            }
            if (ticket.KonserId != selectedConcertId)
            {
                SeriDenemeSiniri.HataKaydet();
                XtraMessageBox.Show("Bu bilet seçtiğin konsere ait değil. Biletindeki seri numarasını ve konser seçimini kontrol et.", "Konser eşleşmedi");
                return;
            }
            SeriDenemeSiniri.BasariKaydet();
            if (ticket.GecersizMi && ticket.Konser?.KonserTarihi.Date >= DateTime.Today)
            {
                XtraMessageBox.Show("Bu seri numarası artık geçerli değil; bilet iptal edilmiş ya da yenilenmiş olabilir. Demo biletleri için güncel bilet PDF'indeki seri numarasını kullan.", "Bilet geçersiz");
                return;
            }
            if (ticket.GecersizMi || ticket.Konser?.KonserTarihi.Date < DateTime.Today)
            {
                XtraMessageBox.Show("Bu konserin tarihi geçti. Bu bilet seri numarası artık oy vermek için kullanılamaz.", "Bilet süresi doldu");
                return;
            }
            if (ticket.Konser is { } concert && OylamaZamanPenceresi.MesajGetir(concert, DateTime.UtcNow) is { } votingMessage)
            {
                XtraMessageBox.Show(votingMessage, "Oylama durumu");
                return;
            }
            if (ticket.OyKullanildiMi)
            {
                XtraMessageBox.Show("Bu biletle daha önce oy kullanılmış.", "Oy hakkı kullanıldı");
                return;
            }
            NavigateToPage?.Invoke(new FrmSeyirciOylama(_options, ticket.Id, serial));
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Seyirci girişi hatası"); }
    }
}
