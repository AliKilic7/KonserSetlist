using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using KonserSetlist.DataAccess;
using KonserSetlist.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.IO;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;

namespace KonserSetlist.UI;

public partial class FrmSeyirciOylama : XtraForm
{
    private sealed record SarkiSatiri(int Id, int Sira, string Ad, string Sure, string Tur, string KayitTuru);

    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly IOyKanali _kanal;
    private readonly OyOturumu _oturum;
    private readonly string _biletSeriNo;
    private bool _aiBusy;
    private Dictionary<int, string> _songNames = [];

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSeyirciOylama(DbContextOptions<KonserDbContext> options, IOyKanali kanal, OyOturumu oturum)
    {
        _options = options;
        _kanal = kanal ?? throw new ArgumentNullException(nameof(kanal));
        _oturum = oturum ?? throw new ArgumentNullException(nameof(oturum));
        _biletSeriNo = oturum.SeriNo;
        InitializeComponent();
        UiTheme.Apply(this);

        Load += (_, _) => Yukle();
        view.SelectionChanged += (_, _) =>
        {
            var limit = _oturum.SecimLimiti;
            var selectedRows = view.GetSelectedRows();
            if (selectedRows.Length > limit && selectedRows.Length > 0)
                view.UnselectRow(selectedRows[^1]);
            SecimDurumunuGuncelle();
        };
        gonder.Click += async (_, _) => await OyVerAsync();
        _titleAi!.Click += async (_, _) => await VideoBasligiOnerAsync();
        _songAi!.Click += async (_, _) => await BenzerSarkiOnerAsync();
        _uploadVideo!.Click += async (_, _) => await VideoYukleAsync();
    }

