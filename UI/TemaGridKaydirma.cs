using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;

namespace KonserSetlist.UI;

internal sealed class TemaGridKaydirma : IDisposable
{
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly Control _host;
    private readonly TemaKaydirmaCubugu _scrollbar;
    private readonly EventHandler _metricsChanged;

    public TemaGridKaydirma(Control host, GridControl grid, GridView view)
    {
        _grid = grid;
        _view = view;
        _host = host;
        _scrollbar = new TemaKaydirmaCubugu { Dock = DockStyle.Right, Width = 16 };
        _view.VertScrollVisibility = ScrollVisibility.Never;
        _scrollbar.ValueChanged += value => _view.TopRowIndex = value;
        _metricsChanged = (_, _) => UpdateMetrics();
        _view.TopRowChanged += _metricsChanged;
        _view.RowCountChanged += _metricsChanged;
        _grid.Resize += _metricsChanged;
        if (!ReferenceEquals(_grid.Parent, host)) host.Controls.Add(_grid);
        host.Controls.Add(_scrollbar);
        host.Resize += _metricsChanged;
        host.Disposed += HostDisposed;
        UpdateMetrics();
    }

    private void HostDisposed(object? sender, EventArgs e) => Dispose();

    private void UpdateMetrics()
    {
        if (_grid.IsDisposed || _scrollbar.IsDisposed) return;
        var rowHeight = Math.Max(1, _view.RowHeight);
        var contentHeight = Math.Max(0, _grid.ClientSize.Height - _view.ColumnPanelRowHeight);
        var viewport = Math.Max(1, contentHeight / rowHeight);
        _scrollbar.SetMetrics(Math.Max(0, _view.RowCount - viewport), viewport);
        _scrollbar.SetPosition(_view.TopRowIndex);
    }

    public void Dispose()
    {
        _view.TopRowChanged -= _metricsChanged;
        _view.RowCountChanged -= _metricsChanged;
        _grid.Resize -= _metricsChanged;
        _host.Resize -= _metricsChanged;
        _host.Disposed -= HostDisposed;
        _scrollbar.Dispose();
    }
}
