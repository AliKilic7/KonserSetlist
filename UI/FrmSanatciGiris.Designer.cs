using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSanatciGiris
{
    private LookUpEdit sanatciSec = null!;
    private TextEdit sifre = null!;
    private SimpleButton girisBtn = null!;
    private PanelControl splitLayout = null!;

    private void InitializeComponent()
    {
        Text = "Sanatçı / Grup Girişi";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(720, 560);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        KeyPreview = true;

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        splitLayout = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Appearance = { BackColor = Color.Transparent }
        };
        backdrop.Controls.Add(splitLayout);
        Controls.Add(backdrop);

        var eyebrow = SayfaDuzeni.UstEtiket("Sanatçı / grup");
        var title = SayfaDuzeni.Baslik("Sahneni sen yönet", SayfaDuzeni.GorunumYazisi);
        var info = SayfaDuzeni.Aciklama("Konserlerini planla, repertuvarını düzenle, setlistini seyircinle birlikte oluştur.", SayfaDuzeni.GirisYazisi);

        var card = new GlassCardPanel { Size = new Size(SayfaDuzeni.KimlikKartGenisligi, 400), UseAccentFrame = true };
        sanatciSec = new LookUpEdit();
        sanatciSec.Properties.DisplayMember = "Ad";
        sanatciSec.Properties.ValueMember = "Id";
        sanatciSec.Properties.NullText = "Listeden grup seçin";
        sifre = new TextEdit();
        sifre.Properties.UseSystemPasswordChar = true;
        girisBtn = SayfaDuzeni.Birincil(new SimpleButton { Text = "Yönetim paneline gir" });
        UiTheme.SetSvgIcon(girisBtn, "svgimages/arrows/next.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        var accountNotice = SayfaDuzeni.Not("Sanatçı / grup hesapları yönetici tarafından oluşturulur.");

        var stack = new DikeyYigin(card)
            .Ekle(SayfaDuzeni.Baslik("Hesabına giriş yap", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Grubunu seç ve sana verilen şifreyi gir."), SayfaDuzeni.Bosluk1)
            .Alan("Sanatçı / grup", sanatciSec)
            .Alan("Grup şifresi", sifre)
            .Ekle(girisBtn, SayfaDuzeni.Bosluk3, SayfaDuzeni.BirincilButonYuksekligi)
            .Ekle(accountNotice, SayfaDuzeni.Bosluk2);
        stack.Yerlestir();
        SayfaDuzeni.KimlikDuzeni(splitLayout, eyebrow, title, info, card);
        AcceptButton = girisBtn;
    }
}
