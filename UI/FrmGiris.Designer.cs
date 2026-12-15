using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmGiris
{
    private SimpleButton seyirciBtn = null!, sanatciBtn = null!;
    private PanelControl contentHost = null!, navBar = null!;
    private SimpleButton backBtn = null!, forwardBtn = null!;
    private SimpleButton yedekDisariAktarBtn = null!;
    private KonserArkaPlanPanel homePage = null!;
    private PanelControl homeLayout = null!;

    private void InitializeComponent()
    {
        Text = "Konser Setlist · Giriş";
        ClientSize = new Size(1160, 700);
        // Preserve enough room for the left hero copy and the right login card.
        MinimumSize = new Size(1140, 700);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        contentHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        homePage = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        homeLayout = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        homeLayout.Appearance.Options.UseBackColor = true;
        homePage.Controls.Add(homeLayout);
        contentHost.Controls.Add(homePage);
        Controls.Add(contentHost);

        navBar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 54,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.FromArgb(12, 15, 31) }
        };
        navBar.Appearance.Options.UseBackColor = true;
        backBtn = new SimpleButton
        {
            Location = new Point(12, 7),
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
            Location = new Point(58, 7),
            Size = new Size(40, 40),
            Enabled = false,
            Appearance = { BackColor = Color.FromArgb(45, 40, 68), ForeColor = Color.White }
        };
        UiTheme.SetSvgIcon(forwardBtn, "svgimages/arrows/next.svg", new Size(20, 20));
        forwardBtn.Appearance.Options.UseBackColor = true;
        forwardBtn.Appearance.Options.UseForeColor = true;
        forwardBtn.Padding = Padding.Empty;
        var navTitle = new LabelControl
        {
            Text = "KONSER SETLİST",
            Location = new Point(114, 15),
            Size = new Size(250, 22),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(231, 218, 242) }
        };
        navTitle.Appearance.Options.UseFont = true;
        navTitle.Appearance.Options.UseForeColor = true;
        navBar.Controls.AddRange([backBtn, forwardBtn, navTitle]);
        yedekDisariAktarBtn = new SimpleButton
        {
            Text = "Veritabanı yedeği",
            Dock = DockStyle.Right,
            Width = 184,
            Height = 40,
            Margin = new Padding(8),
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = Color.FromArgb(73, 59, 128), ForeColor = Color.White }
        };
        yedekDisariAktarBtn.Appearance.Options.UseFont = true;
        yedekDisariAktarBtn.Appearance.Options.UseBackColor = true;
        yedekDisariAktarBtn.Appearance.Options.UseForeColor = true;
        navBar.Controls.Add(yedekDisariAktarBtn);
        Controls.Add(navBar);

        var brand = new LabelControl
        {
            Text = "CANLI MÜZİK · CANLI SETLİST",
            Location = Point.Empty,
            Size = new Size(480, 28),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(246, 167, 205) }
        };
        brand.Appearance.Options.UseForeColor = true;
        brand.Appearance.Options.UseFont = true;

        var title = new LabelControl
        {
            Text = "BU GECE\nSAHNE SENİN.",
            Location = Point.Empty,
            Size = new Size(535, 150),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 26F, FontStyle.Bold), ForeColor = Color.White }
        };
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseFont = true;

        var subtitle = new LabelControl
        {
            Text = "Şarkılarını seç.\nKonserin ritmine sen yön ver.",
            Location = Point.Empty,
            Size = new Size(460, 68),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(220, 225, 239) }
        };
        subtitle.Appearance.Options.UseForeColor = true;
        subtitle.Appearance.Options.UseFont = true;

        var note = new LabelControl
        {
            Text = "HER OY, GECENİN AKIŞINI DEĞİŞTİRİR",
            Location = Point.Empty,
            Size = new Size(450, 22),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Regular), ForeColor = Color.FromArgb(246, 167, 205) }
        };
        note.Appearance.Options.UseForeColor = true;
        note.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel
        {
            BackColor = Color.Transparent,
            Location = Point.Empty,
            Size = new Size(438, 520)
        };
        var cardTitle = new LabelControl
        {
            Text = "Giriş türünü seç",
            Location = new Point(34, 36),
            Size = new Size(360, 38),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var cardPrompt = new LabelControl
        {
            Text = "Müziğe nereden katılmak istersin?",
            Location = new Point(37, 82),
            Size = new Size(360, 25),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(187, 194, 216) }
        };
        cardPrompt.Appearance.Options.UseForeColor = true;
        cardPrompt.Appearance.Options.UseFont = true;

        seyirciBtn = new SimpleButton
        {
            Text = "SEYİRCİ GİRİŞİ\nBiletinle oy ver",
            Location = new Point(36, 145),
            Size = new Size(366, 112),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White }
        };
        seyirciBtn.Appearance.Options.UseBackColor = true;
        seyirciBtn.Appearance.Options.UseForeColor = true;
        seyirciBtn.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(seyirciBtn, "svgimages/outlook%20inspired/employees.svg", new Size(28, 28), ImageLocation.MiddleLeft);
        seyirciBtn.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;

        sanatciBtn = new SimpleButton
        {
            Text = "SANATÇI / GRUP\nSetlistini yönet",
            Location = new Point(36, 280),
            Size = new Size(366, 112),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(89, 70, 161), ForeColor = Color.White }
        };
        sanatciBtn.Appearance.Options.UseBackColor = true;
        sanatciBtn.Appearance.Options.UseForeColor = true;
        sanatciBtn.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(sanatciBtn, "svgimages/business%20objects/bo_employee.svg", new Size(28, 28), ImageLocation.MiddleLeft);
        sanatciBtn.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;

        var footnote = new LabelControl
        {
            Text = "Seyirci bilet seri numarasıyla giriş yapar.\nSanatçı hesabı şifreyle korunur.",
            Location = new Point(38, 425),
            Size = new Size(350, 48),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(180, 188, 211) }
        };
        footnote.Appearance.Options.UseForeColor = true;
        footnote.Appearance.Options.UseFont = true;
        card.Controls.AddRange([cardTitle, cardPrompt, seyirciBtn, sanatciBtn, footnote]);
        homeLayout.Controls.AddRange([brand, title, subtitle, note, card]);
        void LayoutHomeComposition()
        {
            var scale = homeLayout.DeviceDpi / 96f;
            var gap = (int)Math.Round(48 * scale);
            var compositionWidth = title.Width + gap + card.Width;
            var left = Math.Max((int)Math.Round(24 * scale), (homeLayout.ClientSize.Width - compositionWidth) / 2);
            var cardTop = Math.Max((int)Math.Round(16 * scale), (homeLayout.ClientSize.Height - card.Height) / 2);
            title.Location = new Point(left, cardTop + (int)Math.Round(82 * scale));
            brand.Location = new Point(left + (int)Math.Round(4 * scale), cardTop + (int)Math.Round(32 * scale));
            subtitle.Location = new Point(left + (int)Math.Round(6 * scale), cardTop + (int)Math.Round(258 * scale));
            note.Location = new Point(left + (int)Math.Round(8 * scale), cardTop + (int)Math.Round(476 * scale));
            card.Location = new Point(left + title.Width + gap, cardTop);
        }
        homeLayout.Resize += (_, _) => LayoutHomeComposition();
        homeLayout.DpiChangedAfterParent += (_, _) => LayoutHomeComposition();
        LayoutHomeComposition();
    }
}
