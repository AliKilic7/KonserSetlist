using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace KonserSetlist.UI;

partial class FrmSeyirciOylama
{
    private GridControl grid = null!;
    private GridView view = null!;
    private SimpleButton gonder = null!;
    private LabelControl konserBaslik = null!;
    private LabelControl konserDetay = null!;
    private LabelControl secimBilgisi = null!;
    private PanelControl aiPanel = null!;
    private TextEdit _videoTitle = null!;
    private CheckEdit _videoConsent = null!;
    private SimpleButton _titleAi = null!;
    private SimpleButton _songAi = null!;
    private SimpleButton _uploadVideo = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Oylaması";
        ClientSize = new Size(900, 650);
        MinimumSize = new Size(860, 580);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24)
        };
        var card = new GlassCardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24)
        };

        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 88,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(8),
            Appearance = { BackColor = Color.Transparent }
        };
        header.Appearance.Options.UseBackColor = true;

        konserBaslik = new LabelControl
        {
            Dock = DockStyle.Top,
            Height = 40,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        konserBaslik.Appearance.Options.UseFont = true;
        konserBaslik.Appearance.Options.UseForeColor = true;

        konserDetay = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(104, 104, 104) }
        };
        konserDetay.Appearance.Options.UseFont = true;
        konserDetay.Appearance.Options.UseForeColor = true;
        header.Controls.Add(konserDetay);
        header.Controls.Add(konserBaslik);

        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 220) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsSelection.MultiSelect = true;
        view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsBehavior.Editable = false;

        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            Padding = new Padding(8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent
        };

        aiPanel = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 104,
            Padding = new Padding(8),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple,
            Appearance = { BackColor = Color.FromArgb(244, 241, 236), BorderColor = UiTheme.Hairline }
        };
        aiPanel.Appearance.Options.UseBackColor = true;
        aiPanel.Appearance.Options.UseBorderColor = true;
        var titleLabel = new LabelControl { Text = "İsteğe bağlı · Konser videonu paylaş", Location = new Point(8, 8), Size = new Size(320, 20), Appearance = { ForeColor = Color.FromArgb(20, 20, 20), Font = new Font("Segoe UI", 9F, FontStyle.Bold) } };
        titleLabel.Appearance.Options.UseForeColor = true;
        titleLabel.Appearance.Options.UseFont = true;
        _videoTitle = new TextEdit { Location = new Point(8, 32), Size = new Size(340, 36), Properties = { NullValuePrompt = "Konser anını kısaca anlat" } };
        _titleAi = new SimpleButton { Text = "AI başlık öner", Location = new Point(356, 32), Size = new Size(144, 36) };
        // Similar-song help belongs to the song selection, so it lives in the
        // footer beside the vote button; this panel only handles the optional video.
        _songAi = new SimpleButton { Text = "Benzer şarkı öner", Dock = DockStyle.Right, Size = new Size(176, 44) };
        _uploadVideo = new SimpleButton { Text = "Video yükle", Location = new Point(508, 32), Size = new Size(132, 36) };
        _videoConsent = new CheckEdit { Text = "Videomun güvenlik ön incelemesi için AI'a gönderilmesini onaylıyorum (en fazla 25 MB).", Location = new Point(8, 72), Size = new Size(760, 24) };
        aiPanel.Controls.AddRange([titleLabel, _videoTitle, _titleAi, _uploadVideo, _videoConsent]);

        secimBilgisi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "0 şarkı seçildi",
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        secimBilgisi.Appearance.Options.UseForeColor = true;
        secimBilgisi.Appearance.Options.UseFont = true;
        secimBilgisi.ToolTip = "En az bir, konserin belirlediği en fazla şarkı sayısı kadar seçim yapabilirsiniz.";

        gonder = new SimpleButton
        {
            Text = "Oyları Gönder",
            Dock = DockStyle.Right,
            Size = new Size(176, 44),
            Enabled = false,
            Appearance =
            {
                BackColor = Color.FromArgb(191, 48, 111),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            }
        };
        gonder.Appearance.Options.UseBackColor = true;
        gonder.Appearance.Options.UseForeColor = true;
        gonder.Appearance.Options.UseFont = true;
        UiTheme.SetSvgIcon(gonder, "svgimages/arrows/next.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        gonder.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.RightCenter;

        var footerGap = new PanelControl { Dock = DockStyle.Right, Width = 8, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        footerGap.Appearance.Options.UseBackColor = true;
        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(_songAi);
        footer.Controls.Add(footerGap);
        footer.Controls.Add(gonder);
        card.Controls.Add(grid);
        card.Controls.Add(footer);
        card.Controls.Add(header);
        card.Controls.Add(aiPanel);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
    }
}
