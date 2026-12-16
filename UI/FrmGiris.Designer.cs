using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmGiris
{
    private SimpleButton seyirciBtn = null!, sanatciBtn = null!;
    private PanelControl liveConcerts = null!;
    private LabelControl liveConcertSummary = null!;
    private PanelControl contentHost = null!, navBar = null!;
    private SimpleButton backBtn = null!, forwardBtn = null!, adminBtn = null!, communityBtn = null!, memberBtn = null!, themeBtn = null!;
    private SimpleButton watchVideosBtn = null!;
    private DevExpress.XtraEditors.PictureEdit brandLogo = null!;
    private KonserArkaPlanPanel homePage = null!;
    private PanelControl homeLayout = null!;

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
        homePage = new KonserArkaPlanPanel { Dock = DockStyle.Fill, AutoScroll = true };
        homeLayout = new PanelControl { Dock = DockStyle.Top, Location = Point.Empty, Size = new Size(1160, 1080), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        homeLayout.Appearance.Options.UseBackColor = true;
        homePage.Controls.Add(homeLayout);
        contentHost.Controls.Add(homePage);
        Controls.Add(contentHost);

        navBar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 56,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(12, 15, 31) }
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
            Size = new Size(144, 32),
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
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.FromArgb(244, 241, 236), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        adminBtn.Appearance.Options.UseFont = true;
        adminBtn.Appearance.Options.UseBackColor = true;
        adminBtn.Appearance.Options.UseForeColor = true;
        communityBtn = new SimpleButton
        {
            Text = "Videolar",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(930, 8),
            Size = new Size(104, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
        };
        communityBtn.Appearance.Options.UseFont = true;
        communityBtn.Appearance.Options.UseBackColor = true;
        communityBtn.Appearance.Options.UseForeColor = true;
        memberBtn = new SimpleButton
        {
            Text = "Üye girişi",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(800, 8),
            Size = new Size(112, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
        };
        memberBtn.Appearance.Options.UseFont = true;
        memberBtn.Appearance.Options.UseBackColor = true;
        memberBtn.Appearance.Options.UseForeColor = true;
        themeBtn = new SimpleButton
        {
            Text = "Koyu görünüm",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(672, 8),
            Size = new Size(112, 40),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
        };
        themeBtn.Appearance.Options.UseFont = true;
        themeBtn.Appearance.Options.UseBackColor = true;
        themeBtn.Appearance.Options.UseForeColor = true;
        void PositionActions()
        {
            adminBtn.Left = navBar.ClientSize.Width - adminBtn.Width - 24;
            communityBtn.Left = adminBtn.Left - communityBtn.Width - 8;
            memberBtn.Left = communityBtn.Left - memberBtn.Width - 8;
            themeBtn.Left = memberBtn.Left - themeBtn.Width - 8;
        }
        navBar.Resize += (_, _) => PositionActions();
        PositionActions();
        navBar.Controls.Add(memberBtn);
        navBar.Controls.Add(themeBtn);
        navBar.Controls.Add(communityBtn);
        navBar.Controls.Add(adminBtn);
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
            Text = "Biletinin seri numarasıyla oy ver; en çok oy alan şarkılar sahnede çalınır.",
            Location = Point.Empty,
            Size = new Size(460, 68),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 11F), ForeColor = Color.FromArgb(65, 65, 65) }
        };
        subtitle.Appearance.Options.UseForeColor = true;
        subtitle.Appearance.Options.UseFont = true;

        var note = new LabelControl
        {
            Text = "MÜZİK · KONSER · DİNLEYİCİ",
            Location = Point.Empty,
            Size = new Size(450, 22),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Regular), ForeColor = Color.FromArgb(95, 95, 95) }
        };
        note.Appearance.Options.UseForeColor = true;
        note.Appearance.Options.UseFont = true;

        var heroPhotoFrame = new PanelControl
        {
            Location = Point.Empty,
            Size = new Size(480, 192),
            Padding = Padding.Empty,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(244, 241, 236), BorderColor = Color.FromArgb(215, 38, 30) }
        };
        heroPhotoFrame.Appearance.Options.UseBackColor = true;
        heroPhotoFrame.Appearance.Options.UseBorderColor = true;
        var heroPhoto = new PictureEdit
        {
            Dock = DockStyle.Fill,
            Padding = Padding.Empty,
            Properties = { SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Stretch, ShowMenu = false, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder }
        };
        var photoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "concert-background.jpg");
        if (System.IO.File.Exists(photoPath))
        {
            using var image = Image.FromFile(photoPath);
            var source = new Bitmap(image);
            void FillPhoto()
            {
                if (heroPhoto.ClientSize.Width <= 0 || heroPhoto.ClientSize.Height <= 0) return;
                var scale = Math.Max((double)heroPhoto.ClientSize.Width / source.Width, (double)heroPhoto.ClientSize.Height / source.Height);
                var sourceWidth = (float)(heroPhoto.ClientSize.Width / scale);
                var sourceHeight = (float)(heroPhoto.ClientSize.Height / scale);
                var sourceRect = new RectangleF((source.Width - sourceWidth) / 2, (source.Height - sourceHeight) / 2, sourceWidth, sourceHeight);
                var cropped = new Bitmap(heroPhoto.ClientSize.Width, heroPhoto.ClientSize.Height);
                using (var graphics = Graphics.FromImage(cropped))
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(source, new Rectangle(0, 0, cropped.Width, cropped.Height), sourceRect, GraphicsUnit.Pixel);
                }
                var previous = heroPhoto.Image;
                heroPhoto.Image = cropped;
                previous?.Dispose();
            }
            heroPhoto.Resize += (_, _) => FillPhoto();
            heroPhoto.Disposed += (_, _) => source.Dispose();
            FillPhoto();
        }
        heroPhotoFrame.Controls.Add(heroPhoto);

        var card = new GlassCardPanel
        {
            BackColor = Color.Transparent,
            Location = Point.Empty,
            Size = new Size(440, 568),
            UseAccentFrame = true
        };
        var cardTitle = new LabelControl
        {
            Text = "ŞİMDİ OY VER",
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
            Size = new Size(376, 128),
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
        watchVideosBtn = new SimpleButton
        {
            Text = "Videoları izle",
            Location = new Point(32, 360),
            Size = new Size(376, 48),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.White, ForeColor = Color.FromArgb(20, 20, 20) }
        };
        watchVideosBtn.Appearance.Options.UseBackColor = true;
        watchVideosBtn.Appearance.Options.UseForeColor = true;
        watchVideosBtn.Appearance.Options.UseFont = true;
        sanatciBtn = new SimpleButton
        {
            Text = "Sanatçı girişi",
            Location = new Point(32, 424),
            Size = new Size(376, 72),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(42, 38, 64), ForeColor = Color.White }
        };
        sanatciBtn.Appearance.Options.UseBackColor = true;
        sanatciBtn.Appearance.Options.UseForeColor = true;
        sanatciBtn.Appearance.Options.UseFont = true;
        var footnote = new LabelControl
        {
            Text = "BİLETİNLE KATIL  ·  HER BİLETLE TEK OY",
            Location = new Point(32, 504),
            Size = new Size(376, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(95, 95, 95) }
        };
        footnote.Appearance.Options.UseForeColor = true;
        footnote.Appearance.Options.UseFont = true;
        card.Controls.AddRange([cardTitle, cardPrompt, liveConcertSummary, liveConcerts, seyirciBtn, watchVideosBtn, sanatciBtn, footnote]);
        homeLayout.Controls.AddRange([brand, title, subtitle, note, heroPhotoFrame, card]);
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
            var padding = (int)Math.Round(32 * scale);
            var gap = (int)Math.Round(32 * scale);
            var availableWidth = Math.Max(0, Math.Min(homePage.ClientSize.Width - padding * 2, (int)Math.Round(1200 * scale)));
            var twoColumns = availableWidth >= (int)Math.Round(1040 * scale);
            var leftWidth = twoColumns ? Math.Min((int)Math.Round(480 * scale), (availableWidth - gap) * 55 / 100) : availableWidth;
            var cardWidth = twoColumns ? Math.Min((int)Math.Round(440 * scale), availableWidth - leftWidth - gap) : availableWidth;
            var top = (int)Math.Round(32 * scale);
            var left = Math.Max(padding, (homePage.ClientSize.Width - availableWidth) / 2 + padding);
            var cardTop = twoColumns ? top : top + (int)Math.Round(600 * scale);
            homeLayout.Width = Math.Max(720, homePage.ClientSize.Width);
            title.Location = new Point(left, top + (int)Math.Round(88 * scale));
            title.Size = new Size(leftWidth, (int)Math.Round(96 * scale));
            brand.Location = new Point(left, top + (int)Math.Round(40 * scale));
            brand.Size = new Size(leftWidth, (int)Math.Round(28 * scale));
            subtitle.Location = new Point(left, top + (int)Math.Round(264 * scale));
            subtitle.Size = new Size(leftWidth, (int)Math.Round(68 * scale));
            heroPhotoFrame.Location = new Point(left, top + (int)Math.Round(344 * scale));
            heroPhotoFrame.Size = new Size(leftWidth, (int)Math.Round(192 * scale));
            note.Location = new Point(left, top + (int)Math.Round(552 * scale));
            card.Location = new Point(twoColumns ? left + leftWidth + gap : left, cardTop);
            card.Size = new Size(cardWidth, (int)Math.Round(568 * scale));
            calendarLabel.Location = new Point(padding, Math.Max(cardTop + card.Height, top + (int)Math.Round(600 * scale)) + (int)Math.Round(32 * scale));
            calendarTitle.Location = new Point(padding, calendarLabel.Bottom + (int)Math.Round(8 * scale));
            upcomingConcerts.Location = new Point(padding, calendarTitle.Bottom + (int)Math.Round(16 * scale));
            upcomingConcerts.Size = new Size(availableWidth, (int)Math.Round(240 * scale));
            homeLayout.Height = Math.Max(homePage.ClientSize.Height, upcomingConcerts.Bottom + (int)Math.Round(32 * scale));
        }
        homeLayout.Resize += (_, _) => LayoutHomeComposition();
        homeLayout.DpiChangedAfterParent += (_, _) => LayoutHomeComposition();
        LayoutHomeComposition();
    }
}
