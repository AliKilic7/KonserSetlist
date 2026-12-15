using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;

namespace KonserSetlist.UI;

public partial class FrmSeyirciOylama : XtraForm
{
    private sealed record SarkiSatiri(int Id, string Ad, string Sure, string Tur, string KayitTuru);

    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int _biletId;
    private Konser? _konser;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSeyirciOylama(DbContextOptions<KonserDbContext> options, int biletId)
    {
        _options = options;
        _biletId = biletId;
        InitializeComponent();
        UiTheme.Apply(this);

        Load += (_, _) => Yukle();
        view.SelectionChanged += (_, _) => SecimDurumunuGuncelle();
        gonder.Click += async (_, _) => await OyVerAsync();
    }

    private void Yukle()
    {
        try
        {
            using var db = new KonserDbContext(_options);
            var ticket = db.Biletler
                .Include(item => item.Konser!)
                .ThenInclude(concert => concert.Sanatci)
                .Single(item => item.Id == _biletId);

            _konser = ticket.Konser
                ?? throw new InvalidOperationException("Biletin bağlı olduğu konser bulunamadı.");

            konserBaslik.Text = _konser.KonserAdi;
            konserDetay.Text = $"{_konser.Sanatci?.Ad}  ·  {_konser.Mekan}  ·  {_konser.KonserTarihi:dd.MM.yyyy}  ·  En fazla {_konser.MaxSetlistSarkiSayisi} şarkı seçebilirsin";

            var songs = db.Sarkilar
                .AsNoTracking()
                .Where(song => song.SanatciId == _konser.SanatciId)
                .ToList()
                .Select(song => new SarkiSatiri(
                    song.Id,
                    song.Ad,
                    song.SureFormatliGetir(),
                    song.Tur,
                    song is CoverSarki ? "Cover" : "Orijinal"))
                .OrderBy(song => song.Ad)
                .ToList();

            grid.DataSource = songs;
            view.Columns[nameof(SarkiSatiri.Id)].Visible = false;
            view.Columns[nameof(SarkiSatiri.Ad)].Caption = "Şarkı";
            view.Columns[nameof(SarkiSatiri.Sure)].Caption = "Süre";
            view.Columns[nameof(SarkiSatiri.Tur)].Caption = "Tür";
            view.Columns[nameof(SarkiSatiri.KayitTuru)].Caption = "Kayıt türü";
            view.BestFitColumns();
            SecimDurumunuGuncelle();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Oylama yüklenemedi");
        }
    }

    private void SecimDurumunuGuncelle()
    {
        var count = view.GetSelectedRows().Length;
        var limit = _konser?.MaxSetlistSarkiSayisi ?? 0;
        secimBilgisi.Text = count > limit
            ? $"{count} / {limit} şarkı · Limiti aşan seçimi azalt"
            : $"{count} / {limit} şarkı seçildi";
        secimBilgisi.Appearance.ForeColor = count > limit
            ? Color.FromArgb(255, 190, 112)
            : Color.White;
        secimBilgisi.Appearance.Options.UseForeColor = true;
        gonder.Enabled = Business.OylamaSecimDurumu.GonderilebilirMi(count, limit);
    }

    private async Task OyVerAsync()
    {
        try
        {
            var selectedSongIds = view.GetSelectedRows()
                .Select(row => Convert.ToInt32(view.GetRowCellValue(row, nameof(SarkiSatiri.Id))))
                .Distinct()
                .ToList();

            if (selectedSongIds.Count == 0)
            {
                XtraMessageBox.Show("Oy vermek için en az bir şarkı seç.", "Şarkı seçilmedi");
                return;
            }

            var confirmation = XtraMessageBox.Show(
                $"{selectedSongIds.Count} şarkı için oyunuzu göndermek üzeresiniz. Bu biletle yalnızca bir kez oy kullanabilirsiniz. Devam edilsin mi?",
                "Oyları kesinleştir",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirmation != DialogResult.Yes) return;

            gonder.Enabled = false;
            UseWaitCursor = true;
            using var db = new KonserDbContext(_options);
            await new KonserSetlist.Business.OyKullanmaServisi(db)
                .OyVerAsync(_biletId, selectedSongIds);

            Program.BiletPdfGuncelle(_options);
            XtraMessageBox.Show("Oylarınız kaydedildi. Teşekkürler!", "Oylar kaydedildi");
            BackRequested?.Invoke();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Oy kaydedilemedi");
            SecimDurumunuGuncelle();
        }
        finally
        {
            UseWaitCursor = false;
        }
    }
}
