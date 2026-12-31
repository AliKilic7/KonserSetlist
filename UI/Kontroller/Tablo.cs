using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace KonserSetlist.UI;

public enum GridMultiSelectMode { RowSelect, CheckBoxRowSelect }

public sealed class ColumnOptions { public bool AllowEdit { get; set; } = true; public bool FixedWidth { get; set; } }

/// <summary>Tablonun bir sütunu; satır nesnesinin <see cref="FieldName"/> özelliğini gösterir.</summary>
public sealed class GridColumn
{
    private readonly GridView _view;
    private string? _caption;
    private bool _visible = true;
    private int _width = 75;
    private Type? _type;
    private PropertyInfo? _property;

    internal GridColumn(GridView view, string fieldName, Type? type)
    {
        _view = view;
        FieldName = fieldName;
        _type = type;
        AppearanceCell.Changed += view.Yenile;
        AppearanceHeader.Changed += view.Yenile;
    }

    public string FieldName { get; }
    public string Caption { get => _caption ?? ""; set { _caption = value; _view.Yenile(); } }
    public string GetCaption() => string.IsNullOrEmpty(_caption) ? FieldName : _caption;
    public Type ColumnType => _type ??= _view.OzellikTipi(FieldName) ?? typeof(object);
    public ColumnOptions OptionsColumn { get; } = new();
    public AppearanceObject AppearanceCell { get; } = new();
    public AppearanceObject AppearanceHeader { get; } = new();
    /// <summary>Tarih ve sayı değerleri için .NET biçim metni.</summary>
    public string FormatString { get; set; } = "";
    /// <summary>Uzun metni satırlara böler; satır yüksekliği metne göre büyür.</summary>
    public bool SatirlaraBol { get; set; }
    public int Width { get => _width; set { _width = Math.Max(20, value); _view.Yenile(); } }
    public bool Visible { get => _visible; set { if (_visible == value) return; _visible = value; _view.Yenile(); } }

    /// <summary>Görünen sütunlar arasındaki sıra; ayarlamak sütunu görünür yapar.</summary>
    public int VisibleIndex
    {
        get => _view.Columns.Gorunenler.IndexOf(this);
        set { _visible = value >= 0; if (value >= 0) _view.Columns.Tasi(this, value); _view.Yenile(); }
    }

    internal Rectangle Baslik;
    internal bool IsaretMi => (Nullable.GetUnderlyingType(ColumnType) ?? ColumnType) == typeof(bool);

    internal object? Oku(object row)
    {
        if (_property?.DeclaringType?.IsInstanceOfType(row) != true) _property = row.GetType().GetProperty(FieldName);
        return _property?.GetValue(row);
    }

    internal bool Yaz(object row, object? value)
    {
        Oku(row);
        if (_property is not { CanWrite: true }) return false;
        _property.SetValue(row, value);
        return true;
    }
}

public sealed class GridColumnCollection : IEnumerable<GridColumn>
{
    private readonly GridView _view;
    private readonly List<GridColumn> _columns = [];
    internal GridColumnCollection(GridView view) => _view = view;

    public int Count => _columns.Count;
    // Eksik sütun null döner; ekranlar "is null" ile denetler.
    public GridColumn this[string fieldName] => _columns.Find(column => column.FieldName == fieldName)!;
    public GridColumn AddVisible(string fieldName, string caption) { var column = Ekle(fieldName, null); column.Caption = caption; return column; }
    public void Clear() { _columns.Clear(); _view.Yenile(); }
    public IEnumerator<GridColumn> GetEnumerator() => _columns.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal GridColumn Ekle(string fieldName, Type? type) { var column = new GridColumn(_view, fieldName, type); _columns.Add(column); return column; }
    internal List<GridColumn> Gorunenler => _columns.FindAll(column => column.Visible);
    internal void Tasi(GridColumn column, int visibleIndex)
    {
        _columns.Remove(column);
        var visible = Gorunenler;
        if (visibleIndex >= visible.Count) _columns.Add(column);
        else _columns.Insert(_columns.IndexOf(visible[visibleIndex]), column);
    }
}

