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
        ClientSize = new Size(640, 440);
        MinimumSize = new Size(560, 360);
        StartPosition = FormStartPosition.CenterParent;
        var heading = new LabelControl
        {
            Text = availableSlots > 0 ? "Seçtiklerine benzeyen şarkılar" : "Öneriler hazır · seçim limitin dolu",
            Dock = DockStyle.Top,
            Height = 48,
            Appearance = { Font = new Font("Segoe UI", 14F, FontStyle.Bold), ForeColor = Color.White }
        };
        heading.Appearance.Options.UseFont = true;
        heading.Appearance.Options.UseForeColor = true;
        var grid = new GridControl { Dock = DockStyle.Fill, DataSource = suggestions.Select(item => new SuggestionRow(item.Id, songNames.GetValueOrDefault(item.Id, "Repertuvar şarkısı"), item.Reason)).ToList() };
        _view = new GridView(grid) { OptionsView = { ShowGroupPanel = false, ShowIndicator = false, ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False }, OptionsBehavior = { Editable = false, ReadOnly = true }, RowHeight = 36 };
        grid.MainView = _view;
        grid.ViewCollection.Add(_view);
        var footer = new PanelControl { Dock = DockStyle.Bottom, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        var close = new SimpleButton { Text = "Kapat", Dock = DockStyle.Right, Size = new Size(112, 44), DialogResult = DialogResult.Cancel };
        var choose = new SimpleButton { Text = "Seçime ekle", Dock = DockStyle.Right, Size = new Size(144, 44), Appearance = { BackColor = Color.FromArgb(191, 48, 111), ForeColor = Color.White } };
        choose.Appearance.Options.UseBackColor = true;
        choose.Appearance.Options.UseForeColor = true;
        choose.Click += (_, _) =>
        {
            var row = _view.GetFocusedRow() as SuggestionRow;
            if (row is null) { KonserMesajKutusu.Show("Önce bir öneri seç.", "Şarkı seçilmedi"); return; }
            if (availableSlots <= 0) { KonserMesajKutusu.Show("Şarkı limitin dolu. Ana listeden bir şarkı çıkardıktan sonra öneriyi ekleyebilirsin.", "Seçim limiti dolu"); return; }
            SelectedSongId = row.Id;
            DialogResult = DialogResult.OK;
            Close();
        };
        footer.Controls.Add(close);
        footer.Controls.Add(choose);
        Controls.Add(grid);
        Controls.Add(footer);
        Controls.Add(heading);
        _ = new TemaGridKaydirma(this, grid, _view);
        UiTheme.Apply(this);
        AcceptButton = choose;
        CancelButton = close;
    }
}
