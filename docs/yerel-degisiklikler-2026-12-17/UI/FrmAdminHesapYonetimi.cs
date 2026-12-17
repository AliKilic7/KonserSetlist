using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace KonserSetlist.UI;

internal sealed class FrmAdminHesapYonetimi : XtraForm
{
    private readonly AdminOturumu _session;
    private readonly List<TemaGridKaydirma> _gridScrollbars = [];
    private readonly GridControl _admins;
    private readonly GridView _adminView;
    private readonly GridControl _members;
    private readonly GridView _memberView;
    private readonly GridControl _applications;
    private readonly GridView _applicationView;
    private readonly LookUpEdit _artistChoice;
    private IReadOnlyList<GrupOzetSatiri> _artists = [];
    private readonly SimpleButton _assignArtist;

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? BackRequested { get; set; }

    public FrmAdminHesapYonetimi(AdminOturumu session)
    {
        _session = session;
        Text = "Çal Bakalım · Hesaplar ve başvurular";
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(920, 600);

        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 88,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(24, 16, 24, 16),
            Appearance = { BackColor = UiTheme.Surface }
        };
        header.Appearance.Options.UseBackColor = true;
        var title = new LabelControl
        {
            Text = "Hesaplar ve başvurular",
            Location = new Point(24, 12),
            Size = new Size(640, 36),
            Appearance = { Font = new Font("Segoe UI", 18F, FontStyle.Bold) }
        };
        title.Appearance.Options.UseFont = true;
        var subtitle = new LabelControl
        {
            Text = "Kullanıcı e-posta adreslerini, adminleri ve sanatçı başvurularını yönetin.",
            Location = new Point(24, 48),
            Size = new Size(760, 24)
        };
        var back = new SimpleButton { Text = "Geri", Dock = DockStyle.Right, Width = 96 };
        back.Click += (_, _) => BackRequested?.Invoke();
        header.Controls.AddRange([title, subtitle, back]);

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var adminTab = new XtraTabPage { Text = "Admin hesapları" };
        var memberTab = new XtraTabPage { Text = "Kayıtlı kullanıcılar" };
        var applicationTab = new XtraTabPage { Text = "Sanatçı / grup başvuruları" };

        (_admins, _adminView) = CreateGrid();
        var adminActions = CreateActionBar();
        var refreshAdmins = CreateButton("Adminleri yenile", 160);
        var addAdmin = CreateButton("Admin hesabı ekle", 176, UiTheme.Primary);
        refreshAdmins.Location = new Point(8, 8);
        addAdmin.Location = new Point(176, 8);
        adminActions.Controls.AddRange([refreshAdmins, addAdmin]);
        adminTab.Controls.Add(_admins);
        adminTab.Controls.Add(adminActions);

        (_members, _memberView) = CreateGrid();
        var memberActions = CreateActionBar(104);
        _artistChoice = new LookUpEdit
        {
            Location = new Point(8, 8),
            Size = new Size(320, 40)
        };
        _artistChoice.Properties.NullText = "Aynı e-posta adresine bağlı sanatçıyı seçin";
        _artistChoice.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _artistChoice.Properties.DisplayMember = nameof(GrupOzetSatiri.Ad);
        _artistChoice.Properties.ValueMember = nameof(GrupOzetSatiri.Id);
        var refreshMembers = CreateButton("Kullanıcıları yenile", 176);
        refreshMembers.Location = new Point(344, 8);
        _assignArtist = CreateButton("Sanatçıya ata", 152, UiTheme.Primary);
        _assignArtist.Location = new Point(528, 8);
        memberActions.Controls.AddRange([_artistChoice, refreshMembers, _assignArtist]);
        memberTab.Controls.Add(_members);
        memberTab.Controls.Add(memberActions);

        (_applications, _applicationView) = CreateGrid();
        var applicationActions = CreateActionBar();
        var refreshApplications = CreateButton("Başvuruları yenile", 176);
        var approve = CreateButton("Başvuruyu onayla", 168, UiTheme.Primary);
        var reject = CreateButton("Başvuruyu reddet", 168);
        refreshApplications.Location = new Point(8, 8);
        approve.Location = new Point(192, 8);
        reject.Location = new Point(368, 8);
        applicationActions.Controls.AddRange([refreshApplications, approve, reject]);
        applicationTab.Controls.Add(_applications);
        applicationTab.Controls.Add(applicationActions);

