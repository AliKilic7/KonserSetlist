using DevExpress.XtraEditors;
using KonserSetlist.DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.UI;

public partial class FrmGiris : XtraForm
{
    private readonly DbContextOptions<KonserDbContext> _options;
    private readonly List<Control> _history = [];
    private int _historyIndex;

    public FrmGiris(DbContextOptions<KonserDbContext> options)
    {
        _options = options;
        InitializeComponent();
        UiTheme.Apply(this);
        _history.Add(homePage);
        seyirciBtn.Click += (_, _) => NavigateToPage(new FrmSeyirciGiris(_options));
        sanatciBtn.Click += (_, _) => NavigateToPage(new FrmSanatciGiris(_options));
        backBtn.Click += (_, _) => GoBack();
        forwardBtn.Click += (_, _) => GoForward();
        yedekDisariAktarBtn.Click += async (_, _) => await VeritabaniYedeginiDisariAktarAsync();
        UpdateNavigationButtons();
    }

    private async Task VeritabaniYedeginiDisariAktarAsync()
    {
        if (KonserMesajKutusu.Show(
                "Dışa aktarılan yedek bilet seri numaralarını ve sanatçı hesap bilgilerini içerir. Dosyayı yalnızca güvendiğiniz bir konuma kaydedip başkalarıyla paylaşmayın. Devam edilsin mi?",
                "Yedek verisi hakkında",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        using var dialog = new SaveFileDialog
        {
            Title = "Veritabanı yedeğini kaydet",
            Filter = "SQLite veritabanı yedeği (*.db)|*.db",
            DefaultExt = "db",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"konser-setlist-yedek-{DateTime.Now:yyyyMMdd-HHmmss}.db"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        yedekDisariAktarBtn.Enabled = false;
        try
        {
            await using var db = new KonserDbContext(_options);
            var databasePath = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
            var exportedPath = await Task.Run(() => SqliteVeritabaniYedeklemeServisi.YedegiDisariAktar(databasePath, dialog.FileName));
            KonserMesajKutusu.Show(
                $"Doğrulanmış veritabanı yedeği kaydedildi:\n{exportedPath}\n\nDosyada bilet seri numaraları ve grup hesap bilgileri bulunur. Güvenli konumda saklayın.",
                "Yedek hazır");
        }
        catch (Exception ex)
        {
            KonserMesajKutusu.Show(ex.Message, "Yedek dışa aktarılamadı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { yedekDisariAktarBtn.Enabled = true; }
    }

    private void NavigateToPage(XtraForm page)
    {
        if (_historyIndex < _history.Count - 1)
        {
            foreach (var oldPage in _history.Skip(_historyIndex + 1))
            {
                contentHost.Controls.Remove(oldPage);
                oldPage.Dispose();
            }
            _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
        }

        SetPageNavigation(page);
        _history.Add(page);
        _historyIndex = _history.Count - 1;
        ShowCurrentPage();
    }

    private void SetPageNavigation(XtraForm page)
    {
        switch (page)
        {
            case FrmSanatciGiris artistLogin:
                artistLogin.NavigateToPage = NavigateToPage;
                artistLogin.BackRequested = GoBack;
                break;
            case FrmSeyirciGiris spectatorLogin:
                spectatorLogin.NavigateToPage = NavigateToPage;
                spectatorLogin.BackRequested = GoBack;
                break;
            case FrmSanatciPaneli artistPanel:
                artistPanel.BackRequested = GoBack;
                break;
            case FrmSeyirciOylama votingPage:
                votingPage.BackRequested = GoBack;
                break;
        }
    }

    private void GoBack()
    {
        if (_historyIndex <= 0) return;
        _historyIndex--;
        ShowCurrentPage();
    }

    private void GoForward()
    {
        if (_historyIndex >= _history.Count - 1) return;
        _historyIndex++;
        ShowCurrentPage();
    }

    private void ShowCurrentPage()
    {
        foreach (Control page in contentHost.Controls)
        {
            if (page is XtraForm form) form.Hide();
            else page.Visible = false;
        }

        var current = _history[_historyIndex];
        if (current is XtraForm childForm)
        {
            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            childForm.ShowInTaskbar = false;
        }
        if (!contentHost.Controls.Contains(current)) contentHost.Controls.Add(current);
        current.Dock = DockStyle.Fill;

        if (current is XtraForm child)
        {
            child.Show();
        }
        else
        {
            current.Visible = true;
        }

        current.BringToFront();
        navBar.BringToFront();
        UpdateNavigationButtons();
    }

    private void UpdateNavigationButtons()
    {
        backBtn.Enabled = _historyIndex > 0;
        forwardBtn.Enabled = _historyIndex < _history.Count - 1;
    }
}
