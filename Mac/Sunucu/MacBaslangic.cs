using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.Mac;

/// <summary>
/// macOS sürümünün ilk açılış hazırlığı. Windows'ta bu işi masaüstü uygulaması (Program.cs)
/// yapar: veritabanını kurar, demo verisini ekler ve giriş bilgilerini PDF'e yazar. Mac'te
/// masaüstü uygulaması olmadığı için aynı hazırlık, API'nin (Backend/Program.cs) üst düzey
/// kodu çalışmadan hemen önce burada yapılır. Backend kaynakları değiştirilmez.
/// </summary>
internal static class MacBaslangic
{
    internal const string MacModuDegiskeni = "CALBAKALIM_MAC";
    private const string VeriDiziniDegiskeni = "KONSERSETLIST_DATA_DIRECTORY";
    private const string AdminEpostasi = "admin@calbakalim.local";
    private const string SifreDosyasi = "mac-ilk-sifreler.json";
    internal const string BilgiDosyasi = "giris-bilgileri.html";
    private const int SaklanacakYedekSayisi = 7;

    /// <summary>
    /// Sunucu süreci yüklenirken bir kez çalışır. Yalnız Mac penceresi CALBAKALIM_MAC=1 ile
    /// başlattığında devreye girer; böylece aynı kaynaklar başka bir yerde derlense de etkisizdir.
    /// </summary>
    [ModuleInitializer]
    internal static void Calistir()
    {
        if (Environment.GetEnvironmentVariable(MacModuDegiskeni) != "1") return;
        var veriDizini = Environment.GetEnvironmentVariable(VeriDiziniDegiskeni);
        if (string.IsNullOrWhiteSpace(veriDizini))
        {
            veriDizini = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Application Support", "Cal Bakalim");
            Environment.SetEnvironmentVariable(VeriDiziniDegiskeni, veriDizini);
        }
        Hazirla(Path.GetFullPath(veriDizini), DateTime.Now);
    }

    internal static void Hazirla(string veriDizini, DateTime simdi)
    {
        Directory.CreateDirectory(veriDizini);
        SadeceKullanici(veriDizini, klasor: true);
        var veritabani = Path.Combine(veriDizini, "konser-setlist.db");
        YedekAl(veritabani, Path.Combine(veriDizini, "yedekler"), simdi);

        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={veritabani};Default Timeout=10").Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        KonserDbContext.Seed(db);
        KonserDbContext.GecmisKonserBiletleriniSifirla(db);

        var sifreYolu = Path.Combine(veriDizini, SifreDosyasi);
        var kayit = SifreKaydiOku(sifreYolu) ?? new IlkSifreler();
        var degisti = false;

        // Yönetici: veritabanında hiç hesap yoksa rastgele bir parola üretilir. API bu ortam
        // değişkenleriyle hesabı kendisi oluşturur (Backend/Program.cs); parola yalnız özet
        // olarak saklanır, okunabilir kopyası kullanıcının kendi Library klasöründedir.
        if (!db.AdminHesaplari.Any())
        {
            kayit.AdminEposta = AdminEpostasi;
            kayit.AdminSifre = RastgeleSifre(20);
            degisti = true;
        }
        if (!db.AdminHesaplari.Any() && kayit.AdminSifre is not null)
        {
            Environment.SetEnvironmentVariable("KONSERSETLIST_ADMIN_EMAIL", kayit.AdminEposta);
            Environment.SetEnvironmentVariable("KONSERSETLIST_ADMIN_PASSWORD", kayit.AdminSifre);
        }

        // Gruplar: Windows'ta ilk şifreler DPAPI ile korunup PDF'te gösterilir. Mac'te DPAPI
        // olmadığından, ilk girişte değiştirilmesi zorunlu yeni bir şifre verilir ve web
        // girişi e-posta ile yapıldığı için e-postası olmayan gruba yerel bir adres atanır.
        var kullanilanEpostalar = db.Sanatcilar.Select(x => x.EpostaNorm).Where(x => x != "").ToHashSet(StringComparer.Ordinal);
        foreach (var sanatci in db.Sanatcilar.OrderBy(x => x.Id).ToList())
        {
            if (string.IsNullOrWhiteSpace(sanatci.EpostaNorm))
            {
                var eposta = YerelEpostaUret(sanatci.Ad, sanatci.Id, kullanilanEpostalar);
                sanatci.Eposta = eposta;
                sanatci.EpostaNorm = AdminHesabiGuvenligi.EpostayiNormallestir(eposta);
                kullanilanEpostalar.Add(sanatci.EpostaNorm);
                degisti = true;
            }
            if (sanatci.IlkGirisSifreDegisimiZorunlu && !kayit.Gruplar.ContainsKey(sanatci.Id))
            {
                var sifre = SanatciSifreSeed.SifreUret();
                sanatci.SifreBelirle(sifre, ilkGirisSifreDegisimiZorunlu: true, kurtarilabilirKopyaSakla: false);
                kayit.Gruplar[sanatci.Id] = sifre;
                degisti = true;
            }
        }
        db.SaveChanges();
        if (degisti) SifreKaydiYaz(sifreYolu, kayit);

        BilgiSayfasiYaz(db, kayit, Path.Combine(veriDizini, BilgiDosyasi), simdi);
    }

