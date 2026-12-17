using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace KonserSetlist.UI;

internal sealed class SarkiOneriDialog : XtraForm
{
    private sealed record SuggestionRow(int Id, string Sarki, string Neden);
    private readonly GridView _view;
    public int? SelectedSongId { get; private set; }

    public SarkiOneriDialog(IReadOnlyList<SongSuggestionItem> suggestions, IReadOnlyDictionary<int, string> songNames, int availableSlots)
    {
        Text = "Sana benzeyen şarkılar";
        ClientSize = new Size(640, 480);
        MinimumSize = new Size(560, 400);
        StartPosition = FormStartPosition.CenterParent;
        var card = new GlassCardPanel { Dock = DockStyle.Fill, Padding = new Padding(24) };
        var body = new KonserArkaPlanPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var heading = SayfaDuzeni.Baslik(availableSlots > 0 ? "Seçtiklerine benzeyen şarkılar" : "Öneriler hazır · seçim limitin dolu", SayfaDuzeni.KartBasligiYazisi);
        heading.Dock = DockStyle.Top;
        heading.Height = 48;
        var grid = new GridControl { Dock = DockStyle.Fill, DataSource = suggestions.Select(item => new SuggestionRow(item.Id, songNames.GetValueOrDefault(item.Id, "Repertuvar şarkısı"), item.Reason)).ToList() };
        _view = new GridView(grid) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False, RowAutoHeight = true }, OptionsBehavior = { Editable = false, ReadOnly = true } };
        grid.MainView = _view;
        grid.ViewCollection.Add(_view);
        // Explicit columns: auto-populated ones showed the raw "Id" and "Sarki"
        // headers. The Id stays on the row object for the "Seçime ekle" action.
        _view.OptionsBehavior.AutoPopulateColumns = false;
        _view.Columns.Clear();
        _view.Columns.AddVisible(nameof(SuggestionRow.Sarki), "Şarkı").Width = 200;
        var reason = _view.Columns.AddVisible(nameof(SuggestionRow.Neden), "Neden");
        reason.Width = 360;
        // Reasons are full sentences: wrap them instead of cutting with "…".
        var wrap = new DevExpress.XtraEditors.Repository.RepositoryItemMemoEdit { WordWrap = true };
        grid.RepositoryItems.Add(wrap);
        reason.ColumnEdit = wrap;
        _view.OptionsView.ColumnAutoWidth = true;
        var close = SayfaDuzeni.Ikincil(new SimpleButton { Text = "Kapat", Width = 112, DialogResult = DialogResult.Cancel });
        var choose = SayfaDuzeni.Birincil(new SimpleButton { Text = "Seçime ekle", Width = 152 });
        var footer = SayfaDuzeni.AracCubugu([], [close, choose], bottomGap: 0);
        footer.Dock = DockStyle.Bottom;
        var gap = new PanelControl { Dock = DockStyle.Bottom, Height = 24, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Appearance = { BackColor = Color.Transparent } };
        choose.Click += (_, _) =>
        {
            var row = _view.GetFocusedRow() as SuggestionRow;
            if (row is null) { KonserMesajKutusu.Show("Önce bir öneri seç.", "Şarkı seçilmedi"); return; }
            if (availableSlots <= 0) { KonserMesajKutusu.Show("Şarkı limitin dolu. Ana listeden bir şarkı çıkardıktan sonra öneriyi ekleyebilirsin.", "Seçim limiti dolu"); return; }
            SelectedSongId = row.Id;
            DialogResult = DialogResult.OK;
            Close();
        };
        card.Controls.Add(grid);
        card.Controls.Add(gap);
        card.Controls.Add(footer);
        card.Controls.Add(heading);
        body.Controls.Add(card);
        Controls.Add(body);
        UiTheme.Apply(this);
        _view.OptionsView.RowAutoHeight = true; // the theme defaults grids to fixed 40px rows
        AcceptButton = choose;
        CancelButton = close;
    }
}