public sealed class GridViewOptions { public bool ColumnAutoWidth { get; set; } = true; public bool RowAutoHeight { get; set; } public bool ShowAutoFilterRow { get; set; } }
public sealed class GridBehaviorOptions { public bool Editable { get; set; } = true; public bool ReadOnly { get; set; } public bool AutoPopulateColumns { get; set; } = true; }
public sealed class GridSelectionOptions { public bool MultiSelect { get; set; } public GridMultiSelectMode MultiSelectMode { get; set; } }

public sealed class GridAppearances
{
    public AppearanceObject Row { get; } = new();
    public AppearanceObject EvenRow { get; } = new();
    public AppearanceObject FocusedRow { get; } = new();
    public AppearanceObject SelectedRow { get; } = new();
    public AppearanceObject HotTrackedRow { get; } = new();
    public AppearanceObject HeaderPanel { get; } = new();
    public AppearanceObject Empty { get; } = new();
    public AppearanceObject HorzLine { get; } = new();
}

public sealed class CellValueChangedEventArgs(int rowHandle, GridColumn column, object? value) : EventArgs
{
    public int RowHandle { get; } = rowHandle;
    public GridColumn Column { get; } = column;
    public object? Value { get; } = value;
}

public sealed class CustomColumnDisplayTextEventArgs(GridColumn column, object? value, string text) : EventArgs
{
    public GridColumn Column { get; } = column;
    public object? Value { get; } = value;
    public string DisplayText { get; set; } = text;
}

