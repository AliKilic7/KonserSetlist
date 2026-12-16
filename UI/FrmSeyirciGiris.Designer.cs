using DevExpress.XtraEditors;

namespace KonserSetlist.UI;

partial class FrmSeyirciGiris
{
    private LookUpEdit konserSec = null!;
    private TextEdit seriNo = null!;
    private SimpleButton girisBtn = null!;
    private PanelControl splitLayout = null!;

    private void InitializeComponent()
    {
        Text = "Seyirci Girişi";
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

        // Shared sign-in composition: eyebrow + display title + lead on the left,
        // a 400px card on the right (see SayfaDuzeni.KimlikDuzeni).
        var eyebrow = SayfaDuzeni.UstEtiket("Seyirci · Adım 1 / 2");
        var title = SayfaDuzeni.Baslik("Gecenin şarkılarını sen seç", SayfaDuzeni.GorunumYazisi);
        var info = SayfaDuzeni.Aciklama("Biletini doğrula, favori parçalarına oy ver ve setlistin parçası ol. Her bilet bir kez oy kullanabilir.", SayfaDuzeni.GirisYazisi);

        var card = new GlassCardPanel { Size = new Size(SayfaDuzeni.KimlikKartGenisligi, 400), UseAccentFrame = true };
        konserSec = new LookUpEdit();
        konserSec.Properties.DisplayMember = "Etiket";
        konserSec.Properties.ValueMember = "Id";
        konserSec.Properties.NullText = "Oylaması açık konseri seçin";
        konserSec.Properties.ShowHeader = false;
        konserSec.Properties.ShowFooter = false;
        seriNo = new TextEdit();
        seriNo.Properties.NullValuePrompt = "ÖRN. DUMAN-0001";
        seriNo.Properties.NullValuePromptShowForEmptyValue = true;
        girisBtn = SayfaDuzeni.Birincil(new SimpleButton { Text = "Bileti doğrula ve ilerle" });
        UiTheme.SetSvgIcon(girisBtn, "svgimages/arrows/next.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleRight);

        var stack = new DikeyYigin(card)
            .Ekle(SayfaDuzeni.Baslik("Biletini doğrula", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Konseri seç ve biletindeki seri numarasını gir."), SayfaDuzeni.Bosluk1)
            .Alan("Konser", konserSec)
            .Alan("Bilet seri numarası", seriNo)
            .Ekle(girisBtn, SayfaDuzeni.Bosluk3, SayfaDuzeni.BirincilButonYuksekligi);
        stack.Yerlestir();
        SayfaDuzeni.KimlikDuzeni(splitLayout, eyebrow, title, info, card);
        AcceptButton = girisBtn;
    }
}
