using System.Net.Http;
using DevExpress.XtraEditors;
using DevExpress.XtraPrinting.BarCode;

namespace KonserSetlist.UI;

/// <summary>
/// Sanatçı panelinden açılan, seçili konserin telefonla oylama QR kodunu gösteren pencere.
/// QR yalnız oylama sayfasının adresini taşır; seyirci oy vermek için yine bilet seri numarasını girer.
/// </summary>
internal sealed class OylamaQrDialog : XtraForm
{
    private readonly Uri _adres;
    private readonly LabelControl _durum;

    public OylamaQrDialog(Uri adres, string konserAdi, string? oylamaUyarisi)
    {
        _adres = adres;
        Text = "Telefonla oylama";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(560, 720);
        MinimumSize = new Size(560, 720);
        MaximumSize = new Size(560, 720);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var brand = MakeLabel("ÇAL BAKALIM  ·  TELEFONLA OYLAMA", new Point(32, 24), new Size(420, 24), 9F, FontStyle.Bold, Color.FromArgb(215, 38, 30));
        var heading = MakeLabel(konserAdi, new Point(32, 56), new Size(460, 40), 18F, FontStyle.Bold, Color.FromArgb(20, 20, 20));
        var info = MakeLabel(
            "Seyirci QR kodu telefon kamerasıyla okutur ve biletindeki seri numarasını girer. Telefon bu bilgisayarla aynı Wi-Fi ağında olmalı.",
            new Point(32, 104), new Size(460, 48), 10F, FontStyle.Regular, Color.FromArgb(80, 80, 80));
        info.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        info.Appearance.Options.UseTextOptions = true;

        var close = new SimpleButton
        {
            Text = "",
            Size = new Size(36, 34),
            Location = new Point(472, 16),
            DialogResult = DialogResult.Cancel,
            Appearance = { BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        UiTheme.SetSvgIcon(close, "svgimages/outlook%20inspired/close.svg", new Size(18, 18));
        close.Appearance.Options.UseBackColor = true;
        close.Appearance.Options.UseForeColor = true;

        var qr = new BarCodeControl
        {
            Location = new Point(96, 168),
            Size = new Size(320, 320),
            Text = adres.AbsoluteUri,
            ShowText = false,
            AutoModule = true,
            Padding = new Padding(16),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Symbology = new QRCodeGenerator
            {
                CompactionMode = QRCodeCompactionMode.Byte,
                ErrorCorrectionLevel = QRCodeErrorCorrectionLevel.M,
                Version = QRCodeVersion.AutoVersion
            }
        };

        var adresKutusu = new TextEdit
        {
            Location = new Point(32, 504),
            Size = new Size(460, 40),
            Text = adres.AbsoluteUri
        };
        adresKutusu.Properties.ReadOnly = true;

        _durum = MakeLabel(
            oylamaUyarisi is null ? "Sunucu kontrol ediliyor…" : $"{oylamaUyarisi} Seyirciler sayfayı açabilir ama oy gönderemez.",
            new Point(32, 552), new Size(460, 64), 9.5F, FontStyle.Regular, oylamaUyarisi is null ? Color.FromArgb(80, 80, 80) : Color.FromArgb(215, 38, 30));
        _durum.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _durum.Appearance.Options.UseTextOptions = true;

        var actions = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };
        var kopyala = MakeButton("Adresi kopyala", Color.FromArgb(215, 38, 30), Color.White, 160);
        var kapat = MakeButton("Kapat", Color.FromArgb(244, 241, 236), Color.FromArgb(20, 20, 20), 112);
        kapat.DialogResult = DialogResult.Cancel;
        kopyala.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(_adres.AbsoluteUri);
                kopyala.Text = "Kopyalandı";
            }
            catch (System.Runtime.InteropServices.ExternalException) { kopyala.Text = "Kopyalanamadı"; }
        };
        actions.Controls.Add(kopyala);
        actions.Controls.Add(kapat);
        void LayoutActions()
        {
            kapat.Location = new Point(actions.ClientSize.Width - kapat.Width - 8, 8);
            kopyala.Location = new Point(kapat.Left - kopyala.Width - 8, 8);
        }
        actions.Resize += (_, _) => LayoutActions();
        LayoutActions();

        card.Controls.AddRange([brand, heading, info, close, qr, adresKutusu, _durum, actions]);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
        CancelButton = kapat;
        UiTheme.ApplyRoundedWindowCorners(this);
        UiTheme.Apply(this);

        // QR, koyu temada da kameranın okuyabileceği beyaz zemin üzerinde siyah kalmalı.
        qr.BackColor = Color.White;
        qr.ForeColor = Color.Black;

        if (oylamaUyarisi is null) Shown += async (_, _) => await SunucuyuDenetleAsync();
    }

    private async Task SunucuyuDenetleAsync()
    {
        string mesaj;
        var hazir = false;
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            using var response = await client.GetAsync(new Uri(_adres, "/health"));
            hazir = response.IsSuccessStatusCode;
            mesaj = hazir
                ? "Sunucu hazır. Telefon sayfayı açamazsa Windows Güvenlik Duvarı'nda ‘Özel ağ’ izni verin veya telefonun hotspot'una bağlanın."
                : "Oylama sunucusu beklenmeyen yanıt verdi. Uygulamayı kapatıp yeniden açın.";
        }
        catch (HttpRequestException) { mesaj = "Oylama sunucusu bu adreste yanıt vermiyor. Uygulamayı kapatıp yeniden açın; masaüstü oylaması etkilenmez."; }
        catch (TaskCanceledException) { mesaj = "Oylama sunucusu zamanında yanıt vermedi. Ağ bağlantısını kontrol edin; masaüstü oylaması etkilenmez."; }
        if (IsDisposed) return;
        _durum.Text = mesaj;
        _durum.Appearance.ForeColor = hazir ? Color.FromArgb(80, 80, 80) : Color.FromArgb(215, 38, 30);
    }

    private static SimpleButton MakeButton(string text, Color back, Color fore, int width)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, 40) };
        button.Appearance.BackColor = back;
        button.Appearance.ForeColor = fore;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        return button;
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
}