/// <summary>
/// Tablonun satır, sütun, seçim, sıralama ve süzme durumu. Satır tanıtıcısı (row handle),
/// sıralama ve süzme uygulanmış listedeki sıradır.
/// </summary>
public sealed class GridView
{
    private static readonly StringComparer Karsilastirici = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);
    private readonly HashSet<object> _selected = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, string> _filters = [];
    private List<object> _source = [];
    private List<object> _rows = [];
    private int _focused = -1;
    private GridColumn? _sortColumn;
    private bool _sortDescending;

    public GridView() => Columns = new GridColumnCollection(this);
    public GridView(GridControl grid) : this() => grid.MainView = this;

    internal GridControl? Grid { get; set; }
    public GridColumnCollection Columns { get; }
    public GridViewOptions OptionsView { get; } = new();
    public GridBehaviorOptions OptionsBehavior { get; } = new();
    public GridSelectionOptions OptionsSelection { get; } = new();
    public GridAppearances Appearance { get; } = new();
    public int RowHeight { get; set; } = 40;
    public int ColumnPanelRowHeight { get; set; } = 44;

    public event EventHandler? FocusedRowChanged;
    public event EventHandler? SelectionChanged;
    public event EventHandler? DataSourceChanged;
    public event EventHandler<CellValueChangedEventArgs>? CellValueChanged;
    public event EventHandler<CustomColumnDisplayTextEventArgs>? CustomColumnDisplayText;

    public int RowCount => _rows.Count;
    internal bool KutuylaSecim => OptionsSelection is { MultiSelect: true, MultiSelectMode: GridMultiSelectMode.CheckBoxRowSelect };
    internal GridColumn? SiralananSutun => _sortColumn;
    internal bool AzalanSira => _sortDescending;
    internal string Suzgec(GridColumn column) => _filters.GetValueOrDefault(column.FieldName, "");

    internal void Yenile() => Grid?.Yerlestir();

    internal void KaynakDegisti(object? source)
    {
        _source = (source as IEnumerable)?.Cast<object>().ToList() ?? [];
        _selected.Clear();
        ElemanTipi = source is null ? null : source.GetType().GetInterfaces().Append(source.GetType())
            .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
        if ((ElemanTipi is null || ElemanTipi == typeof(object)) && _source.Count > 0) ElemanTipi = _source[0].GetType();
        if (Columns.Count == 0 && OptionsBehavior.AutoPopulateColumns) PopulateColumns();
        SatirlariKur();
        _focused = _rows.Count > 0 ? 0 : -1;
        Grid?.BasaDon();
        Yenile();
        DataSourceChanged?.Invoke(this, EventArgs.Empty);
        FocusedRowChanged?.Invoke(this, EventArgs.Empty);
    }

    private Type? ElemanTipi { get; set; }
    internal Type? OzellikTipi(string field) => ElemanTipi?.GetProperty(field)?.PropertyType;

    public void PopulateColumns()
    {
        Columns.Clear();
        _sortColumn = null;
        if (ElemanTipi is null) return;
        foreach (var property in ElemanTipi.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (property.GetIndexParameters().Length == 0) Columns.Ekle(property.Name, property.PropertyType);
        Yenile();
    }

    private void SatirlariKur()
    {
        IEnumerable<object> rows = _source;
        foreach (var (field, text) in _filters)
            if (Columns[field] is { } column)
                rows = rows.Where(row => CultureInfo.GetCultureInfo("tr-TR").CompareInfo.IndexOf(Metin(row, column), text, CompareOptions.IgnoreCase) >= 0);
        if (_sortColumn is { } sort)
        {
            var comparer = Comparer<object?>.Create((a, b) => a is null ? b is null ? 0 : -1 : b is null ? 1
                : a is string s && b is string t ? Karsilastirici.Compare(s, t) : a is IComparable comparable && a.GetType() == b.GetType() ? comparable.CompareTo(b) : 0);
            rows = _sortDescending ? rows.OrderByDescending(sort.Oku, comparer) : rows.OrderBy(sort.Oku, comparer);
        }
        _rows = rows.ToList();
    }

    private void YenidenKur()
    {
        var focused = GetFocusedRow();
        SatirlariKur();
        _focused = focused is null ? -1 : _rows.IndexOf(focused);
        if (_focused < 0 && _rows.Count > 0) _focused = 0;
        Grid?.OdagiGoster();
        Yenile();
        if (!ReferenceEquals(focused, GetFocusedRow())) FocusedRowChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void Sirala(GridColumn column)
    {
        _sortDescending = _sortColumn == column && !_sortDescending;
        _sortColumn = column;
        YenidenKur();
    }

    internal void Suz(GridColumn column, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) _filters.Remove(column.FieldName); else _filters[column.FieldName] = text.Trim();
        YenidenKur();
    }

    // ── Satırlar ve değerler ────────────────────────────────────────────
    private bool Gecerli(int handle) => handle >= 0 && handle < _rows.Count;
    internal object Satir(int handle) => _rows[handle];
    public object? GetRow(int handle) => Gecerli(handle) ? _rows[handle] : null;
    public object? GetFocusedRow() => GetRow(_focused);
    public object? GetRowCellValue(int handle, string field) => Gecerli(handle) ? Columns[field]?.Oku(_rows[handle]) : null;
    public object? GetFocusedRowCellValue(string field) => GetRowCellValue(_focused, field);
    public int LocateByValue(string field, object value) => Columns[field] is { } column ? _rows.FindIndex(row => Equals(column.Oku(row), value)) : -1;

    public int FocusedRowHandle
    {
        get => _focused;
        set
        {
            var next = Gecerli(value) ? value : -1;
            if (next == _focused) return;
            _focused = next;
            Grid?.OdagiGoster();
            Grid?.Invalidate();
            FocusedRowChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public int TopRowIndex { get => Grid?.UstSatir ?? 0; set { if (Grid is { } grid) grid.UstSatir = value; } }

    internal string Metin(object row, GridColumn column)
    {
        var value = column.Oku(row);
        var text = value is null ? "" : value is IFormattable formattable && column.FormatString.Length > 0
            ? formattable.ToString(column.FormatString, CultureInfo.CurrentCulture) : value.ToString() ?? "";
        if (CustomColumnDisplayText is null) return text;
        var args = new CustomColumnDisplayTextEventArgs(column, value, text);
        CustomColumnDisplayText.Invoke(this, args);
        return args.DisplayText;
    }

    internal bool Duzenlenebilir(GridColumn column) => column.IsaretMi && column.OptionsColumn.AllowEdit && OptionsBehavior is { Editable: true, ReadOnly: false };

    internal void IsaretiDegistir(int handle, GridColumn column)
    {
        if (!Gecerli(handle) || !Duzenlenebilir(column)) return;
        var value = column.Oku(_rows[handle]) is not true;
        if (!column.Yaz(_rows[handle], value)) return;
        Grid?.Invalidate();
        CellValueChanged?.Invoke(this, new CellValueChangedEventArgs(handle, column, value));
    }

    // ── Seçim ───────────────────────────────────────────────────────────
    public int[] GetSelectedRows() => KutuylaSecim
        ? Enumerable.Range(0, _rows.Count).Where(handle => _selected.Contains(_rows[handle])).ToArray()
        : _focused >= 0 ? [_focused] : [];

    internal bool SeciliMi(int handle) => _selected.Contains(_rows[handle]);
    public void SelectRow(int handle) { if (Gecerli(handle) && _selected.Add(_rows[handle])) SecimDegisti(); }
    public void UnselectRow(int handle) { if (Gecerli(handle) && _selected.Remove(_rows[handle])) SecimDegisti(); }
    internal void SecimiCevir(int handle) { if (SeciliMi(handle)) UnselectRow(handle); else SelectRow(handle); }
    internal bool? TumSecim() { var count = _rows.Count(_selected.Contains); return count == 0 ? false : count == _rows.Count ? true : null; }
    internal void TumunuCevir()
    {
        if (TumSecim() == true) _selected.Clear(); else foreach (var row in _rows) _selected.Add(row);
        SecimDegisti();
    }
    private void SecimDegisti() { Grid?.Invalidate(); SelectionChanged?.Invoke(this, EventArgs.Empty); }

    // ── Genişlik ve dışa aktarma ────────────────────────────────────────
    /// <summary>Her sütunu başlığına ve hücre metinlerine göre genişletir.</summary>
    public void BestFitColumns()
    {
        if (Grid is null) return;
        var headerFont = Appearance.HeaderPanel.FontOr(Grid.Font);
        var rowFont = Appearance.Row.FontOr(Grid.Font);
        foreach (var column in Columns.Gorunenler)
        {
            var width = Cizim.Olc(column.GetCaption(), headerFont).Width + Cizim.Olcek(Grid, 54);
            if (!column.IsaretMi)
                foreach (var row in _rows.Take(300)) width = Math.Max(width, Cizim.Olc(Metin(row, column), rowFont).Width + Cizim.Olcek(Grid, 24));
            column.Width = (int)Math.Ceiling(width * 96f / Grid.DeviceDpi);
        }
    }

    /// <summary>Görünen sütunların başlıkları ve satır metinleri; dışa aktarma ve kopyalama bunu kullanır.</summary>
    internal TabloVerisi Veri()
    {
        var columns = Columns.Gorunenler;
        return new TabloVerisi(columns.Select(column => column.GetCaption()).ToList(), columns.Select(column => (float)column.Width).ToList(),
            _rows.Select(row => (IReadOnlyList<object?>)columns.Select(column => column.Oku(row) is var value && value is int or long or bool ? value : Metin(row, column)).ToList()).ToList());
    }

    public void ExportToPdf(string path) => TabloAktarimi.Pdf(Veri(), path);
    public void ExportToXlsx(string path) => TabloAktarimi.Xlsx(Veri(), path);
}

/// <summary>Bir <see cref="GridView"/> durumunu çizen ve fare/klavyeyi yöneten tablo.</summary>
public sealed class GridControl : Control
{
    private readonly DikeyCubuk _bar = new() { Ince = true, KucukAdim = 1, Visible = false };
    private readonly TextBox _filterBox = new() { BorderStyle = BorderStyle.None, Visible = false };
    private GridView _view;
    private object? _dataSource;
    private GridColumn? _filterColumn, _resizeColumn;
    private int _hot = -1, _resizeX, _resizeWidth;
    private string? _cellTip;
    private bool _layingOut;

    public GridControl()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        _view = new GridView { Grid = this };
        Size = new Size(400, 200);
        AccessibleRole = AccessibleRole.Table;
        Controls.Add(_bar);
        Controls.Add(_filterBox);
        _bar.Kaydirildi += Invalidate;
        _filterBox.TextChanged += (_, _) => { if (_filterColumn is { } column && _filterBox.Visible) _view.Suz(column, _filterBox.Text); };
        _filterBox.Leave += (_, _) => { _filterBox.Visible = false; Invalidate(); };
        _filterBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Enter or Keys.Escape or Keys.Down)) return;
            if (e.KeyCode == Keys.Escape) _filterBox.Clear();
            Focus();
            e.Handled = e.SuppressKeyPress = true;
        };
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public GridView MainView
    {
        get => _view;
        set
        {
            if (_view == value) return;
            _view.Grid = null;
            _view = value;
            _view.Grid = this;
            if (_dataSource is not null) _view.KaynakDegisti(_dataSource);
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? DataSource { get => _dataSource; set { _dataSource = value; _view.KaynakDegisti(value); } }

    private int S(int value) => Cizim.Olcek(this, value);
    private int BaslikYuksekligi => S(_view.ColumnPanelRowHeight);
    private int SuzgecYuksekligi => _view.OptionsView.ShowAutoFilterRow ? S(40) : 0;
    private int GovdeUstu => 1 + BaslikYuksekligi + SuzgecYuksekligi;
    private int KutuSutunu => _view.KutuylaSecim ? S(76) : 0;
    private int IcGenislik => Width - 2 - (_bar.Visible ? _bar.Width : 0);

    private int SatirYuksekligi(int handle)
    {
        var height = S(_view.RowHeight);
        if (_view.OptionsView.RowAutoHeight)
            foreach (var column in _view.Columns.Gorunenler)
                if (column.SatirlaraBol)
                    height = Math.Max(height, Cizim.Olc(_view.Metin(_view.Satir(handle), column), _view.Appearance.Row.FontOr(Font), Math.Max(20, column.Baslik.Width - S(12)), true).Height + S(16));
        return height + 1;
    }

    // ── Kaydırma ────────────────────────────────────────────────────────
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int UstSatir { get => _bar.Deger; set { _bar.Konumla(value); Invalidate(); } }
    internal void BasaDon() => _bar.Konumla(0);

    /// <summary>En alttaki satırlar tam sığacak şekilde en büyük üst satır.</summary>
    private int EnFazlaUst()
    {
        var free = Height - 1 - GovdeUstu;
        var index = _view.RowCount;
        while (index > 0 && (free -= SatirYuksekligi(index - 1)) >= 0) index--;
        return Math.Min(index, Math.Max(0, _view.RowCount - 1));
    }

    internal void OdagiGoster()
    {
        var row = _view.FocusedRowHandle;
        if (row < 0 || Height <= GovdeUstu) return;
        if (row < _bar.Deger) _bar.Konumla(row);
        while (row > _bar.Deger && AltKenar(row) > Height - 1) _bar.Konumla(_bar.Deger + 1);
    }

    private int AltKenar(int row)
    {
        var y = GovdeUstu;
        for (var i = _bar.Deger; i <= row; i++) y += SatirYuksekligi(i);
        return y;
    }

    // ── Yerleşim ────────────────────────────────────────────────────────
    internal void Yerlestir()
    {
        if (_layingOut || IsDisposed) return;
        _layingOut = true;
        try
        {
            SutunlariYerlestir();
            var total = 0;
            var body = Height - 1 - GovdeUstu;
            for (var i = 0; i < _view.RowCount && total <= body; i++) total += SatirYuksekligi(i);
            var needed = total > body && _view.RowCount > 1 && body > 0;
            var width = DikeyCubuk.Genislik(this);
            _bar.SetBounds(Width - 1 - width, 1 + BaslikYuksekligi, width, Math.Max(0, Height - 2 - BaslikYuksekligi));
            var maximum = needed ? Math.Max(1, EnFazlaUst()) : 0;
            _bar.Olcu(maximum, Math.Max(1, _view.RowCount - maximum));
            if (_bar.Visible != needed) { _bar.Visible = needed; SutunlariYerlestir(); }
        }
        finally { _layingOut = false; }
        Invalidate();
    }

    // Sabit genişlikli sütunlar korunur; kalan alan diğerlerine kendi genişlikleri oranında dağıtılır.
    private void SutunlariYerlestir()
    {
        var columns = _view.Columns.Gorunenler;
        var available = IcGenislik - KutuSutunu;
        var flexible = columns.Where(column => !column.OptionsColumn.FixedWidth).ToList();
        if (flexible.Count == 0) flexible = columns;
        var fixedWidth = columns.Except(flexible).Sum(column => S(column.Width));
        var share = Math.Max(flexible.Count * S(40), available - fixedWidth);
        var weight = Math.Max(1.0, flexible.Sum(column => (double)column.Width));
        double x = 1 + KutuSutunu;
        foreach (var column in columns)
        {
            var width = !_view.OptionsView.ColumnAutoWidth || !flexible.Contains(column) ? S(column.Width) : share * column.Width / weight;
            var left = (int)Math.Round(x);
            x += width;
            column.Baslik = new Rectangle(left, 1, (int)Math.Round(x) - left, BaslikYuksekligi);
        }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Yerlestir(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Yerlestir(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ── Çizim ───────────────────────────────────────────────────────────
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var look = _view.Appearance;
        var hairline = look.HorzLine.BackOr(UiTheme.Hairline);
        g.Clear(look.Empty.BackOr(UiTheme.Background));
        using var line = new Pen(hairline);
        using var headerBrush = new SolidBrush(look.HeaderPanel.BackOr(UiTheme.Background));
        var columns = _view.Columns.Gorunenler;
        var inner = IcGenislik;
        var rowFont = look.Row.FontOr(Font);

        // Satırlar
        var y = GovdeUstu;
        for (var i = _bar.Deger; i < _view.RowCount && y < Height - 1; i++)
        {
            var height = SatirYuksekligi(i);
            var bounds = new Rectangle(1, y, inner, height - 1);
            var row = _view.Satir(i);
            var style = _view.KutuylaSecim && _view.SeciliMi(i) ? look.SelectedRow
                : i == _view.FocusedRowHandle && (Focused || !_view.KutuylaSecim) ? Focused ? look.FocusedRow : look.SelectedRow
                : i == _hot ? look.HotTrackedRow : i % 2 == 1 ? look.EvenRow : look.Row;
            using (var back = new SolidBrush(style.BackOr(UiTheme.Surface))) g.FillRectangle(back, bounds);
            if (_view.KutuylaSecim) Kutu(g, new Rectangle(1, y, KutuSutunu, bounds.Height), _view.SeciliMi(i));
            foreach (var column in columns)
            {
                var cell = new Rectangle(column.Baslik.X, y, column.Baslik.Width, bounds.Height);
                if (column.IsaretMi) { Kutu(g, cell, column.Oku(row) is true); continue; }
                Cizim.Metin(g, _view.Metin(row, column), rowFont, style.ForeOr(UiTheme.TextColor), Rectangle.Inflate(cell, -S(6), 0),
                    column.SatirlaraBol ? Bolunen : column.AppearanceCell.TextOptions.HAlignment is HorzAlignment.Center ? Ortali : SayiMi(column) ? Sagda : Tekli);
            }
            g.DrawLine(line, 1, y + height - 1, inner, y + height - 1);
            y += height;
        }

        // Başlık
        g.FillRectangle(headerBrush, 1, 1, inner, BaslikYuksekligi);
        if (_bar.Visible) using (var corner = new SolidBrush(Palet.TabloKosesi)) g.FillRectangle(corner, inner + 1, 1, Width - inner - 2, BaslikYuksekligi);
        g.DrawLine(line, 1, BaslikYuksekligi, Width - 2, BaslikYuksekligi);
        if (_view.KutuylaSecim) Kutu(g, new Rectangle(1, 1, KutuSutunu, BaslikYuksekligi - 1), _view.RowCount > 0 && _view.TumSecim() == true, _view.TumSecim() is null);
        foreach (var column in columns)
        {
            var area = Rectangle.Inflate(column.Baslik, -S(6), 0);
            var sorted = _view.SiralananSutun == column;
            if (sorted)
            {
                area.Width -= S(14);
                Cizim.Ok(g, UiTheme.MutedTextColor, area.Right + S(8), area.Y + area.Height / 2f, S(3.5f), up: !_view.AzalanSira);
            }
            Cizim.Metin(g, column.GetCaption(), look.HeaderPanel.FontOr(Font), look.HeaderPanel.ForeOr(UiTheme.TextColor), area,
                column.AppearanceHeader.TextOptions.HAlignment == HorzAlignment.Center ? Ortali : Tekli);
        }

        // Süzme satırı
        if (SuzgecYuksekligi > 0)
        {
            var top = 1 + BaslikYuksekligi;
            using (var paper = new SolidBrush(UiTheme.Surface)) g.FillRectangle(paper, 1, top, inner, SuzgecYuksekligi - 1);
            g.DrawLine(line, 1, top + SuzgecYuksekligi - 1, inner, top + SuzgecYuksekligi - 1);
            foreach (var column in columns)
            {
                if (column.IsaretMi || column == _filterColumn && _filterBox.Visible) continue;
                var text = _view.Suzgec(column);
                Cizim.Metin(g, text.Length > 0 ? text : "Ara…", rowFont, text.Length > 0 ? UiTheme.TextColor : Palet.Ipucu, new Rectangle(column.Baslik.X + S(6), top, column.Baslik.Width - S(12), SuzgecYuksekligi - 1), Tekli);
            }
        }
        using var frame = new Pen(Palet.KutuKenari);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
    }

    private int S(float value) => (int)Math.Round(value * DeviceDpi / 96f);
    private static readonly TextOptions Tekli = new(() => { }) { Trimming = Trimming.EllipsisCharacter };
    private static readonly TextOptions Ortali = new(() => { }) { Trimming = Trimming.EllipsisCharacter, HAlignment = HorzAlignment.Center };
    private static readonly TextOptions Sagda = new(() => { }) { Trimming = Trimming.EllipsisCharacter, HAlignment = HorzAlignment.Far };
    private static readonly TextOptions Bolunen = new(() => { }) { WordWrap = WordWrap.Wrap };
    private static bool SayiMi(GridColumn column) => (Nullable.GetUnderlyingType(column.ColumnType) ?? column.ColumnType) is var type && (type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double));

    private void Kutu(Graphics g, Rectangle cell, bool isChecked, bool partial = false)
    {
        var size = S(18);
        Cizim.IsaretKutusu(g, new Rectangle(cell.X + (cell.Width - size) / 2, cell.Y + (cell.Height - size) / 2, size, size), isChecked, Enabled, partial: partial);
    }

    // ── Fare ────────────────────────────────────────────────────────────
    private int SatirBul(int y)
    {
        if (y < GovdeUstu) return -1;
        var top = GovdeUstu;
        for (var i = _bar.Deger; i < _view.RowCount && top < Height; i++) { top += SatirYuksekligi(i); if (y < top) return i; }
        return -1;
    }

    private GridColumn? SutunBul(int x) => _view.Columns.Gorunenler.Find(column => x >= column.Baslik.Left && x < column.Baslik.Right);
    private GridColumn? KenarBul(Point p)
    {
        if (p.Y > BaslikYuksekligi) return null;
        var columns = _view.Columns.Gorunenler;
        return columns.Take(Math.Max(0, columns.Count - 1)).FirstOrDefault(column => Math.Abs(p.X - column.Baslik.Right) <= S(4) && !column.OptionsColumn.FixedWidth);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left || e.X >= IcGenislik + 1) return;
        if (KenarBul(e.Location) is { } edge) { _resizeColumn = edge; _resizeX = e.X; _resizeWidth = edge.Baslik.Width; GenislikleriSabitle(); return; }
        if (e.Y <= BaslikYuksekligi)
        {
            if (_view.KutuylaSecim && e.X <= KutuSutunu) { if (_view.RowCount > 0) _view.TumunuCevir(); }
            else if (SutunBul(e.X) is { } header) _view.Sirala(header);
            return;
        }
        if (e.Y < GovdeUstu) { if (SutunBul(e.X) is { IsaretMi: false } filter) SuzgeciAc(filter); return; }
        var row = SatirBul(e.Y);
        if (row < 0) return;
        _view.FocusedRowHandle = row;
        if (_view.KutuylaSecim && e.X <= KutuSutunu) _view.SecimiCevir(row);
        else if (SutunBul(e.X) is { IsaretMi: true } check) _view.IsaretiDegistir(row, check);
    }

    // Sürükleme başlarken ekrandaki genişlikler temel alınır; yoksa sütunlar ilk harekette zıplar.
    private void GenislikleriSabitle()
    {
        var widths = _view.Columns.Gorunenler.Select(column => (column, Width: column.Baslik.Width)).ToList();
        _layingOut = true;
        foreach (var (column, width) in widths) column.Width = (int)Math.Round(width * 96f / DeviceDpi);
        _layingOut = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_resizeColumn is { } resizing)
        {
            var next = _view.Columns.Gorunenler[_resizeColumn.VisibleIndex + 1];
            var pair = resizing.Width + next.Width;
            var width = Math.Clamp((int)Math.Round((_resizeWidth + e.X - _resizeX) * 96f / DeviceDpi), 40, Math.Max(40, pair - 40));
            next.Width = pair - width;
            resizing.Width = width;
            return;
        }
        Cursor = KenarBul(e.Location) is not null ? Cursors.VSplit : Cursors.Default;
        var row = e.X <= IcGenislik ? SatirBul(e.Y) : -1;
        if (row != _hot) { _hot = row; Invalidate(); }
        // Sığmayan hücre metni ipucu balonunda tam görünür.
        string? tip = null;
        if (row >= 0 && SutunBul(e.X) is { IsaretMi: false, SatirlaraBol: false } column)
        {
            var text = _view.Metin(_view.Satir(row), column);
            if (Cizim.Olc(text, _view.Appearance.Row.FontOr(Font)).Width > column.Baslik.Width - S(12)) tip = text;
        }
        if (tip == _cellTip) return;
        _cellTip = tip;
        Ipucu.Ayarla(this, tip);
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _resizeColumn = null; }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = -1; Invalidate(); }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_bar.Visible) return;
        var before = _bar.Deger;
        _bar.Kaydir(-Math.Sign(e.Delta) * 2);
        // Tablo sonuna gelince tekerlek sayfayı kaydırmaya devam eder.
        if (_bar.Deger != before && e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    private void SuzgeciAc(GridColumn column)
    {
        _filterBox.Visible = false;
        _filterColumn = column;
        _filterBox.Font = _view.Appearance.Row.FontOr(Font);
        _filterBox.BackColor = UiTheme.Surface;
        _filterBox.ForeColor = UiTheme.TextColor;
        _filterBox.Text = _view.Suzgec(column);
        _filterBox.SetBounds(column.Baslik.X + S(6), 1 + BaslikYuksekligi + (SuzgecYuksekligi - _filterBox.PreferredHeight) / 2, column.Baslik.Width - S(12), _filterBox.PreferredHeight);
        _filterBox.Visible = true;
        _filterBox.Focus();
        Invalidate();
    }

    // ── Klavye ──────────────────────────────────────────────────────────
    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _view.RowCount == 0) return;
        var page = Math.Max(1, (Height - GovdeUstu) / (S(_view.RowHeight) + 1) - 1);
        var current = _view.FocusedRowHandle;
        int? target = e.KeyCode switch
        {
            Keys.Up => current - 1, Keys.Down => current + 1, Keys.PageUp => current - page, Keys.PageDown => current + page,
            Keys.Home => 0, Keys.End => _view.RowCount - 1, _ => null
        };
        if (target is { } row) _view.FocusedRowHandle = Math.Clamp(row, 0, _view.RowCount - 1);
        else if (e.KeyCode == Keys.Space && current >= 0)
        {
            if (_view.KutuylaSecim) _view.SecimiCevir(current);
            else if (_view.Columns.Gorunenler.Find(_view.Duzenlenebilir) is { } check) _view.IsaretiDegistir(current, check);
        }
        else if (e is { Control: true, KeyCode: Keys.C } && _view.GetFocusedRow() is { } focused)
        {
            var text = string.Join('\t', _view.Columns.Gorunenler.Select(column => _view.Metin(focused, column)));
            try { if (text.Length > 0) Clipboard.SetText(text); } catch (System.Runtime.InteropServices.ExternalException) { }
        }
        else return;
        e.Handled = true;
    }
}
