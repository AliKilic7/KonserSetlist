using System.Drawing;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using KonserSetlist.UI;

/// <summary>
/// UI/Kontroller altındaki kontrollerin davranış denetimleri. Kontroller gerçek bir pencerede kurulur;
/// fare ve klavye, Windows iletileriyle taklit edilir. Pencere ekranda görünür alanın dışındadır.
/// </summary>
static class KontrolDenetimleri
{
    private sealed record Sarki(int Id, string Ad, string? Tur, int Oy, DateTime Tarih) { public bool Dahil { get; init; } = true; }

    private static readonly List<Sarki> Sarkilar =
    [
        new(1, "Zor", "Rock", 3, new DateTime(2027, 1, 30, 20, 0, 0)), new(2, "Çile", "Pop", 9, new DateTime(2027, 2, 1)),
        new(3, "Iğdır", null, 1, new DateTime(2027, 2, 2)), new(4, "İz", "Rock", 5, new DateTime(2027, 2, 3)), new(5, "Dut", "Caz", 5, new DateTime(2027, 2, 4))
    ];

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")] private static extern IntPtr GetFocus();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    private static void Tikla(Control control, int x, int y)
    {
        var at = (IntPtr)(y << 16 | x & 0xFFFF);
        SendMessage(control.Handle, 0x201, 1, at);
        SendMessage(control.Handle, 0x202, 0, at);
        Application.DoEvents();
    }

    private static void Bas(Control control, Keys key)
    {
        SendMessage(control.Handle, 0x100, (IntPtr)(int)key, 0);
        SendMessage(control.Handle, 0x101, (IntPtr)(int)key, 0);
        Application.DoEvents();
    }

    private static void Yaz(Control control, string text)
    {
        var box = control.Controls.OfType<TextBox>().First();
        SendMessage(box.Handle, 0xB1, 0, -1); // EM_SETSEL: hepsini seç
        if (text.Length == 0) SendMessage(box.Handle, 0x102, 8, 0);
        foreach (var letter in text) SendMessage(box.Handle, 0x102, letter, 0);
        Application.DoEvents();
    }

