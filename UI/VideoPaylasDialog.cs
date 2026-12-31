using System.IO;
using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

/// <summary>Upload form of the videos page. It uploads by itself, so a failed upload keeps what was typed.</summary>
internal sealed class VideoPaylasDialog : XtraForm
{
    private const long EnBuyukBoyut = 40L * 1024 * 1024;
    private readonly MemberSession _session;
    private readonly IReadOnlyList<CommunityConcert> _concerts;
    private readonly TextEdit _title = new();
    private readonly ComboBoxEdit _concert = new();
    private readonly LabelControl _status = SayfaDuzeni.Not("MP4, MOV veya WEBM · en fazla 40 MB");
    private readonly SimpleButton _choose = new() { Text = "Video dosyası seç" };
    private readonly SimpleButton _send = new() { Text = "Videoyu paylaş", Width = 176 };
    private CancellationTokenSource? _upload;
    private string? _filePath;

    public CommunityUploadResult? Sonuc { get; private set; }

    public VideoPaylasDialog(MemberSession session, IReadOnlyList<CommunityConcert> concerts)
    {
        _session = session;
        _concerts = concerts;
        _title.Properties.MaxLength = 120;
        _title.Properties.NullValuePrompt = "Sahnedeki anı kısaca anlat";
        _title.Properties.NullValuePromptShowForEmptyValue = true;
        _concert.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _concert.Properties.Items.Add("Konser seçme");
        _concert.Properties.Items.AddRange(concerts.Select(x => $"{x.Artist} · {x.Name}").ToArray());
        _concert.SelectedIndex = 0;
        SayfaDuzeni.Ikincil(_choose);
        UiTheme.SetSvgIcon(_choose, "svgimages/outlook%20inspired/glyph_video.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        _choose.Click += (_, _) => DosyaSec();
        _status.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.NoWrap;
        var cancel = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Vazgeç", Width = 112, DialogResult = DialogResult.Cancel });
        SayfaDuzeni.Birincil(_send);
        _send.Click += async (_, _) => await YukleAsync();
        KucukDialog.Kur(this, "Video paylaş", 560)
            .Ekle(SayfaDuzeni.Baslik("Video paylaş", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Konserden bir anı toplulukla paylaş. Bilet seri numarası gerekmez."), SayfaDuzeni.Bosluk1)
            .Alan("Video dosyası", _choose)
            .Ekle(_status, SayfaDuzeni.Bosluk1, 20)
            .Alan("Video başlığı", _title)
            .Alan("Konser (isteğe bağlı)", _concert)
            .Ekle(SayfaDuzeni.Not("Videon, yapay zekâ ve yönetici incelemesinden sonra yayınlanır."), SayfaDuzeni.Bosluk2)
            .Ekle(KucukDialog.Eylemler(cancel, _send), SayfaDuzeni.Bosluk3, SayfaDuzeni.IkincilButonYuksekligi)
            .Yerlestir();
        AcceptButton = _send;
        CancelButton = cancel;
        UiTheme.Apply(this);
    }

    private void DosyaSec()
    {
        using var dialog = new OpenFileDialog { Title = "Konser videosu seç", Filter = "Video (*.mp4;*.mov;*.webm)|*.mp4;*.mov;*.webm", CheckFileExists = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (new FileInfo(dialog.FileName).Length > EnBuyukBoyut) { KonserMesajKutusu.Show("Video en fazla 40 MB olabilir.", "Dosya çok büyük"); return; }
        _filePath = dialog.FileName;
        _choose.Text = "Başka dosya seç";
        _status.Text = $"Seçilen dosya: {Path.GetFileName(_filePath)}";
        _status.ToolTip = _filePath;
    }

    private async Task YukleAsync()
    {
        if (_upload is not null) return;
        if (string.IsNullOrEmpty(_filePath) || !File.Exists(_filePath)) { KonserMesajKutusu.Show("Önce bir video dosyası seç.", "Video dosyası gerekli"); return; }
        var title = _title.Text?.Trim() ?? "";
        if (title.Length < 3) { KonserMesajKutusu.Show("Video başlığı en az 3 karakter olmalı.", "Başlık gerekli"); _title.Focus(); return; }
        if (new FileInfo(_filePath).Length > EnBuyukBoyut) { KonserMesajKutusu.Show("Video en fazla 40 MB olabilir.", "Dosya çok büyük"); return; }
        var concertId = _concert.SelectedIndex > 0 ? _concerts.ElementAtOrDefault(_concert.SelectedIndex - 1)?.Id : null;
        var upload = _upload = new CancellationTokenSource();
        try
        {
            Mesgul(true);
            Sonuc = await CommunityApiClient.UploadVideoAsync(_session, title, concertId, _filePath, true, upload.Token);
        }
        catch (OperationCanceledException) when (upload.IsCancellationRequested) { }
        catch (Exception ex) { KonserMesajKutusu.Show(ex.Message, "Video yüklenemedi"); }
        finally
        {
            _upload = null;
            upload.Dispose();
            Mesgul(false);
        }
        if (Sonuc is not null) DialogResult = DialogResult.OK;
    }

    private void Mesgul(bool busy)
    {
        UseWaitCursor = busy;
        _send.Enabled = _choose.Enabled = _title.Enabled = _concert.Enabled = !busy;
        _send.Text = busy ? "Yükleniyor…" : "Videoyu paylaş";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // "Vazgeç" during an upload stops the upload first; the form stays filled in.
        if (_upload is { } upload)
        {
            upload.Cancel();
            e.Cancel = true;
            DialogResult = DialogResult.None;
        }
        base.OnFormClosing(e);
    }
}