        tabs.TabPages.AddRange([adminTab, memberTab, applicationTab]);
        _gridScrollbars.Add(new TemaGridKaydirma(adminTab, _admins, _adminView));
        _gridScrollbars.Add(new TemaGridKaydirma(memberTab, _members, _memberView));
        _gridScrollbars.Add(new TemaGridKaydirma(applicationTab, _applications, _applicationView));
        Controls.Add(tabs);
        Controls.Add(header);
        UiTheme.Apply(this);
        FormClosed += (_, _) => _gridScrollbars.ForEach(scrollbar => scrollbar.Dispose());

        refreshAdmins.Click += async (_, _) => await LoadAdminsAsync();
        addAdmin.Click += async (_, _) => await AddAdminAsync();
        refreshMembers.Click += async (_, _) => await LoadMembersAsync();
        _memberView.FocusedRowChanged += (_, _) => UpdateArtistChoices();
        _assignArtist.Click += async (_, _) => await AssignArtistAsync();
        refreshApplications.Click += async (_, _) => await LoadApplicationsAsync();
        approve.Click += async (_, _) => await DecideApplicationAsync(true);
        reject.Click += async (_, _) => await DecideApplicationAsync(false);
        Load += async (_, _) =>
        {
            await LoadAdminsAsync();
            await LoadMembersAsync();
            await LoadApplicationsAsync();
        };
    }

    private static (GridControl Grid, GridView View) CreateGrid()
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid)
        {
            OptionsView =
            {
                ShowGroupPanel = false,
                ShowIndicator = false,
                ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False,
                EnableAppearanceOddRow = true,
                ShowAutoFilterRow = true
            },
            OptionsBehavior = { Editable = false, ReadOnly = true },
            RowHeight = 40
        };
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        return (grid, view);
    }

    private static PanelControl CreateActionBar(int height = 56) => new()
    {
        Dock = DockStyle.Bottom,
        Height = height,
        Padding = new Padding(8),
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
    };

    private static SimpleButton CreateButton(string text, int width, Color? color = null)
    {
        var button = new SimpleButton { Text = text, Size = new Size(width, 40) };
        if (color is { } value)
        {
            button.Appearance.BackColor = value;
            button.Appearance.ForeColor = Color.White;
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
        }
        return button;
    }

    private async Task LoadAdminsAsync()
    {
        try
        {
            _admins.DataSource = await BackendApiClient.AdminlariGetirAsync(_session);
            _adminView.BestFitColumns();
            HideId(_adminView);
            Caption(_adminView, nameof(AdminHesabiSatiri.Eposta), "E-posta");
            Caption(_adminView, nameof(AdminHesabiSatiri.OlusturulduUtc), "Oluşturulma tarihi");
            Caption(_adminView, nameof(AdminHesabiSatiri.EtkinMi), "Etkin");
            _adminView.BestFitColumns();
        }
        catch (Exception ex) { ShowError(ex, "Admin hesapları yüklenemedi"); }
    }

    private async Task AddAdminAsync()
    {
        using var dialog = new AdminHesabiDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var account = await BackendApiClient.AdminHesabiOlusturAsync(_session, dialog.Eposta, dialog.Sifre);
            await LoadAdminsAsync();
            KonserMesajKutusu.Show($"Admin hesabı oluşturuldu: {account.Eposta}", "Admin hesabı eklendi");
        }
        catch (Exception ex) { ShowError(ex, "Admin hesabı eklenemedi"); }
    }

    private async Task LoadMembersAsync()
    {
        try
        {
            _members.DataSource = await BackendApiClient.ToplulukUyeleriniGetirAsync(_session);
            _memberView.BestFitColumns();
            HideId(_memberView);
            Caption(_memberView, nameof(ToplulukUyesiSatiri.Eposta), "E-posta");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.OlusturulduUtc), "Kayıt tarihi");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.Rol), "Rol");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.SanatciAdi), "Sanatçı / grup");
            Caption(_memberView, nameof(ToplulukUyesiSatiri.EtkinMi), "Etkin");
            _memberView.BestFitColumns();
            _artists = await BackendApiClient.GruplariGetirAsync(_session);
            UpdateArtistChoices();
        }
        catch (Exception ex) { ShowError(ex, "Kullanıcı hesapları yüklenemedi"); }
    }

    private void UpdateArtistChoices()
    {
        var member = _memberView.GetFocusedRow() as ToplulukUyesiSatiri;
        var choices = member is null
            ? Array.Empty<GrupOzetSatiri>()
            : _artists.Where(artist => string.Equals(artist.Eposta, member.Eposta, StringComparison.OrdinalIgnoreCase)).ToArray();
        _artistChoice.Properties.DataSource = choices;
        _artistChoice.EditValue = null;
        _assignArtist.Enabled = choices.Length > 0 && member is { EtkinMi: true, SanatciId: null };
    }

    private async Task AssignArtistAsync()
    {
        if (_memberView.GetFocusedRow() is not ToplulukUyesiSatiri member || _artistChoice.EditValue is not int artistId) return;
        if (KonserMesajKutusu.Show(
                $"{member.Eposta} adresli kullanıcıyı seçilen sanatçı hesabına atamak istiyor musunuz? Bu atamada sanatçı paneli parolası, kullanıcının kayıtlı hesabındaki parolayla eşitlenir.",
                "Sanatçı atamasını onayla", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.ToplulukUyesiniSanatciyaAtaAsync(_session, member.Id, artistId);
            await LoadMembersAsync();
            KonserMesajKutusu.Show("Sanatçı hesabı kullanıcıya atandı.", "Atama tamamlandı");
        }
        catch (Exception ex) { ShowError(ex, "Sanatçı ataması yapılamadı"); }
    }

    private async Task LoadApplicationsAsync()
    {
        try
        {
            _applications.DataSource = await BackendApiClient.GrupBasvurulariniGetirAsync(_session);
            _applicationView.BestFitColumns();
            HideId(_applicationView);
            Caption(_applicationView, nameof(GrupBasvuruSatiri.GrupAdi), "Sanatçı / grup");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Tur), "Tür");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Mesaj), "Başvuru notu");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Durum), "Durum");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.OlusturulduUtc), "Başvuru tarihi");
            Caption(_applicationView, nameof(GrupBasvuruSatiri.Eposta), "Başvuran e-posta");
            _applicationView.BestFitColumns();
        }
        catch (Exception ex) { ShowError(ex, "Başvurular yüklenemedi"); }
    }

    private async Task DecideApplicationAsync(bool approve)
    {
        if (_applicationView.GetFocusedRow() is not GrupBasvuruSatiri application) return;
        if (application.Durum != "Bekliyor")
        {
            KonserMesajKutusu.Show("Bu başvuru daha önce karara bağlanmış.", "Başvuru tamamlandı");
            return;
        }
        var action = approve ? "onaylamak" : "reddetmek";
        if (KonserMesajKutusu.Show($"{application.GrupAdi} başvurusunu {action} istediğinize emin misiniz?", "Başvuru kararı", MessageBoxButtons.YesNo, approve ? MessageBoxIcon.Question : MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            await BackendApiClient.GrupBasvurusuKarariVerAsync(_session, application.Id, approve);
            await LoadApplicationsAsync();
            if (approve) await LoadMembersAsync();
            KonserMesajKutusu.Show(approve ? "Başvuru onaylandı; kullanıcı sanatçı hesabına bağlandı." : "Başvuru reddedildi.", "Karar kaydedildi");
        }
        catch (Exception ex) { ShowError(ex, "Başvuru kararı kaydedilemedi"); }
    }

    private static void HideId(GridView view)
    {
        if (view.Columns["Id"] is { } id) id.Visible = false;
    }

    private static void Caption(GridView view, string field, string caption)
    {
        if (view.Columns[field] is { } column) column.Caption = caption;
    }

    private static void ShowError(Exception error, string title) =>
        KonserMesajKutusu.Show(error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
