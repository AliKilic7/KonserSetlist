using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSanatciGiris
{
    private LookUpEdit sanatciSec = null!;
    private TextEdit sifre = null!;
    private SimpleButton girisBtn = null!, geriBtn = null!;
    private PanelControl splitLayout = null!;

    private void InitializeComponent()
    {
        Text = "Sanatçı / Grup Girişi";
        ClientSize = new Size(900, 570);
        MinimumSize = new Size(900, 540);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(9, 12, 27);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, UseWoodTexture = true };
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
            Text = "Sahneni\nsen yönet",
            Location = Point.Empty,
            Size = new Size(368, 176),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 26F, FontStyle.Bold), ForeColor = Color.White }
        };
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseFont = true;
        var info = new LabelControl
        {
            Text = "Konserlerini planla, repertuvarını\ndüzenle, setlistini seyircinle oluştur.",
            Location = Point.Empty,
            Size = new Size(360, 64),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(219, 223, 238) }
        };
        info.Appearance.Options.UseForeColor = true;
        info.Appearance.Options.UseFont = true;

        var card = new GlassCardPanel { Location = Point.Empty, Size = new Size(392, 480) };
        var cardTitle = new LabelControl
        {
            Text = "Hesabına giriş yap",
            Location = new Point(32, 24),
            Size = new Size(320, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        cardTitle.Appearance.Options.UseForeColor = true;
        cardTitle.Appearance.Options.UseFont = true;
        var selectLabel = new LabelControl { Text = "Sanatçı / grup", Location = new Point(32, 88), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(187, 188, 207) } };
        selectLabel.Appearance.Options.UseForeColor = true;
        selectLabel.Appearance.Options.UseFont = true;
        sanatciSec = new LookUpEdit { Location = new Point(32, 120), Size = new Size(328, 40) };
        sanatciSec.Properties.DisplayMember = "Ad";
        sanatciSec.Properties.ValueMember = "Id";
        sanatciSec.Properties.NullText = "Listeden grup seçin";

        var passwordLabel = new LabelControl { Text = "Grup şifresi", Location = new Point(32, 176), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(187, 188, 207) } };
        passwordLabel.Appearance.Options.UseForeColor = true;
        passwordLabel.Appearance.Options.UseFont = true;
        sifre = new TextEdit { Location = new Point(32, 208), Size = new Size(328, 40) };
        sifre.Properties.UseSystemPasswordChar = true;
        girisBtn = new SimpleButton { Text = "Yönetim paneline gir", Location = new Point(32, 272), Size = new Size(328, 56), Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White } };
        UiTheme.SetSvgIcon(girisBtn, "svgimages/arrows/next.svg", new Size(18, 18), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        girisBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        girisBtn.Appearance.Options.UseBackColor = true;
        girisBtn.Appearance.Options.UseForeColor = true;
        girisBtn.Appearance.Options.UseFont = true;
        var accountNotice = new LabelControl
        {
            Text = "Sanatçı / grup hesapları yönetici tarafından oluşturulur.",
            Location = new Point(32, 344),
            Size = new Size(328, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(180, 188, 211) }
        };
        accountNotice.Appearance.Options.UseFont = true;
        accountNotice.Appearance.Options.UseForeColor = true;
        geriBtn = new SimpleButton { Text = "Geri", Location = new Point(32, 408), Size = new Size(120, 40), Appearance = { BackColor = Color.FromArgb(42, 38, 64), ForeColor = Color.White } };
        UiTheme.SetSvgIcon(geriBtn, "svgimages/arrows/prev.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleLeft);
        geriBtn.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        geriBtn.Appearance.Options.UseBackColor = true;
        geriBtn.Appearance.Options.UseForeColor = true;

        card.Controls.AddRange([cardTitle, selectLabel, sanatciSec, passwordLabel, sifre, girisBtn, accountNotice, geriBtn]);
        splitLayout.Controls.AddRange([title, info, card]);
        void LayoutArtistLogin()
        {
            var scale = splitLayout.DeviceDpi / 96f;
            var gap = (int)Math.Round(48 * scale);
            var compositionWidth = title.Width + gap + card.Width;
            var left = Math.Max((int)Math.Round(24 * scale), (splitLayout.ClientSize.Width - compositionWidth) / 2);
            var cardTop = Math.Max((int)Math.Round(16 * scale), (splitLayout.ClientSize.Height - card.Height) / 2);
            title.Location = new Point(left, cardTop + (int)Math.Round(92 * scale));
            info.Location = new Point(left + (int)Math.Round(8 * scale), title.Bottom + (int)Math.Round(24 * scale));
            card.Location = new Point(left + title.Width + gap, cardTop);
        }
        splitLayout.Resize += (_, _) => LayoutArtistLogin();
        splitLayout.DpiChangedAfterParent += (_, _) => LayoutArtistLogin();
        LayoutArtistLogin();
        AcceptButton = girisBtn;
        CancelButton = geriBtn;
    }
}
