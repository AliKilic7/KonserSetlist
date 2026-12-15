using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSeyirciGiris
{
    private TextEdit seriNo = null!;
    private SimpleButton girisBtn = null!, geriBtn = null!;
    private PanelControl splitLayout = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Girişi";
        ClientSize = new Size(860, 530);
        MinimumSize = new Size(860, 500);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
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
            Text = "GECENİN\nŞARKILARINI\nSEN SEÇ.",
            Location = Point.Empty,
            Size = new Size(370, 185),
            AutoSizeMode = LabelAutoSizeMode.None,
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
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(219, 223, 238) }
        };
        info.Appearance.Options.UseForeColor = true;
        info.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel { Location = Point.Empty, Size = new Size(368, 376) };
        var cardTitle = new LabelControl
        {
            Text = "Biletin hazır mı?",
            Location = new Point(32, 24),
            Size = new Size(304, 48),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var instruction = new LabelControl
        {
            Text = "Seri numaranı girerek konserine bağlan.",
            Location = new Point(32, 80),
            Size = new Size(304, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(191, 197, 219) }
        };
        instruction.Appearance.Options.UseForeColor = true;
        instruction.Appearance.Options.UseFont = true;
        seriNo = new TextEdit { Location = new Point(32, 136), Size = new Size(304, 40) };
        seriNo.Properties.NullValuePrompt = "Örnek: GS003-K00003-B002";
        girisBtn = new SimpleButton { Text = "BİLETİ DOĞRULA", Location = new Point(32, 200), Size = new Size(304, 56), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White } };
        girisBtn.Appearance.Options.UseBackColor = true;
        girisBtn.Appearance.Options.UseForeColor = true;
        girisBtn.Appearance.Options.UseFont = true;
        geriBtn = new SimpleButton { Text = "Geri", Location = new Point(32, 280), Size = new Size(112, 40), Appearance = { ForeColor = Color.FromArgb(207, 203, 226) } };
        UiTheme.SetSvgIcon(geriBtn, "svgimages/arrows/prev.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        geriBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        geriBtn.Appearance.Options.UseForeColor = true;
        card.Controls.AddRange([cardTitle, instruction, seriNo, girisBtn, geriBtn]);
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
