using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmGiris
{
    private SimpleButton seyirciBtn = null!, sanatciBtn = null!, asistanBtn = null!;
    private PanelControl liveConcerts = null!;
    private LabelControl liveConcertSummary = null!;
    private PanelControl contentHost = null!, navBar = null!;
    private SimpleButton backBtn = null!, forwardBtn = null!, adminBtn = null!, memberBtn = null!, themeBtn = null!;
    private DevExpress.XtraEditors.PictureEdit brandLogo = null!;
    private KonserArkaPlanPanel homePage = null!;
    private PanelControl homeLayout = null!;
    private TemaKaydirmaCubugu homeScrollBar = null!;

    private void InitializeComponent()
    {
        Text = "Çal Bakalım · Giriş";
        ClientSize = new Size(1160, 700);
        // Preserve enough room for the left hero copy and the right login card.
        MinimumSize = new Size(720, 560);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        contentHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        homePage = new KonserArkaPlanPanel { Dock = DockStyle.Fill, AutoScroll = false };
        homeLayout = new PanelControl { Location = Point.Empty, Size = new Size(1160, 1080), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        homeLayout.Appearance.Options.UseBackColor = true;
        homeScrollBar = new TemaKaydirmaCubugu { Dock = DockStyle.Right, Visible = false };
        homePage.Controls.Add(homeLayout);
        homePage.Controls.Add(homeScrollBar);
        contentHost.Controls.Add(homePage);
        Controls.Add(contentHost);

        navBar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 56,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = UiTheme.Background }
        };
        navBar.Appearance.Options.UseBackColor = true;
        backBtn = new SimpleButton
        {
            Location = new Point(16, 8),
            Size = new Size(40, 40),
            Enabled = false,
            Appearance = { BackColor = Color.FromArgb(45, 40, 68), ForeColor = Color.White }
        };
        UiTheme.SetSvgIcon(backBtn, "svgimages/arrows/prev.svg", new Size(20, 20));
        backBtn.Appearance.Options.UseBackColor = true;
        backBtn.Appearance.Options.UseForeColor = true;
        backBtn.Padding = Padding.Empty;
        forwardBtn = new SimpleButton
        {
            Location = new Point(64, 8),
            Size = new Size(40, 40),
            Enabled = false,
            Appearance = { BackColor = Color.FromArgb(45, 40, 68), ForeColor = Color.White }
        };
        UiTheme.SetSvgIcon(forwardBtn, "svgimages/arrows/next.svg", new Size(20, 20));
        forwardBtn.Appearance.Options.UseBackColor = true;
        forwardBtn.Appearance.Options.UseForeColor = true;
        forwardBtn.Padding = Padding.Empty;
        brandLogo = new DevExpress.XtraEditors.PictureEdit
        {
            Location = new Point(120, 12),
            Size = new Size(114, 32),
            BackColor = UiTheme.Background,
            Padding = Padding.Empty,
            Image = Image.FromFile(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "brand-wordmark.png")),
            Properties = { SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder }
        };
        brandLogo.Cursor = Cursors.Hand;
        brandLogo.TabStop = true;
        brandLogo.AccessibleName = "Çal Bakalım ana sayfa";
        navBar.Controls.AddRange([backBtn, forwardBtn, brandLogo]);
        adminBtn = new SimpleButton
        {
            Text = "Panel",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(1050, 8),
            Width = 88,
            Height = 40,
            Visible = false,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        adminBtn.Appearance.Options.UseFont = true;
        adminBtn.Appearance.Options.UseBackColor = true;
        adminBtn.Appearance.Options.UseForeColor = true;
        memberBtn = new SimpleButton
        {
            Text = "Giriş",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(800, 8),
            Size = new Size(88, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
        };
        memberBtn.Appearance.Options.UseFont = true;
        memberBtn.Appearance.Options.UseBackColor = true;
        memberBtn.Appearance.Options.UseForeColor = true;
        // Light/dark switch lives in the always-visible top bar so it can be
        // found from every page, not only from the member profile.
        themeBtn = new SimpleButton
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Size = new Size(40, 40),
            AccessibleName = "Temayı değiştir",
            Appearance = { BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        themeBtn.Appearance.Options.UseBackColor = true;
        themeBtn.Appearance.Options.UseForeColor = true;
        themeBtn.Padding = Padding.Empty;
        navBar.Controls.Add(themeBtn);
        navBar.Controls.Add(memberBtn);
        navBar.Controls.Add(adminBtn);
        navBar.Resize += (_, _) => PositionHeaderActions();
        PositionHeaderActions();
        Controls.Add(navBar);

        var brand = new LabelControl
        {
            Text = "BU GECENİN OYLAMASI",
            Location = Point.Empty,
            Size = new Size(480, 28),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(215, 38, 30) }
        };
        brand.Appearance.Options.UseForeColor = true;
        brand.Appearance.Options.UseFont = true;

        var title = new LabelControl
        {
            Text = "Setlisti sen seç",
            Location = Point.Empty,
            Size = new Size(535, 96),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 42F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseFont = true;

        var subtitle = new LabelControl
        {
            Text = "Biletinin seri numarasıyla oy ver;\nen çok oy alan şarkılar sahnede çalınır.",
            Location = Point.Empty,
            Size = new Size(460, 68),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 11F), ForeColor = Color.FromArgb(65, 65, 65) }
        };
        subtitle.Appearance.Options.UseForeColor = true;
        subtitle.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel
        {
            BackColor = Color.Transparent,
            Location = Point.Empty,
            Size = new Size(440, 544),
            UseAccentFrame = true
        };
        var cardTitle = new LabelControl
        {
            Text = "Şimdi oy ver",
            Location = new Point(32, 32),
            Size = new Size(360, 38),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var cardPrompt = new LabelControl
        {
            Text = "Oylaması açık konserler",
            Location = new Point(32, 80),
            Size = new Size(360, 25),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(187, 194, 216) }
        };
        cardPrompt.Appearance.Options.UseForeColor = true;
        cardPrompt.Appearance.Options.UseFont = true;

        liveConcertSummary = new LabelControl
        {
            Text = "Açık oylamalar yükleniyor…",
            Location = new Point(32, 112),
            Size = new Size(376, 24),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(95, 95, 95) }
        };
        liveConcertSummary.Appearance.Options.UseFont = true;
        liveConcertSummary.Appearance.Options.UseForeColor = true;
        liveConcerts = new PanelControl
        {
            Location = new Point(32, 140),
            Size = new Size(376, 136),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        liveConcerts.Appearance.Options.UseBackColor = true;

        seyirciBtn = new SimpleButton
        {
            Text = "Biletinle oy ver",
            Location = new Point(32, 280),
            Size = new Size(376, 72),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White }
        };
        seyirciBtn.Appearance.Options.UseBackColor = true;
        seyirciBtn.Appearance.Options.UseForeColor = true;
        seyirciBtn.Appearance.Options.UseFont = true;
        sanatciBtn = new SimpleButton
        {
            Text = "Sanatçı girişi",
            Location = new Point(32, 368),
            Size = new Size(376, 48),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        sanatciBtn.Appearance.Options.UseBackColor = true;
        sanatciBtn.Appearance.Options.UseForeColor = true;
        sanatciBtn.Appearance.Options.UseFont = true;
        asistanBtn = new SimpleButton
        {
            Text = "Konser asistanına sor",
            ToolTip = "Yaklaşan konserler ve şarkılar hakkında yapay zekâ asistanına soru sor. Üye girişi gerekir.",
            Location = new Point(32, 424),
            Size = new Size(376, 48),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        asistanBtn.Appearance.Options.UseBackColor = true;
        asistanBtn.Appearance.Options.UseForeColor = true;
        asistanBtn.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(asistanBtn, "svgimages/miscellaneous/ai.svg", new Size(16, 16), ImageLocation.MiddleLeft);
        var footnote = new LabelControl
        {
            Text = "BİLETİNLE KATIL  ·  HER BİLETLE TEK OY",
            Location = new Point(32, 488),
            Size = new Size(376, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(95, 95, 95) }
        };
        footnote.Appearance.Options.UseForeColor = true;
        footnote.Appearance.Options.UseFont = true;
        card.Controls.AddRange([cardTitle, cardPrompt, liveConcertSummary, liveConcerts, seyirciBtn, sanatciBtn, asistanBtn, footnote]);
        homeLayout.Controls.AddRange([brand, title, subtitle, card]);
        var calendarLabel = new LabelControl
        {
            Text = "TAKVİM",
            Location = new Point(48, 700),
            Size = new Size(160, 24),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(215, 38, 30) }
        };
        calendarLabel.Appearance.Options.UseFont = true;
        calendarLabel.Appearance.Options.UseForeColor = true;
        var calendarTitle = new LabelControl
        {
            Text = "Yaklaşan konserler",
            Location = new Point(48, 728),
            Size = new Size(620, 40),
            Appearance = { Font = new Font("Segoe UI", 22F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        calendarTitle.Appearance.Options.UseFont = true;
        calendarTitle.Appearance.Options.UseForeColor = true;
        var upcomingConcerts = new PanelControl
        {
            Name = "upcomingConcerts",
            Location = new Point(48, 784),
            Size = new Size(1064, 240),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        upcomingConcerts.Appearance.Options.UseBackColor = true;
        homeLayout.Controls.AddRange([calendarLabel, calendarTitle, upcomingConcerts]);
        void LayoutHomeComposition()
        {
            var scale = homeLayout.DeviceDpi / 96f;
            var padding = (int)Math.Round(48 * scale);
            var gap = (int)Math.Round(40 * scale);
            var pageWidth = Math.Max(0, homePage.ClientSize.Width - homeScrollBar.Width);
            var availableWidth = Math.Max(0, Math.Min(pageWidth - padding * 2, (int)Math.Round(1440 * scale)));
            var twoColumns = availableWidth >= (int)Math.Round(960 * scale);
            var leftWidth = twoColumns ? (availableWidth - gap) * 42 / 100 : availableWidth;
            var cardWidth = twoColumns ? availableWidth - leftWidth - gap : availableWidth;
            var top = (int)Math.Round(32 * scale);
            var left = Math.Max(padding, (pageWidth - availableWidth) / 2);
            // Single column (small windows): the hero drops its top offset and the
            // vote card follows the subtitle directly, so "Şimdi oy ver" and the
            // ticket button stay above the fold at 960×640.
            int L(int value) => (int)Math.Round(value * scale);
            var heroTop = twoColumns ? top + L(144) : top;
            homeLayout.Width = pageWidth;
            brand.Location = new Point(left, heroTop);
            brand.Size = new Size(leftWidth, L(28));
            title.Location = new Point(left, heroTop + (twoColumns ? L(48) : L(32)));
            title.Size = new Size(leftWidth, twoColumns ? L(96) : L(80));
            subtitle.Location = new Point(left, title.Bottom + (twoColumns ? L(24) : L(8)));
            subtitle.Size = new Size(leftWidth, twoColumns ? L(96) : L(56));
            // Single column: the card starts 24px under the two-line subtitle, so
            // its frame and "Şimdi oy ver" are never covered by the hero text.
            var cardTop = twoColumns ? top : subtitle.Bottom + L(24);
            card.Location = new Point(twoColumns ? left + leftWidth + gap : left, cardTop);
            card.Size = new Size(cardWidth, (int)Math.Round(544 * scale));
            var cardContentWidth = Math.Max(0, cardWidth - (int)Math.Round(64 * scale));
            cardTitle.Size = new Size(cardContentWidth, cardTitle.Height);
            cardPrompt.Size = new Size(cardContentWidth, cardPrompt.Height);
            liveConcertSummary.Size = new Size(cardContentWidth, liveConcertSummary.Height);
            liveConcerts.Size = new Size(cardContentWidth, liveConcerts.Height);
            seyirciBtn.Size = new Size(cardContentWidth, seyirciBtn.Height);
            sanatciBtn.Size = new Size(cardContentWidth, sanatciBtn.Height);
            asistanBtn.Size = new Size(cardContentWidth, asistanBtn.Height);
            footnote.Size = new Size(cardContentWidth, footnote.Height);
            calendarLabel.Location = new Point(left, Math.Max(cardTop + card.Height, top + (int)Math.Round(440 * scale)) + (int)Math.Round(32 * scale));
            calendarTitle.Location = new Point(left, calendarLabel.Bottom + (int)Math.Round(8 * scale));
            upcomingConcerts.Location = new Point(left, calendarTitle.Bottom + (int)Math.Round(16 * scale));
            upcomingConcerts.Size = new Size(availableWidth, (int)Math.Round(240 * scale));
            homeLayout.Height = Math.Max(homePage.ClientSize.Height, upcomingConcerts.Bottom + (int)Math.Round(32 * scale));
            homeScrollBar.SetMetrics(Math.Max(0, homeLayout.Height - homePage.ClientSize.Height), homePage.ClientSize.Height);
            homeScrollBar.Visible = _historyIndex == 0 && homeScrollBar.Maximum > 0;
            homeLayout.Top = -homeScrollBar.Value;
        }
        homeLayout.Resize += (_, _) => LayoutHomeComposition();
        // homeLayout is sized by this method, so the window/page resize must
        // drive it too; otherwise narrow windows keep the wide composition.
        homePage.Resize += (_, _) => LayoutHomeComposition();
        homeLayout.DpiChangedAfterParent += (_, _) => LayoutHomeComposition();
        LayoutHomeComposition();
    }
}
