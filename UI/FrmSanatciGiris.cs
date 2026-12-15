using DevExpress.XtraEditors;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public partial class FrmSanatciGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private bool _girisSuruyor;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSanatciGiris(DbContextOptions<KonserDbContext> options)
    {
        _options = options;
        InitializeComponent();
        UiTheme.Apply(this);
        AcceptButton = null;
        girisBtn.NotifyDefault(false);
        Load += (_, _) => GruplariYukle();
        girisBtn.Click += async (_, _) => await SanatciylaGirAsync();
        yeniGrupBtn.Click += async (_, _) => await YeniGrupOlusturAsync();
        geriBtn.Click += (_, _) => BackRequested?.Invoke();
        sifre.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            await SanatciylaGirAsync();
        };
    }

    private void GruplariYukle()
    {
        try
        {
            using var db = new KonserDbContext(_options);
            sanatciSec.Properties.DataSource = db.Sanatcilar.AsNoTracking()
                .OrderBy(x => x.Ad)
                .Select(x => new { x.Id, x.Ad, x.Tur, x.YeniGrupMu })
                .ToList();
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Gruplar yüklenemedi"); }
    }

    private async Task SanatciylaGirAsync()
    {
        if (_girisSuruyor) return;
        _girisSuruyor = true;
        girisBtn.Enabled = false;
        try
        {
            if (sanatciSec.EditValue is null)
            {
                XtraMessageBox.Show("Lütfen listeden bir sanatçı veya grup seçin.", "Sanatçı seçilmedi");
                return;
            }

            var artistId = Convert.ToInt32(sanatciSec.EditValue);
            using var db = new KonserDbContext(_options);
            var result = await new SanatciGirisServisi(db).GirisDogrulaAsync(artistId, sifre.Text);
            if (!result.Basarili)
            {
                XtraMessageBox.Show(result.Mesaj, result.Kilitli ? "Giriş geçici olarak kilitlendi" : "Giriş yapılamadı");
                if (!result.Kilitli)
                {
                    sifre.SelectAll();
                    sifre.Focus();
                }
                return;
            }

            if (result.IlkGirisSifreDegisimiZorunlu)
            {
                var owner = Application.OpenForms.OfType<FrmGiris>().FirstOrDefault();
                while (true)
                {
                    using var passwordDialog = new SifreDegistirmeDialog(ilkGiris: true);
                    if (passwordDialog.ShowDialog(owner) != DialogResult.OK) return;
                    using var passwordDb = new KonserDbContext(_options);
                    var changed = await new SanatciSifreDegistirmeServisi(passwordDb).SifreDegistirAsync(
                        artistId, passwordDialog.EskiSifre, passwordDialog.YeniSifre, passwordDialog.TekrarSifre);
                    if (!changed.Basarili)
                    {
                        XtraMessageBox.Show(changed.Mesaj, "Şifre değiştirilemedi");
                        continue;
                    }
                    Program.BiletPdfGuncelle(_options);
                    break;
                }
            }

            sifre.Text = "";
            NavigateToPage?.Invoke(new FrmSanatciPaneli(_options, artistId));
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Sanatçı girişi hatası"); }
        finally
        {
            _girisSuruyor = false;
            if (!IsDisposed) girisBtn.Enabled = true;
        }
    }

    private async Task YeniGrupOlusturAsync()
    {
        try
        {
            var name = KonserGirdiKutusu.Show("Grup adını yaz.", "Yeni grup", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            var genre = KonserGirdiKutusu.Show("Grubun müzik türünü yaz.", "Müzik türü", "Alternatif Rock");

            using var db = new KonserDbContext(_options);
            var group = new Sanatci
            {
                Ad = name.Trim(),
                Tur = string.IsNullOrWhiteSpace(genre) ? "Belirtilmedi" : genre.Trim(),
                YeniGrupMu = true
            };
            group.SifreBelirle("Grup123");
            db.Sanatcilar.Add(group);
            db.SaveChanges();
            KonserBiletSeed.Ekle(db);
            Program.BiletPdfGuncelle(_options);
            GruplariYukle();
            sanatciSec.EditValue = group.Id;
            sifre.Text = "Grup123";
            await SanatciylaGirAsync();
            XtraMessageBox.Show("Yeni grubun başlangıç şifresi Grup123'tür. Yönetim panelindeki ‘Şifremi değiştir’ bölümünden istediğin zaman yenileyebilirsin.", "Grup oluşturuldu");
        }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Grup oluşturulamadı"); }
    }
}
