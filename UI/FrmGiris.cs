using DevExpress.XtraEditors;
using KonserSetlist.DataAccess;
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
        UpdateNavigationButtons();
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
