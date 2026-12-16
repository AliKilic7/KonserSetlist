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
        ClientSize = new Size(560, 420);
        MinimumSize = new Size(560, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(9, 12, 27);
        Font = new Font("Segoe UI", 10F);

        var backdrop = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(32) };
        var heading = new LabelControl
        {
            Text = "Admin girişi",
            Location = new Point(32, 32),
            Size = new Size(480, 40),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold), ForeColor = Color.White }
        };
        heading.Appearance.Options.UseFont = true;
        heading.Appearance.Options.UseForeColor = true;
        var note = new LabelControl
        {
            Text = "Admin hesabınla giriş yap. Uzak bağlantılarda HTTPS kullanılır.",
            Location = new Point(32, 88),
            Size = new Size(480, 54),
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance = { Font = new Font("Segoe UI", 9F), ForeColor = Color.FromArgb(185, 190, 211) }
        };
        note.Appearance.Options.UseFont = true;
        note.Appearance.Options.UseForeColor = true;
        var label = new LabelControl
        {
            Text = "Admin parolası",
            Location = new Point(32, 168),
            Size = new Size(480, 24),
            Appearance = { Font = new Font("Segoe UI", 10F, FontStyle.Bold), ForeColor = Color.FromArgb(187, 188, 207) }
        };
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        var emailLabel = new LabelControl { Text = "Admin e-posta adresi", Location = new Point(32, 144), Size = new Size(480, 24) };
        emailLabel.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _email = new TextEdit { Location = new Point(32, 172), Size = new Size(480, 40) };
        _email.Properties.NullValuePrompt = "admin@local";
        _password = new TextEdit { Location = new Point(32, 244), Size = new Size(480, 40) };
        _password.Properties.UseSystemPasswordChar = true;
        label.Location = new Point(32, 216);
        var back = new SimpleButton { Text = "Geri", Location = new Point(248, 316), Size = new Size(112, 48) };
        _login = new SimpleButton
        {
            Text = "Admin paneline gir",
            Location = new Point(376, 316),
            Size = new Size(136, 48),
            Appearance = { BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White, Font = new Font("Segoe UI", 9F, FontStyle.Bold) }
        };
        _login.Appearance.Options.UseBackColor = true;
        _login.Appearance.Options.UseForeColor = true;
        _login.Appearance.Options.UseFont = true;
        card.Controls.AddRange([heading, note, emailLabel, _email, label, _password, back, _login]);
        backdrop.Controls.Add(card);
        Controls.Add(backdrop);
        UiTheme.Apply(this);
        AcceptButton = _login;
        CancelButton = back;
        back.Click += (_, _) => BackRequested?.Invoke();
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