    private async Task VideoBasligiOnerAsync()
    {
        if (_aiBusy) return;
        try
        {
            AiKontrolleriniKilitle(true);
            var suggestions = await BackendApiClient.VideoBaslikOnerileriAsync(_biletSeriNo, _videoTitle!.Text ?? "");
            if (suggestions.Count == 0)
                throw new InvalidOperationException("AI başlık önerisi üretemedi. Başka bir açıklama deneyin.");
            _videoTitle.Text = suggestions[0];
            KonserMesajKutusu.Show("Öneriler:\n\n" + string.Join("\n", suggestions.Select((item, index) => $"{index + 1}. {item}")) + "\n\nİlk öneri başlık alanına yazıldı; istersen düzenleyebilirsin.", "Video başlığı önerileri");
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Başlık önerisi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { AiKontrolleriniKilitle(false); }
    }

    private async Task BenzerSarkiOnerAsync()
    {
        if (_aiBusy) return;
        var selected = SeciliSarkiKimlikleri();
        if (selected.Count == 0)
        {
            KonserMesajKutusu.Show("Önce benzer öneri alabilmemiz için en az bir şarkı seç.", "Şarkı seçilmedi");
            return;
        }
        try
        {
            AiKontrolleriniKilitle(true);
            var suggestions = await BackendApiClient.SarkiOnerileriAsync(_biletSeriNo, selected);
            if (suggestions.Count == 0)
            {
                KonserMesajKutusu.Show("Seçtiklerine uygun başka repertuvar şarkısı bulunamadı.", "Öneri yok");
                return;
            }
            using var dialog = new SarkiOneriDialog(suggestions, _songNames, _oturum.SecimLimiti - selected.Count);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedSongId is not int suggestionId) return;
            if (view.GetSelectedRows().Length >= _oturum.SecimLimiti)
            {
                KonserMesajKutusu.Show("Konser şarkı limitine ulaştın. Öneriyi eklemek için önce listeden bir şarkının işaretini kaldır.", "Seçim limiti dolu");
                return;
            }
            var rowHandle = view.LocateByValue(nameof(SarkiSatiri.Id), suggestionId);
            if (rowHandle >= 0) view.SelectRow(rowHandle);
            SecimDurumunuGuncelle();
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Şarkı önerisi alınamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { AiKontrolleriniKilitle(false); }
    }

    private async Task VideoYukleAsync()
    {
        if (!_videoConsent!.Checked)
        {
            KonserMesajKutusu.Show("Video içeriği, yalnızca güvenlik ön incelemesi için AI hizmetine gönderilir. Devam etmek için bu aktarımı onaylamalısın.", "AI inceleme onayı gerekli");
            return;
        }
        if (string.IsNullOrWhiteSpace(_videoTitle!.Text) || _videoTitle.Text.Trim().Length < 3)
        {
            KonserMesajKutusu.Show("Video için en az 3 karakterli bir başlık gir veya AI'dan öneri al.", "Başlık gerekli");
            return;
        }
        using var dialog = new OpenFileDialog { Title = "Konser videosu seç", Filter = "Video (*.mp4;*.mov;*.webm)|*.mp4;*.mov;*.webm", CheckFileExists = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (new FileInfo(dialog.FileName).Length > 25 * 1024 * 1024)
        {
            KonserMesajKutusu.Show("Video en fazla 25 MB olabilir.", "Dosya çok büyük");
            return;
        }
        try
        {
            AiKontrolleriniKilitle(true);
            var result = await BackendApiClient.VideoYukleAsync(_biletSeriNo, _videoTitle.Text.Trim(), dialog.FileName, true);
            KonserMesajKutusu.Show(result, "Video incelemeye gönderildi");
        }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { AiKontrolleriniKilitle(false); }
    }

    private List<int> SeciliSarkiKimlikleri() => view.GetSelectedRows()
        .Select(row => Convert.ToInt32(view.GetRowCellValue(row, nameof(SarkiSatiri.Id))))
        .Distinct().ToList();

    private void AiKontrolleriniKilitle(bool locked)
    {
        _aiBusy = locked;
        UseWaitCursor = locked;
        _titleAi!.Enabled = !locked;
        _songAi!.Enabled = !locked;
        _uploadVideo!.Enabled = !locked;
    }

    private void Yukle()
    {
        try
        {
            konserBaslik.Text = _oturum.KonserAdi;
            konserDetay.Text = $"{_oturum.SanatciAdi}  ·  {_oturum.Mekan}. En fazla {_oturum.SecimLimiti} şarkı seç; oyun gönderilince değiştirilemez.";

            var songs = _oturum.Sarkilar
                .OrderBy(song => song.Ad)
                .Select((song, index) => new SarkiSatiri(
                    song.Id,
                    index + 1,
                    song.Ad,
                    song.SureFormatli,
                    song.Tur,
                    song.CoverMi ? "Cover" : "Orijinal"))
                .ToList();

            grid.DataSource = songs;
            _songNames = songs.ToDictionary(song => song.Id, song => song.Ad);
            view.Columns[nameof(SarkiSatiri.Id)].Visible = false;
            view.Columns[nameof(SarkiSatiri.Sira)].Caption = "Sıra";
            view.Columns[nameof(SarkiSatiri.Ad)].Caption = "Şarkı";
            view.Columns[nameof(SarkiSatiri.Sure)].Caption = "Süre";
            view.Columns[nameof(SarkiSatiri.Tur)].Caption = "Tür";
            view.Columns[nameof(SarkiSatiri.KayitTuru)].Caption = "Kayıt türü";
            view.BestFitColumns();
            UiTheme.CompactNumericColumns(view);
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
        var limit = _oturum.SecimLimiti;
        secimBilgisi.Text = count > limit
            ? $"{count} / {limit} şarkı · Limiti aşan seçimi azalt"
            : $"{count} / {limit} şarkı seçildi";
        // Theme-aware colors: plain white text was invisible on the light card.
        secimBilgisi.Appearance.ForeColor = count > limit
            ? UiTheme.PrimaryText
            : UiTheme.TextColor;
        secimBilgisi.Appearance.Options.UseForeColor = true;
        gonder.Enabled = count > 0 && count <= limit;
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
            await _kanal.OyGonderAsync(_oturum, selectedSongIds);

            Program.BiletPdfGuncelle(_options);
            XtraMessageBox.Show("Oylarınız kaydedildi. Teşekkürler!", "Oylar kaydedildi");
            BackRequested?.Invoke();
        }
        catch (OyOturumuDolduException ex)
        {
            XtraMessageBox.Show(ex.Message, "Oy oturumu sona erdi");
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
