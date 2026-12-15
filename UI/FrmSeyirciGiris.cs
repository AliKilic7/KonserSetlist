using DevExpress.XtraEditors;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public partial class FrmSeyirciGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSeyirciGiris(DbContextOptions<KonserDbContext> options)
    {
        _options = options;
        InitializeComponent();
        UiTheme.Apply(this);
        AcceptButton = null;
        girisBtn.NotifyDefault(false);
        girisBtn.Click += async (_, _) => await BiletleGirAsync();
        geriBtn.Click += (_, _) => BackRequested?.Invoke();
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

    private async Task BiletleGirAsync()
    {
        try
        {
            using var db = new KonserDbContext(_options);
            var serial = seriNo.Text.Trim().ToUpperInvariant();
            var ticket = await new BiletBulmaServisi(db).SeriNoIleGetirAsync(serial);
            if (ticket is null)
            {
                XtraMessageBox.Show("Bu seri numarasına ait bilet bulunamadı.", "Geçersiz bilet");
                return;
            }
            if (ticket.GecersizMi || ticket.Konser?.KonserTarihi.Date < DateTime.Today)
            {
                XtraMessageBox.Show("Bu konserin tarihi geçti. Bu bilet seri numarası artık oy vermek için kullanılamaz.", "Bilet süresi doldu");
                return;
            }
            if (ticket.Konser is { OylamaAcikMi: false })
            {
                XtraMessageBox.Show("Bu konser için oylama şu anda kapalı. Lütfen sanatçının oylamayı açmasını bekleyin.", "Oylama kapalı");
                return;
            }
            if (ticket.OyKullanildiMi)
            {
                XtraMessageBox.Show("Bu biletle daha önce oy kullanılmış.", "Oy hakkı kullanıldı");
                return;
            }
            NavigateToPage?.Invoke(new FrmSeyirciOylama(_options, ticket.Id));
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Seyirci girişi hatası"); }
    }
}
