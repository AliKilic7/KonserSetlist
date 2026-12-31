using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace KonserSetlist.UI;

/// <summary>Dışa aktarılacak tablo: başlıklar, göreli sütun genişlikleri ve hücreler (metin, sayı veya evet/hayır).</summary>
internal sealed record TabloVerisi(IReadOnlyList<string> Basliklar, IReadOnlyList<float> Genislikler, IReadOnlyList<IReadOnlyList<object?>> Satirlar);

/// <summary>Tabloyu PDF ve Excel dosyasına yazar.</summary>
internal static class TabloAktarimi
{
    public static void GuvenliYaz(string path, Action<string> write)
    {
        var temp = path + ".tmp";
        try
        {
            write(temp);
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static void Pdf(TabloVerisi table, string path)
    {
        using var pdf = new PdfYazici("Setlist", landscape: false, margin: 80);
        var total = Math.Max(1f, table.Genislikler.Sum());
        var widths = table.Genislikler.Select(width => (float)(width / total * pdf.Genislik)).ToList();
        var grid = Color.FromArgb(160, 160, 160);
        const float padding = 6, lineHeight = 14;

        float Baslik()
        {
            float x = 0;
            for (var i = 0; i < widths.Count; x += widths[i++])
            {
                var area = new RectangleF(x, 0, widths[i], 40);
                pdf.Kutu(area, Color.LightGray, grid);
                pdf.Metin(table.Basliklar[i], area, 8.5, FontStyle.Bold, Color.Black, HorizontalAlignment.Center, 3);
            }
            return 40;
        }

        var y = Baslik();
        foreach (var row in table.Satirlar)
        {
            var lines = row.Select((value, i) => value is bool ? [] : pdf.Satirlar(Metin(value), 8.5, FontStyle.Regular, widths[i] - 2 * padding)).ToList();
            var height = Math.Max(36, lines.Max(cell => cell.Count) * lineHeight + 12);
            if (y + height > pdf.Yukseklik - 24) { pdf.YeniSayfa(); y = Baslik(); }
            float x = 0;
            for (var i = 0; i < widths.Count; x += widths[i++])
            {
                var area = new RectangleF(x, y, widths[i], height);
                pdf.Kutu(area, null, grid);
                if (row[i] is bool isChecked) { pdf.Isaret(area, isChecked); continue; }
                var top = y + (height - lines[i].Count * lineHeight) / 2;
                foreach (var line in lines[i])
                {
                    pdf.Metin(line, new RectangleF(x, top, widths[i], lineHeight), 8.5, FontStyle.Regular, Color.Black, row[i] is int or long ? HorizontalAlignment.Center : HorizontalAlignment.Left, padding);
                    top += lineHeight;
                }
            }
            y += height;
        }
        if (pdf.SayfaSayisi > 1)
            pdf.HerSayfada((page, count) => pdf.Metin($"Sayfa {page} / {count}", new RectangleF(0, (float)pdf.Yukseklik - 16, (float)pdf.Genislik, 16), 8, FontStyle.Regular, Color.DimGray, HorizontalAlignment.Right));
        pdf.Kaydet(path);
    }

    private static string Metin(object? value) => Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";

    // ── Excel ───────────────────────────────────────────────────────────
    // .xlsx, içinde XML dosyaları olan bir zip'tir. Tek sayfalık düz tablo için gereken en küçük parça kümesi yazılır.
    private const string AnaAd = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string IliskiAdi = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static void Xlsx(TabloVerisi table, string path) => GuvenliYaz(path, temp =>
    {
        using var zip = ZipFile.Open(temp, ZipArchiveMode.Create);
        Parca(zip, "[Content_Types].xml", """
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>
            """);
        Parca(zip, "_rels/.rels", $"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="{IliskiAdi}/officeDocument" Target="xl/workbook.xml"/></Relationships>
            """);
        Parca(zip, "xl/_rels/workbook.xml.rels", $"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="{IliskiAdi}/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="{IliskiAdi}/styles" Target="styles.xml"/></Relationships>
            """);
        Parca(zip, "xl/workbook.xml", $"""
            <workbook xmlns="{AnaAd}" xmlns:r="{IliskiAdi}"><sheets><sheet name="Setlist" sheetId="1" r:id="rId1"/></sheets></workbook>
            """);
        // Hücre biçimleri: 0 varsayılan, 1 başlık, 2 metin, 3 ortalı sayı.
        Parca(zip, "xl/styles.xml", $"""
            <styleSheet xmlns="{AnaAd}"><fonts count="2"><font><sz val="10"/><name val="Segoe UI"/></font><font><b/><sz val="10"/><name val="Segoe UI"/></font></fonts><fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFD3D3D3"/><bgColor indexed="64"/></patternFill></fill></fills><borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style="thin"><color rgb="FFA0A0A0"/></left><right style="thin"><color rgb="FFA0A0A0"/></right><top style="thin"><color rgb="FFA0A0A0"/></top><bottom style="thin"><color rgb="FFA0A0A0"/></bottom><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="4"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment vertical="center" wrapText="1"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf></cellXfs></styleSheet>
            """);
        using var stream = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
        using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        xml.WriteStartElement("worksheet", AnaAd);
        xml.WriteRaw("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        xml.WriteStartElement("cols", AnaAd);
        for (var i = 0; i < table.Basliklar.Count; i++)
        {
            var longest = table.Satirlar.Select(row => Hucre(row[i]).Length).Append(table.Basliklar[i].Length).Max();
            xml.WriteStartElement("col", AnaAd);
            xml.WriteAttributeString("min", (i + 1).ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("max", (i + 1).ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("width", Math.Clamp(longest + 4, 10, 60).ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("customWidth", "1");
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", AnaAd);
        Satir(xml, 1, table.Basliklar.ToList<object?>(), baslik: true);
        for (var i = 0; i < table.Satirlar.Count; i++) Satir(xml, i + 2, table.Satirlar[i], baslik: false);
        xml.WriteEndElement();
        xml.WriteEndElement();
    });

    private static void Parca(ZipArchive zip, string name, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" + xml.Trim());
    }

    private static string Hucre(object? value) => value is bool yes ? yes ? "Evet" : "Hayır" : Metin(value);

    private static void Satir(XmlWriter xml, int number, IReadOnlyList<object?> cells, bool baslik)
    {
        xml.WriteStartElement("row", AnaAd);
        xml.WriteAttributeString("r", number.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < cells.Count; i++)
        {
            var isNumber = cells[i] is int or long;
            xml.WriteStartElement("c", AnaAd);
            xml.WriteAttributeString("r", SutunAdi(i) + number.ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("s", baslik ? "1" : isNumber || cells[i] is bool ? "3" : "2");
            if (isNumber) xml.WriteElementString("v", AnaAd, Convert.ToString(cells[i], CultureInfo.InvariantCulture));
            else
            {
                // Metin hücresi: "=" ile başlayan şarkı adı formül olarak çalışmaz.
                xml.WriteAttributeString("t", "inlineStr");
                xml.WriteStartElement("is", AnaAd);
                xml.WriteStartElement("t", AnaAd);
                xml.WriteAttributeString("xml", "space", null, "preserve");
                xml.WriteString(new string(Hucre(cells[i]).Where(XmlConvert.IsXmlChar).ToArray()));
                xml.WriteEndElement();
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static string SutunAdi(int index)
    {
        var name = "";
        for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }
}
