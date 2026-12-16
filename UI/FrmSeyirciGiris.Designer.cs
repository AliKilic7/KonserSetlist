using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSeyirciGiris
{
    private LookUpEdit konserSec = null!;
    private TextEdit seriNo = null!;
    private SimpleButton girisBtn = null!, geriBtn = null!;
    private PanelControl splitLayout = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Girişi";
        ClientSize = new Size(860, 560);
        MinimumSize = new Size(860, 540);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, UseConcertPhoto = true };
        splitLayout = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        splitLayout.Appearance.Options.UseBackColor = true;
        backdrop.Controls.Add(splitLayout);
        Controls.Add(backdrop);
        var title = new LabelControl
        {
            Text = "Gecenin\nşarkılarını\nsen seç",
            Location = Point.Empty,
            Size = new Size(370, 185),
            AutoSizeMode = LabelAutoSizeMode.None,
            Tag = "preserve-foreground",
            Appearance = { Font = new Font("Segoe UI", 26F, FontStyle.Bold), ForeColor = Color.White }
        };
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseFont = true;
        var info = new LabelControl
        {
            Text = "Biletini doğrula, favori parçalarına\noy ver ve setlistin parçası ol.",
            Location = Point.Empty,
            Size = new Size(370, 64),
            AutoSizeMode = LabelAutoSizeMode.None,
            Tag = "preserve-foreground",
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(219, 223, 238) }
        };
        info.Appearance.Options.UseForeColor = true;
        info.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel { Location = Point.Empty, Size = new Size(368, 440), UseAccentFrame = true };
        var cardTitle = new LabelControl
        {
            Text = "ADIM 1 / 2 — Biletini doğrula",
            Location = new Point(32, 24),
            Size = new Size(304, 48),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var instruction = new LabelControl
        {
            Text = "Konseri seç ve biletindeki seri numarasını gir. Her bilet bir kez oy kullanabilir.",
            Location = new Point(32, 80),
            Size = new Size(304, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(191, 197, 219) }
        };
        instruction.Appearance.Options.UseForeColor = true;
        instruction.Appearance.Options.UseFont = true;
        var concertLabel = new LabelControl
        {
            Text = "Konser",
            Location = new Point(32, 126),
            Size = new Size(304, 22),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        concertLabel.Appearance.Options.UseFont = true;
        concertLabel.Appearance.Options.UseForeColor = true;
        konserSec = new LookUpEdit { Location = new Point(32, 152), Size = new Size(304, 40) };
        konserSec.Properties.DisplayMember = "Etiket";
        konserSec.Properties.ValueMember = "Id";
        konserSec.Properties.NullText = "Oylaması açık konseri seçin";
        konserSec.Properties.ShowHeader = false;
        konserSec.Properties.ShowFooter = false;

        var serialLabel = new LabelControl
        {
            Text = "Bilet seri numarası",
            Location = new Point(32, 204),
            Size = new Size(304, 22),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        serialLabel.Appearance.Options.UseFont = true;
        serialLabel.Appearance.Options.UseForeColor = true;
        seriNo = new TextEdit { Location = new Point(32, 232), Size = new Size(304, 40) };
        seriNo.Properties.NullValuePrompt = "ÖRN. DUMAN-0001";
        girisBtn = new SimpleButton { Text = "Bileti Doğrula ve İlerle", Location = new Point(32, 296), Size = new Size(304, 56), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(215, 38, 30), ForeColor = Color.White } };
        UiTheme.SetSvgIcon(girisBtn, "svgimages/arrows/next.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        girisBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        girisBtn.Appearance.Options.UseBackColor = true;
        girisBtn.Appearance.Options.UseForeColor = true;
        girisBtn.Appearance.Options.UseFont = true;
        geriBtn = new SimpleButton { Text = "← Ana sayfa", Location = new Point(32, 376), Size = new Size(144, 40), Appearance = { ForeColor = Color.FromArgb(95, 95, 95) } };
        UiTheme.SetSvgIcon(geriBtn, "svgimages/arrows/prev.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        geriBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        geriBtn.Appearance.Options.UseForeColor = true;
        card.Controls.AddRange([cardTitle, instruction, concertLabel, konserSec, serialLabel, seriNo, girisBtn, geriBtn]);
        splitLayout.Controls.AddRange([title, info, card]);
        void LayoutAudienceLogin()
        {
            var scale = splitLayout.DeviceDpi / 96f;
            var gap = (int)Math.Round(48 * scale);
            var compositionWidth = title.Width + gap + card.Width;
            var left = Math.Max((int)Math.Round(24 * scale), (splitLayout.ClientSize.Width - compositionWidth) / 2);
            var cardTop = Math.Max((int)Math.Round(16 * scale), (splitLayout.ClientSize.Height - card.Height) / 2);
            title.Location = new Point(left, cardTop + (int)Math.Round(32 * scale));
            info.Location = new Point(left + (int)Math.Round(5 * scale), title.Bottom + (int)Math.Round(20 * scale));
            card.Location = new Point(left + title.Width + gap, cardTop);
        }
        splitLayout.Resize += (_, _) => LayoutAudienceLogin();
        splitLayout.DpiChangedAfterParent += (_, _) => LayoutAudienceLogin();
        LayoutAudienceLogin();
        AcceptButton = girisBtn;
        CancelButton = geriBtn;
    }
}
