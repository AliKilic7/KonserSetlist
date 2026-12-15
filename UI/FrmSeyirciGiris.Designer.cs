using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSeyirciGiris
{
    private TextEdit seriNo = null!;
    private SimpleButton girisBtn = null!, geriBtn = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Girişi";
        ClientSize = new Size(860, 530);
        MinimumSize = new Size(800, 500);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        Controls.Add(backdrop);
        var title = new LabelControl
        {
            Text = "GECENİN\nŞARKILARINI\nSEN SEÇ.",
            Location = new Point(48, 125),
            Size = new Size(370, 185),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseFont = true;
        var info = new LabelControl
        {
            Text = "Biletini doğrula, favori parçalarına\noy ver ve setlistin parçası ol.",
            Location = new Point(53, 335),
            Size = new Size(370, 64),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(219, 223, 238) }
        };
        info.Appearance.Options.UseForeColor = true;
        info.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel { Location = new Point(446, 82), Size = new Size(370, 370), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        var cardTitle = new LabelControl
        {
            Text = "Biletin hazır mı?",
            Location = new Point(30, 30),
            Size = new Size(310, 42),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var instruction = new LabelControl
        {
            Text = "Seri numaranı girerek konserine bağlan.",
            Location = new Point(32, 84),
            Size = new Size(305, 42),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(191, 197, 219) }
        };
        instruction.Appearance.Options.UseForeColor = true;
        instruction.Appearance.Options.UseFont = true;
        seriNo = new TextEdit { Location = new Point(32, 151), Size = new Size(305, 42) };
        seriNo.Properties.NullValuePrompt = "Örnek: GS003-K00003-B002";
        girisBtn = new SimpleButton { Text = "BİLETİ DOĞRULA", Location = new Point(32, 214), Size = new Size(305, 54), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White } };
        girisBtn.Appearance.Options.UseBackColor = true;
        girisBtn.Appearance.Options.UseForeColor = true;
        girisBtn.Appearance.Options.UseFont = true;
        geriBtn = new SimpleButton { Text = "Geri", Location = new Point(32, 292), Size = new Size(112, 38), Appearance = { ForeColor = Color.FromArgb(207, 203, 226) } };
        UiTheme.SetSvgIcon(geriBtn, "svgimages/arrows/prev.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        geriBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        geriBtn.Appearance.Options.UseForeColor = true;
        card.Controls.AddRange([cardTitle, instruction, seriNo, girisBtn, geriBtn]);
        backdrop.Controls.AddRange([title, info, card]);
        AcceptButton = girisBtn;
        CancelButton = geriBtn;
    }
}