    private static void YedekAl(string veritabani, string yedekKlasoru, DateTime simdi)
    {
        // Windows yedeği anahtarını DPAPI ile korur; Mac'te dosya kullanıcının kendi Library
        // klasöründe, yalnız ona açık izinlerle kopyalanır.
        if (!File.Exists(veritabani)) return;
        Directory.CreateDirectory(yedekKlasoru);
        SadeceKullanici(yedekKlasoru, klasor: true);
        var hedef = Path.Combine(yedekKlasoru, $"konser-setlist-{simdi:yyyyMMdd-HHmmss}.db");
        using (var kaynak = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={veritabani};Mode=ReadOnly"))
        using (var yedek = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={hedef}"))
        {
            kaynak.Open();
            yedek.Open();
            kaynak.BackupDatabase(yedek);
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        SadeceKullanici(hedef, klasor: false);
        foreach (var eski in new DirectoryInfo(yedekKlasoru).GetFiles("konser-setlist-*.db")
                     .OrderByDescending(x => x.Name, StringComparer.Ordinal).Skip(SaklanacakYedekSayisi))
            eski.Delete();
    }

    internal static string YerelEpostaUret(string ad, int id, ISet<string> kullanilan)
    {
        var sade = new StringBuilder();
        foreach (var harf in ad.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            var donusmus = harf switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ç' => 'c', 'ö' => 'o', 'ü' => 'u', _ => harf };
            if (char.IsAsciiLetterOrDigit(donusmus)) sade.Append(donusmus);
            else if ((donusmus is ' ' or '-' or '.' or '_') && sade.Length > 0 && sade[^1] != '.') sade.Append('.');
        }
        var govde = sade.ToString().Trim('.');
        if (govde.Length == 0) govde = $"grup{id}";
        var eposta = $"{govde}@calbakalim.local";
        if (kullanilan.Contains(eposta)) eposta = $"{govde}.{id}@calbakalim.local";
        return eposta;
    }

    private static string RastgeleSifre(int uzunluk) =>
        RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789", uzunluk);

    private static void BilgiSayfasiYaz(KonserDbContext db, IlkSifreler kayit, string yol, DateTime simdi)
    {
        static string H(string? metin) => WebUtility.HtmlEncode(metin ?? "");
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var s = new StringBuilder();
        s.Append("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><title>Çal Bakalım · Giriş bilgileri</title><style>")
         .Append("body{font:14px -apple-system,BlinkMacSystemFont,sans-serif;margin:32px;max-width:900px;color:#222;background:#faf7f2}")
         .Append("h1{font-size:22px}h2{font-size:17px;margin-top:28px}table{border-collapse:collapse;width:100%}")
         .Append("td,th{border-bottom:1px solid #ddd;padding:6px 8px;text-align:left}code{font:13px ui-monospace,Menlo,monospace}")
         .Append(".not{color:#666}details{margin:6px 0}summary{cursor:pointer;font-weight:600}")
         .Append("@media(prefers-color-scheme:dark){body{background:#1e1e1e;color:#eee}td,th{border-color:#444}.not{color:#aaa}}")
         .Append("</style></head><body>");
        s.Append("<h1>Çal Bakalım · Mac giriş bilgileri</h1>")
         .Append("<p class=\"not\">Bu sayfa yalnız bu Mac kullanıcısının Library klasöründe durur. Kimseyle paylaşmayın. Son güncelleme: ")
         .Append(H(simdi.ToString("d MMMM yyyy HH:mm", tr))).Append("</p>");

        s.Append("<h2>Yönetici</h2>");
        if (kayit.AdminSifre is not null)
            s.Append("<table><tr><th>E-posta</th><th>İlk şifre</th></tr><tr><td><code>").Append(H(kayit.AdminEposta))
             .Append("</code></td><td><code>").Append(H(kayit.AdminSifre)).Append("</code></td></tr></table>")
             .Append("<p class=\"not\">Şifreyi değiştirdiyseniz buradaki ilk şifre artık geçersizdir.</p>");
        else s.Append("<p class=\"not\">Yönetici hesabı bu Mac'te daha önce oluşturulmuş.</p>");

        s.Append("<h2>Gruplar</h2><p class=\"not\">Sanatçı girişinde e-posta ve ilk şifre kullanılır; ilk girişte şifre değiştirilir ve sonra bu listeden kalkar.</p>")
         .Append("<table><tr><th>Grup</th><th>E-posta</th><th>İlk şifre</th></tr>");
        foreach (var sanatci in db.Sanatcilar.AsNoTracking().OrderBy(x => x.Ad).ToList())
        {
            var ilkSifre = sanatci.IlkGirisSifreDegisimiZorunlu && kayit.Gruplar.TryGetValue(sanatci.Id, out var sifre) ? sifre : null;
            s.Append("<tr><td>").Append(H(sanatci.Ad)).Append("</td><td><code>").Append(H(sanatci.Eposta)).Append("</code></td><td>")
             .Append(ilkSifre is null ? "<span class=\"not\">değiştirildi</span>" : $"<code>{H(ilkSifre)}</code>").Append("</td></tr>");
        }
        s.Append("</table>");

        s.Append("<h2>Bilet seri numaraları</h2><p class=\"not\">Seyirci oylaması için. Yalnız yaklaşan konserlerin henüz oy kullanılmamış biletleri listelenir.</p>");
        var bugun = simdi.Date;
        var konserler = db.Konserler.AsNoTracking().Include(x => x.Sanatci)
            .Where(x => x.KonserTarihi >= bugun).OrderBy(x => x.KonserTarihi).ThenBy(x => x.KonserAdi).ToList();
        var biletler = db.Biletler.AsNoTracking().Where(x => !x.GecersizMi && !x.OyKullanildiMi)
            .Select(x => new { x.KonserId, x.SeriNo }).ToList()
            .GroupBy(x => x.KonserId).ToDictionary(g => g.Key, g => g.Select(x => x.SeriNo).OrderBy(x => x, StringComparer.Ordinal).ToList());
        foreach (var konser in konserler)
        {
            if (!biletler.TryGetValue(konser.Id, out var seriler) || seriler.Count == 0) continue;
            s.Append("<details><summary>").Append(H(konser.KonserAdi)).Append(" · ").Append(H(konser.KonserTarihi.ToString("d MMMM yyyy", tr)))
             .Append(" · ").Append(seriler.Count).Append(" bilet</summary><p><code>")
             .Append(string.Join("</code> · <code>", seriler.Select(H))).Append("</code></p></details>");
        }
        s.Append("</body></html>");

        var gecici = yol + ".tmp";
        File.WriteAllText(gecici, s.ToString(), new UTF8Encoding(false));
        SadeceKullanici(gecici, klasor: false);
        File.Move(gecici, yol, overwrite: true);
    }

    private static IlkSifreler? SifreKaydiOku(string yol)
    {
        if (!File.Exists(yol)) return null;
        try { return JsonSerializer.Deserialize<IlkSifreler>(File.ReadAllText(yol)); }
        catch (JsonException) { return null; }
    }

    private static void SifreKaydiYaz(string yol, IlkSifreler kayit)
    {
        var gecici = yol + ".tmp";
        File.WriteAllText(gecici, JsonSerializer.Serialize(kayit), new UTF8Encoding(false));
        SadeceKullanici(gecici, klasor: false);
        File.Move(gecici, yol, overwrite: true);
    }

    private static void SadeceKullanici(string yol, bool klasor)
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(yol, klasor
            ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            : UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    internal sealed class IlkSifreler
    {
        public string? AdminEposta { get; set; }
        public string? AdminSifre { get; set; }
        public Dictionary<int, string> Gruplar { get; set; } = new();
    }
}
