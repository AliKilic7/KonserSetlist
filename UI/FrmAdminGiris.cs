using DevExpress.XtraEditors;
using KonserSetlist.DataAccess;
using Microsoft.EntityFrameworkCore;
using System.Net.Http;

namespace KonserSetlist.UI;

internal sealed record AdminOturumu(string AccessToken, DateTime SonKullanimUtc, int AdminId, string Eposta)
{
    public bool GecerliMi => DateTime.UtcNow < SonKullanimUtc;
}

public sealed class FrmAdminGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly TextEdit _email;
    private readonly TextEdit _password;
    private readonly SimpleButton _login;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<XtraForm>? NavigateToPage { get; set; }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmAdminGiris(DbContextOptions<KonserDbContext> options)
    {
        _options = options;
        Text = "Çal Bakalım · Admin girişi";
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(720, 560);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10F);
        KeyPreview = true;

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill };
        var host = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        backdrop.Controls.Add(host);
        Controls.Add(backdrop);
        var eyebrow = SayfaDuzeni.UstEtiket("Yönetim");
        var heroTitle = SayfaDuzeni.Baslik("Admin merkezi", SayfaDuzeni.GorunumYazisi);
        var heroInfo = SayfaDuzeni.Aciklama("Grup hesaplarını, videoları ve oylama hareketlerini tek yerden yönet. Uzak bağlantılarda HTTPS kullanılır.", SayfaDuzeni.GirisYazisi);
        var card = new GlassCardPanel { UseAccentFrame = true, Size = new Size(SayfaDuzeni.KimlikKartGenisligi, 400) };
        _email = new TextEdit();
        _email.Properties.NullValuePrompt = "admin@local";
        _email.Properties.NullValuePromptShowForEmptyValue = true;
        _password = new TextEdit();
        _password.Properties.UseSystemPasswordChar = true;
        _login = SayfaDuzeni.Birincil(new SimpleButton { Text = "Admin paneline gir" });
        UiTheme.SetSvgIcon(_login, "svgimages/arrows/next.svg", new Size(16, 16), DevExpress.XtraEditors.ImageLocation.MiddleRight);
        new DikeyYigin(card)
            .Ekle(SayfaDuzeni.Baslik("Admin girişi", SayfaDuzeni.KartBasligiYazisi))
            .Ekle(SayfaDuzeni.Aciklama("Admin hesabınla giriş yap."), SayfaDuzeni.Bosluk1)
            .Alan("Admin e-posta adresi", _email)
            .Alan("Admin parolası", _password)
            .Ekle(_login, SayfaDuzeni.Bosluk3, SayfaDuzeni.BirincilButonYuksekligi)
            .Yerlestir();
        SayfaDuzeni.KimlikDuzeni(host, eyebrow, heroTitle, heroInfo, card);
        UiTheme.Apply(this);
        AcceptButton = _login;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape) return;
            e.Handled = true;
            BackRequested?.Invoke();
        };
        _login.Click += async (_, _) => await LoginAsync();
        _password.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            await LoginAsync();
        };
    }

    private async Task LoginAsync()
    {
        if (_login.Enabled is false) return;
        _login.Enabled = false;
        try
        {
            var session = await BackendApiClient.YoneticiGirisiAsync(_email.Text ?? "", _password.Text ?? "");
            _email.Text = string.Empty;
            _password.Text = string.Empty;
            NavigateToPage?.Invoke(new FrmAdminPaneli(session, _options));
        }
        catch (UnauthorizedAccessException ex)
        {
            _password.SelectAll();
            _password.Focus();
            KonserMesajKutusu.Show(ex.Message, "Admin girişi başarısız", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (HttpRequestException)
        {
            KonserMesajKutusu.Show(
                "Backend API'ye ulaşılamadı. Önce Backend projesini çalıştırın ve KONSERSETLIST_API_BASE_URL ayarını kontrol edin.",
                "Backend bağlantısı yok",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Admin girişi başarısız", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed) _login.Enabled = true;
        }
    }
}
