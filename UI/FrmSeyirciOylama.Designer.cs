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
    private GlassCardPanel aiPanel = null!;
    private TextEdit _videoTitle = null!;
    private CheckEdit _videoConsent = null!;
    private SimpleButton _titleAi = null!;
    private SimpleButton _songAi = null!;
    private SimpleButton _uploadVideo = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Oylaması";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(720, 560);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);

        // Shared content-page header: step eyebrow, concert as the page title and
        // artist · venue · rule as the description.
        var header = SayfaDuzeni.BaslikBandi("Seyirci · Adım 2 / 2", "Konser yükleniyor…", "Şarkılar hazırlanıyor.", out konserBaslik, out var detail);
        konserDetay = detail!;

        // Page body: the song card fills what is left, the optional video card
        // sits below it. On short windows the body scrolls rather than squeezing
        // the grid; the vote bar below stays pinned to the bottom edge.
        var body = new KonserArkaPlanPanel { Padding = new Padding(48, 24, 48, 24) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 16) };

        var listTitle = SayfaDuzeni.Baslik("Şarkılarını seç", SayfaDuzeni.BolumBasligiYazisi);
        listTitle.Dock = DockStyle.Top;
        listTitle.Height = 40;

        grid = new GridControl { Dock = DockStyle.Fill, MinimumSize = new Size(0, 160) };
        view = new GridView();
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsSelection.MultiSelect = true;
        view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsBehavior.Editable = false;

        // Sticky vote bar: selection count on the left, AI help and the primary
        // vote button on the right. Docked to the form, so it is visible at every
        // window size.
        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            Padding = new Padding(48, 16, 48, 16),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.White }
        };
        footer.Appearance.Options.UseBackColor = true;
        var footerRule = new PanelControl { Dock = DockStyle.Top, Height = 1, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.FromArgb(229, 229, 229) } };
        footerRule.Appearance.Options.UseBackColor = true;
        secimBilgisi = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "0 şarkı seçildi",
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(20, 20, 20) }
        };
        secimBilgisi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        secimBilgisi.Appearance.Options.UseTextOptions = true;
        secimBilgisi.ToolTip = "En az bir, konserin belirlediği en fazla şarkı sayısı kadar seçim yapabilirsiniz.";
        _songAi = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Benzer şarkı öner", Dock = DockStyle.Right, Width = 192 });
        UiTheme.SetSvgIcon(_songAi, "svgimages/miscellaneous/ai.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        gonder = SayfaDuzeni.Birincil(new SimpleButton { Text = "Oyları gönder", Dock = DockStyle.Right, Width = 192, Enabled = false });
        UiTheme.SetSvgIcon(gonder, "svgimages/arrows/next.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        var footerGap = new PanelControl { Dock = DockStyle.Right, Width = 8, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        footer.Controls.Add(secimBilgisi);
        footer.Controls.Add(_songAi);
        footer.Controls.Add(footerGap);
        footer.Controls.Add(gonder);
        footer.Controls.Add(footerRule);

        // Optional video sharing stays visually secondary: its own card under the
        // voting card, with the buttons on paper so they read as buttons.
        aiPanel = new GlassCardPanel
        {
            Dock = DockStyle.Bottom,
            Height = 136,
            Padding = new Padding(24, 16, 24, 16)
        };
        var videoGap = new PanelControl { Dock = DockStyle.Bottom, Height = 16, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        var titleLabel = SayfaDuzeni.Etiket("İSTEĞE BAĞLI · KONSER VİDEONU PAYLAŞ", SayfaDuzeni.UstEtiketYazisi, Color.FromArgb(104, 104, 104), 20);
        _videoTitle = new TextEdit { Properties = { AutoHeight = false, NullValuePrompt = "Konser anını kısaca anlat", NullValuePromptShowForEmptyValue = true } };
        _titleAi = SayfaDuzeni.Ikincil(new SimpleButton { Text = "AI başlık öner", Width = 152 });
        UiTheme.SetSvgIcon(_titleAi, "svgimages/miscellaneous/ai.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        _uploadVideo = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Video yükle", Width = 144 });
        UiTheme.SetSvgIcon(_uploadVideo, "svgimages/outlook%20inspired/glyph_video.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        _videoConsent = new CheckEdit { Text = "Videomun güvenlik ön incelemesi için AI'a gönderilmesini onaylıyorum (en fazla 25 MB)." };
        aiPanel.Controls.AddRange([titleLabel, _videoTitle, _titleAi, _uploadVideo, _videoConsent]);
        void LayoutVideoStrip()
        {
            int S(int value) => SayfaDuzeni.Olcekle(aiPanel, value);
            var left = aiPanel.Padding.Left;
            var right = aiPanel.ClientSize.Width - aiPanel.Padding.Right;
            titleLabel.SetBounds(left, aiPanel.Padding.Top, right - left, S(20));
            var row = titleLabel.Bottom + S(8);
            _uploadVideo.SetBounds(right - S(144), row, S(144), S(40));
            _titleAi.SetBounds(_uploadVideo.Left - S(8) - S(152), row, S(152), S(40));
            _videoTitle.SetBounds(left, row, Math.Max(S(160), _titleAi.Left - S(8) - left), S(40));
            // Below the whole row (buttons included), so the checkbox never slides under them.
            _videoConsent.SetBounds(left, row + S(40) + S(8), right - left, S(24));
        }
        aiPanel.Resize += (_, _) => LayoutVideoStrip();
        aiPanel.DpiChangedAfterParent += (_, _) => LayoutVideoStrip();
        LayoutVideoStrip();

        card.Controls.Add(grid);
        card.Controls.Add(listTitle);
        body.Controls.Add(card);
        body.Controls.Add(videoGap);
        body.Controls.Add(aiPanel);
        // Song card keeps at least 32 (padding) + 40 (title) + 160 (grid) px.
        Controls.Add(SayfaDuzeni.KaydirilabilirGovde(body, 232));
        Controls.Add(footer);
        Controls.Add(header);
    }
}
