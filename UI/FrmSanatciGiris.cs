using DevExpress.XtraEditors;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace KonserSetlist.UI;

public partial class FrmSanatciGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly int? _seciliSanatciId;
    private bool _girisSuruyor;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmSanatciGiris(DbContextOptions<KonserDbContext> options, int? seciliSanatciId = null)
    {
        _options = options;
        _seciliSanatciId = seciliSanatciId;
        InitializeComponent();
        UiTheme.Apply(this);
        AcceptButton = null;
        girisBtn.NotifyDefault(false);
        Load += (_, _) => GruplariYukle();
        girisBtn.Click += async (_, _) => await SanatciylaGirAsync();
        // Back lives in the app's top bar; Esc keeps the keyboard shortcut.
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape) return;
            e.Handled = true;
            BackRequested?.Invoke();
        };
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
            if (_seciliSanatciId is int artistId)
            {
                sanatciSec.EditValue = artistId;
                BeginInvoke(() => sifre.Focus());
            }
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
            var artist = await db.Sanatcilar.AsNoTracking().SingleOrDefaultAsync(x => x.Id == artistId)
                ?? throw new InvalidOperationException("Seçilen grup bulunamadı.");
            ArtistApiSession? apiSession = null;
            SanatciGirisSonucu? localResult = null;
            if (!string.IsNullOrWhiteSpace(artist.Eposta))
            {
                apiSession = await BackendApiClient.ArtistEmailLoginAsync(artist.Eposta, sifre.Text);
                if (apiSession.MustChangePasswordAtFirstLogin)
                {
                    var owner = Application.OpenForms.OfType<FrmGiris>().FirstOrDefault();
                    while (true)
                    {
                        using var passwordDialog = new SifreDegistirmeDialog(ilkGiris: true);
                        if (passwordDialog.ShowDialog(owner) != DialogResult.OK) return;
                        try
                        {
                            await BackendApiClient.ArtistPasswordChangeAsync(apiSession, passwordDialog.EskiSifre,
                                passwordDialog.YeniSifre, passwordDialog.TekrarSifre);
                            apiSession = apiSession with { MustChangePasswordAtFirstLogin = false };
                            break;
                        }
                        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "Şifre değiştirilemedi"); }
                    }
                }
            }
            else
            {
                localResult = await new SanatciGirisServisi(db).GirisDogrulaAsync(artistId, sifre.Text);
                if (!localResult.Basarili)
                {
                    XtraMessageBox.Show(localResult.Mesaj, localResult.Kilitli ? "Giriş geçici olarak kilitlendi" : "Giriş yapılamadı");
                    if (!localResult.Kilitli)
                    {
                        sifre.SelectAll();
                        sifre.Focus();
                    }
                    return;
                }

                if (localResult.IlkGirisSifreDegisimiZorunlu)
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
            }

            sifre.Text = "";
            NavigateToPage?.Invoke(new FrmSanatciPaneli(_options, artistId, apiSession));
        }
        catch (UnauthorizedAccessException ex)
        {
            XtraMessageBox.Show(ex.Message, "Giriş yapılamadı");
            sifre.SelectAll();
            sifre.Focus();
        }
        catch (Exception ex)
        {
            var logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KonserSetlist",
                "sanatci-giris-hatalari.log");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
                File.AppendAllText(logPath, $"[{DateTime.Now:O}] {ex}\r\n\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            XtraMessageBox.Show(
                "Sanatçı girişi sırasında beklenmeyen bir sorun oluştu. Ayrıntı hata kaydına alındı; uygulamayı yeniden açıp tekrar deneyebilirsin.",
                "Sanatçı girişi hatası");
        }
        finally
        {
            _girisSuruyor = false;
            if (!IsDisposed) girisBtn.Enabled = true;
        }
    }

}