    private static void Bekle(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    /// <summary>Kontrolleri kendi STA iş parçacığında, ekran dışındaki bir pencerede dener.</summary>
    private static Task Pencerede(Action<KonserForm> test)
    {
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new KonserForm { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(900, 600), ShowInTaskbar = false };
                form.Show();
                test(form);
                Application.DoEvents();
                done.SetResult();
            }
            catch (Exception exception) { done.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    private static GridView Tablo(KonserForm form, out GridControl grid, bool kutuylaSecim = false)
    {
        grid = new GridControl { Size = new Size(800, 260) };
        var view = new GridView(grid);
        if (kutuylaSecim) { view.OptionsSelection.MultiSelect = true; view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect; }
        form.Controls.Add(grid);
        grid.DataSource = Sarkilar.ToList();
        return view;
    }

    public static Task TabloSiralarSuzerVeBicimler() => Pencerede(form =>
    {
        var view = Tablo(form, out var grid);
        Bekle(view.Columns.Count == 6 && view.RowCount == 5 && view.FocusedRowHandle == 0, "Sütunlar satır türünden oluşmalı ve ilk satır seçili gelmeli.");
        Bekle(view.Columns["Olmayan"] is null, "Olmayan sütun null dönmeli.");
        view.Columns["Id"].Visible = false;
        view.Columns["Ad"].Caption = "Şarkı";
        view.Columns["Tarih"].FormatString = "dd.MM.yyyy HH:mm";
        Bekle(view.Metin(view.GetRow(0)!, view.Columns["Tarih"]) == "30.01.2027 20:00", "Tarih biçimi uygulanmalı.");
        view.FocusedRowHandle = 3;
        Tikla(grid, view.Columns["Ad"].Baslik.X + 20, 20);
        string Sira() => string.Join(",", Enumerable.Range(0, view.RowCount).Select(i => view.GetRowCellValue(i, "Ad")));
        Bekle(Sira() == "Çile,Dut,Iğdır,İz,Zor", $"Başlığa basınca Türkçe alfabeye göre sıralanmalı: {Sira()}");
        Bekle((string)view.GetFocusedRowCellValue("Ad")! == "İz", "Sıralama seçili satırı değiştirmemeli.");
        Tikla(grid, view.Columns["Ad"].Baslik.X + 20, 20);
        Bekle(Sira().StartsWith("Zor,İz", StringComparison.Ordinal), "İkinci basış tersten sıralamalı.");
        view.Suz(view.Columns["Ad"], "iz");
        Bekle(Sira() == "İz", $"Süzgeç Türkçe büyük/küçük harfe göre bulmalı: {Sira()}");
        view.Suz(view.Columns["Ad"], "");
        Bekle(view.RowCount == 5 && view.LocateByValue("Id", 5) >= 0, "Süzgeç kalkınca bütün satırlar dönmeli.");
        var changed = 0;
        view.FocusedRowChanged += (_, _) => changed++;
        grid.DataSource = null;
        Bekle(view.RowCount == 0 && view.GetFocusedRow() is null && changed == 1, "Boş veri seçimi kaldırmalı ve bildirmeli.");
    });

    public static Task TabloSecimiVeIsaretleriCalisir() => Pencerede(form =>
    {
        var view = Tablo(form, out var grid, kutuylaSecim: true);
        var selection = 0;
        view.SelectionChanged += (_, _) => selection++;
        Tikla(grid, 200, 60);
        Bekle(view.GetSelectedRows().Length == 0, "Kutu dışına basmak satırı seçmemeli.");
        Tikla(grid, 30, 60);
        Tikla(grid, 30, 101);
        Bekle(view.GetSelectedRows().SequenceEqual([0, 1]) && selection == 2, "Kutulara basınca satırlar seçilmeli.");
        Tikla(grid, 30, 60);
        Bekle(view.GetSelectedRows().SequenceEqual([1]), "İkinci basış seçimi kaldırmalı.");
        Bas(grid, Keys.Down); Bas(grid, Keys.Space);
        Bekle(view.GetSelectedRows().SequenceEqual([1]) is false && view.GetSelectedRows().Length is 0 or 2, "Boşluk tuşu odaktaki satırın seçimini değiştirmeli.");
        Tikla(grid, 30, 20);
        Bekle(view.GetSelectedRows().Length == 5, "Başlıktaki kutu hepsini seçmeli.");
        Tikla(grid, 30, 20);
        Bekle(view.GetSelectedRows().Length == 0, "Başlıktaki kutu hepsini bırakmalı.");

        form.Controls.Remove(grid);
        view = Tablo(form, out grid);
        GridColumn? edited = null;
        view.CellValueChanged += (_, e) => edited = e.Column;
        var cell = view.Columns["Dahil"].Baslik;
        view.OptionsBehavior.Editable = false;
        Tikla(grid, cell.X + cell.Width / 2, 60);
        Bekle(edited is null && view.GetRowCellValue(0, "Dahil") is true, "Salt okunur tabloda işaret değişmemeli.");
        view.OptionsBehavior.Editable = true;
        Tikla(grid, cell.X + cell.Width / 2, 60);
        Bekle(edited?.FieldName == "Dahil" && view.GetRowCellValue(0, "Dahil") is false, "İşaret kutusu satır nesnesine yazmalı ve bildirmeli.");
    });

    public static Task TabloUzunListedeKayar() => Pencerede(form =>
    {
        var view = Tablo(form, out var grid);
        grid.DataSource = Enumerable.Range(1, 400).Select(i => new Sarki(i, $"Şarkı {i}", "Rock", i, DateTime.Today)).ToList();
        Bas(grid, Keys.End);
        Bekle(view.FocusedRowHandle == 399 && view.TopRowIndex > 390, "End son satıra gidip onu göstermeli.");
        Bas(grid, Keys.Up);
        Bekle(view.FocusedRowHandle == 398, "Yukarı ok bir önceki satıra gitmeli.");
        Bas(grid, Keys.Home);
        Bekle(view.FocusedRowHandle == 0 && view.TopRowIndex == 0, "Home ilk satıra dönmeli.");
        SendMessage(grid.Handle, 0x20A, unchecked((IntPtr)(-120 << 16)), 0);
        Bekle(view.TopRowIndex > 0 && view.FocusedRowHandle == 0, "Tekerlek seçimi değiştirmeden kaydırmalı.");
        view.TopRowIndex = 9999;
        Bekle(view.TopRowIndex is > 390 and < 400, "Üst satır listenin sonunu aşmamalı.");
    });

    public static Task AlanlarDegerleriDogrular() => Pencerede(form =>
    {
        var text = new TextEdit { Width = 200, Properties = { MaxLength = 5 } };
        var spin = new SpinEdit { Top = 40, Width = 80, Properties = { MinValue = 1, MaxValue = 50 } };
        var date = new DateEdit { Top = 80, Width = 200, EditValue = null };
        date.Properties.EditMask = "dd.MM.yyyy HH:mm";
        var check = new CheckEdit { Top = 120, Text = "İşaret" };
        var other = new TextEdit { Top = 160, Width = 200 };
        form.Controls.AddRange([text, spin, date, check, other]);
        form.Activate();

        Yaz(text, "Çığöşü");
        Bekle(text.Text == "Çığöş", $"Metin alanı Türkçe karakterleri ve uzunluk sınırını korumalı: {text.Text}");
        Yaz(spin, "12");
        Bekle(spin.Value == 12, "Yazılan sayı değere geçmeli.");
        Yaz(spin, "99");
        Bekle(spin.Value != 99 && spin.Value <= 50, "Sınır dışı sayı değere geçmemeli.");
        spin.Value = 80;
        Bekle(spin.Value == 50 && spin.Text == "50", "Atanan değer sınıra çekilmeli.");
        Tikla(spin, spin.Width - 12, spin.Height - 6);
        Bekle(spin.Value == 49, "Aşağı ok bir azaltmalı.");

        var changes = 0;
        date.EditValueChanged += (_, _) => changes++;
        Yaz(date, "30.01.2027 20:1");
        Bekle(date.EditValue is null, "Yarım tarih değere geçmemeli.");
        Yaz(date, "30.01.2027 20:15");
        Bekle(date.EditValue is DateTime value && value == new DateTime(2027, 1, 30, 20, 15, 0) && changes == 1, "Tam tarih hemen değere geçmeli.");
        Yaz(date, "31.02.2027 20:15");
        Bekle(date.EditValue is DateTime same && same.Day == 30, "Olmayan tarih değere geçmemeli.");
        Yaz(date, "");
        Bekle(date.EditValue is null, "Silinen tarih boş değer olmalı.");

        var checkedCount = 0;
        check.CheckedChanged += (_, _) => checkedCount++;
        // Windows tıklamayı yalnız ekranda görünen pencereye sayar; ekran okuyucu eylemi aynı yolu izler.
        check.AccessibilityObject.DoDefaultAction();
        Bekle(check.Checked, "İşaret kutusu tıklamayla değişmeli.");
        Bas(check, Keys.Space);
        Bekle(!check.Checked && checkedCount == 2, "İşaret kutusu boşluk tuşuyla değişmeli.");
        check.Enabled = false;
        check.AccessibilityObject.DoDefaultAction();
        Bekle(!check.Checked, "Kapalı işaret kutusu değişmemeli.");
    });

    public static Task TakvimVeListedenSecilir() => Pencerede(form =>
    {
        using var calendar = new TakvimAcilir(new DateTime(2027, 1, 30, 20, 15, 0), withTime: true) { Size = new Size(280, 376) };
        DateTime? picked = null, live = null;
        calendar.Secildi += date => picked = date;
        calendar.Degisti += date => live = date;
        form.Controls.Add(calendar);
        Tikla(calendar, 12, 90); // Ocak 2027 görünümünün ilk hücresi: 28 Aralık Pazartesi
        Bekle(live == new DateTime(2026, 12, 28, 20, 15, 0) && picked is null, $"Güne basınca saat korunmalı, pencere açık kalmalı: {live}");
        Tikla(calendar, 210, 355);
        Bekle(picked == live, "Tamam seçili tarihi göndermeli.");

        var lookup = new LookUpEdit { Width = 200, Top = 400 };
        lookup.Properties.DisplayMember = nameof(Sarki.Ad);
        lookup.Properties.ValueMember = nameof(Sarki.Id);
        lookup.Properties.DataSource = Sarkilar;
        form.Controls.Add(lookup);
        lookup.EditValue = 2;
        Bekle(lookup.Text == "Çile", "Seçilen değerin adı görünmeli.");
        var changes = 0;
        lookup.EditValueChanged += (_, _) => changes++;
        Bas(lookup, Keys.Down);
        Bekle(lookup.EditValue is 3 && changes == 1, "Aşağı ok sonraki seçeneğe geçmeli.");
        Bas(lookup, Keys.F4);
        Bekle(GetFocus() != lookup.Handle, "F4 listeyi açıp odağı ona vermeli.");
        PostMessage(GetFocus(), 0x100, (IntPtr)(int)Keys.Down, 0);
        PostMessage(GetFocus(), 0x100, (IntPtr)(int)Keys.Enter, 0);
        Application.DoEvents();
        Bekle(lookup.EditValue is 4 && changes == 2, $"Açılan listede ok ve Enter seçim yapmalı: {lookup.EditValue}");
        lookup.EditValue = null;
        Bekle(lookup.Text.Length == 0, "Boş değer seçimi kaldırmalı.");

        using var list = new AcilirListe(["Bir", "İki", "Üç"], 0) { Size = new Size(200, 100), SatirYuksekligi = 32, Top = 440 };
        var index = -1;
        list.Secildi += i => index = i;
        form.Controls.Add(list);
        Tikla(list, 20, 80);
        Bekle(index == 2, "Listede basılan satır seçilmeli.");
    });

    public static Task SekmelerVeKaydirmaCalisir() => Pencerede(form =>
    {
        var tabs = new SekmeControl { Size = new Size(400, 200) };
        tabs.TabPages.AddRange([new SekmePage { Text = "Bir", BaslikGenisligi = 176 }, new SekmePage { Text = "İki", BaslikGenisligi = 176 }, new SekmePage { Text = "Üç", BaslikGenisligi = 176 }]);
        form.Controls.Add(tabs);
        var changed = 0;
        tabs.SelectedPageChanged += (_, _) => changed++;
        Bekle(tabs.SelectedTabPageIndex == 0 && tabs.TabPages[0].Visible && !tabs.TabPages[1].Visible, "İlk sekme açık gelmeli.");
        Tikla(tabs, 250, 12);
        Bekle(tabs.SelectedTabPageIndex == 1 && tabs.TabPages[1].Visible && !tabs.TabPages[0].Visible && changed == 1, "Başlığa basınca sekme değişmeli.");
        Tikla(tabs, 390, 12); // başlıklar sığmıyor: sağ ok sonraki başlığı getirir
        Tikla(tabs, 100, 12);
        Bekle(tabs.SelectedTabPageIndex == 2, "Dar pencerede son sekmeye oklarla ulaşılmalı.");

        var host = new KaydirmaControl { Size = new Size(300, 200), Top = 220 };
        var content = new PanelControl { Size = new Size(280, 900) };
        var field = new TextEdit { Top = 800, Width = 100 };
        content.Controls.Add(field);
        host.Controls.Add(content);
        form.Controls.Add(host);
        Bekle(host.VerticalScroll.Visible, "Uzun içerikte kaydırma çubuğu görünmeli.");
        host.AutoScrollPosition = new Point(0, 5000);
        Bekle(content.Top == 200 - 900, $"Kaydırma içeriğin sonunda durmalı: {content.Top}");
        content.Height = 100;
        Bekle(content.Top == 0 && !host.VerticalScroll.Visible, "İçerik sığınca başa dönülmeli.");
    });

    public static Task SetlistPdfVeExcelTurkceYazar() => Pencerede(form =>
    {
        var view = Tablo(form, out _);
        view.Columns["Id"].Visible = false;
        view.Columns["Ad"].Caption = "Şarkı";
        var folder = Directory.CreateTempSubdirectory("KonserSetlistKontrol");
        try
        {
            var xlsx = Path.Combine(folder.FullName, "setlist.xlsx");
            File.WriteAllText(xlsx, "eski dosya");
            view.ExportToXlsx(xlsx);
            using (var zip = ZipFile.OpenRead(xlsx))
            {
                using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
                var cells = XDocument.Load(sheet).Descendants().Where(node => node.Name.LocalName == "c").ToList();
                Bekle(cells.Count == 6 * 5, $"Başlık ve beş satır yazılmalı: {cells.Count}");
                Bekle(cells[0].Value == "Şarkı" && cells.Any(cell => cell.Value == "Iğdır") && cells.Any(cell => cell.Value == "İz"), "Türkçe karakterler korunmalı.");
                Bekle(cells.Single(cell => (string?)cell.Attribute("r") == "C3") is var vote && vote.Attribute("t") is null && vote.Value == "9", "Oy sayısı sayı olarak yazılmalı.");
                Bekle(!cells.Any(cell => cell.Value == "Id"), "Gizli sütun yazılmamalı.");
            }
            var pdf = Path.Combine(folder.FullName, "setlist.pdf");
            view.ExportToPdf(pdf);
            var bytes = File.ReadAllBytes(pdf);
            Bekle(Encoding.ASCII.GetString(bytes, 0, 5) == "%PDF-" && Encoding.Latin1.GetString(bytes).Contains("/FontFile2", StringComparison.Ordinal), "PDF yazı tipini içine gömmeli.");
            Bekle(Directory.GetFiles(folder.FullName, "*.tmp").Length == 0, "Geçici dosya kalmamalı.");
        }
        finally { folder.Delete(true); }
    });

    public static Task QrVeSimgelerUretilir()
    {
        var small = QrKodu.Moduller("http://192.168.1.20:5148/oy?konser=7");
        Bekle(small.GetLength(0) is >= 25 and <= 41 && (small.GetLength(0) - 17) % 4 == 0, "QR boyutu standart bir sürüm olmalı.");
        foreach (var (y, x) in new[] { (0, 0), (0, small.GetLength(0) - 7), (small.GetLength(0) - 7, 0) })
            Bekle(small[y, x] && small[y + 6, x + 6] && small[y + 3, x + 3] && !small[y + 1, x + 1], "QR'ın üç köşesinde bulma deseni olmalı.");
        foreach (var name in typeof(UiTheme).Assembly.GetManifestResourceNames().Where(name => name.StartsWith("Simge.", StringComparison.Ordinal)))
        {
            using var bitmap = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bitmap)) UiTheme.GetTintedSvgImage(name["Simge.".Length..], Color.Red, Color.White)!.Ciz(g, new RectangleF(0, 0, 32, 32), null);
            var painted = 0;
            for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++) if (bitmap.GetPixel(x, y).A > 128) painted++;
            Bekle(painted > 40, $"Simge boş çizildi: {name}");
        }
        return Task.CompletedTask;
    }
}
