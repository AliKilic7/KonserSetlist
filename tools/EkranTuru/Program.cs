using System.Diagnostics;
using System.Drawing.Imaging;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraTab;
using KonserSetlist.DataAccess;
using KonserSetlist.UI;
using Microsoft.EntityFrameworkCore;

namespace KonserSetlist.EkranTuru;

/// <summary>
/// Opens every screen of Çal Bakalım against a throw-away database filled with
/// sample members, e-mails, applications and tickets, captures each screen in
/// light and dark mode and writes a layout/contrast report. Nothing touches the
/// user's real data: the desktop app and the local API both use a temp folder.
/// </summary>
internal static class Program
{
    private const int ApiPort = 5191;
    private static readonly List<string> Report = [];
    private static readonly List<string> Failures = [];
    private static string _outputRoot = "";
    private static string _currentSet = "";
    private static int _issueCount;
    // --sayfa asistan: yalnız adı bu metni içeren ekranları açar.
    private static string? _pageFilter;
    private static bool Atla(string name) => _pageFilter is not null && !name.Contains(_pageFilter, StringComparison.OrdinalIgnoreCase);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    [STAThread]
    private static int Main(string[] args)
    {
        _outputRoot = Path.GetFullPath(ArgValue(args, "--cikti") ?? Path.Combine(Environment.CurrentDirectory, "ekran-turu"));
        var only = ArgValue(args, "--yalniz");
        _pageFilter = ArgValue(args, "--sayfa");
        Directory.CreateDirectory(_outputRoot);
        var dataDirectory = Path.Combine(Path.GetTempPath(), "CalBakalimEkranTuru-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dataDirectory);
        var adminEmail = "tur-admin@example.com";
        var adminPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        Environment.SetEnvironmentVariable(KonserSetlistKonumlari.VeriDiziniOrtamDegiskeni, dataDirectory);
        Environment.SetEnvironmentVariable("KONSERSETLIST_API_BASE_URL", $"http://127.0.0.1:{ApiPort}/");

        WindowsFormsSettings.ForceDirectXPaint();
        UserLookAndFeel.Default.SetSkinStyle("WXI");
        UiTheme.ApplySkinPalette();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var startedDark = UiTheme.IsDarkMode;

        Process? api = null;
        try
        {
            var options = new DbContextOptionsBuilder<KonserDbContext>()
                .UseSqlite($"Data Source={Path.Combine(dataDirectory, "konser-setlist.db")}").Options;
            using (var db = new KonserDbContext(options))
            {
                db.Database.EnsureCreated();
                db.EnsureSchemaUpdates();
                KonserDbContext.Seed(db);
                KonserDbContext.GecmisKonserBiletleriniSifirla(db);
            }
            Log($"Geçici veri klasörü: {dataDirectory}");

            api = StartApi(dataDirectory, adminEmail, adminPassword);
            var sample = SampleData.Create(options, adminEmail, adminPassword, Log);

            foreach (var (setName, dark, size) in new[]
                     {
                         ("acik-1280x800", false, new Size(1280, 800)),
                         ("koyu-1280x800", true, new Size(1280, 800)),
                         ("acik-960x640", false, new Size(960, 640)),
                         ("koyu-960x640", true, new Size(960, 640)),
                         ("acik-1600x1000", false, new Size(1600, 1000)),
                         ("koyu-1600x1000", true, new Size(1600, 1000)),
                     })
            {
                if (only is not null && !setName.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
                _currentSet = setName;
                UiTheme.SetMode(dark);
                Directory.CreateDirectory(Path.Combine(_outputRoot, setName));
                Report.Add($"\n## {setName}\n");
                RunTour(options, sample, size);
            }
        }
        catch (Exception ex)
        {
            Failures.Add($"Tur durdu: {ex}");
        }
        finally
        {
            UiTheme.SetMode(startedDark);
            try { if (api is { HasExited: false }) api.Kill(entireProcessTree: true); } catch (Exception) { }
            api?.Dispose();
            try { Directory.Delete(dataDirectory, recursive: true); } catch (Exception) { }
        }

        WriteReport();
        Console.WriteLine($"Rapor: {Path.Combine(_outputRoot, "rapor.md")}");
        Console.WriteLine($"Ekran: {Directory.GetFiles(_outputRoot, "*.png", SearchOption.AllDirectories).Length}, bulgu: {_issueCount}, hata: {Failures.Count}");
        return Failures.Count == 0 ? 0 : 1;
    }

    private static void RunTour(DbContextOptions<KonserDbContext> options, SampleData sample, Size size)
    {
        using var shell = new FrmGiris(options) { StartPosition = FormStartPosition.Manual, Location = new Point(24, 24) };
        shell.ClientSize = size;
        shell.Show();
        Wait(1500);
        Capture(shell, "01-ana-sayfa");

        var navigate = typeof(FrmGiris).GetMethod("NavigateToPage", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var home = typeof(FrmGiris).GetMethod("AnaSayfayaDon", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Page(string name, Func<XtraForm> create, Action<XtraForm>? afterLoad = null)
        {
            if (Atla(name)) return;
            try
            {
                var page = create();
                navigate.Invoke(shell, [page]);
                Wait(1500);
                afterLoad?.Invoke(page);
                Capture(shell, name);
            }
            catch (Exception ex)
            {
                Failures.Add($"{_currentSet}/{name}: {Unwrap(ex).Message}");
            }
            finally
            {
                home.Invoke(shell, null);
                Wait(200);
            }
        }

        // Oturum açıkken üst çubuk ve ana sayfa düğmeleri "giriş" yazmamalı.
        void GirisYazisiAra(string name)
        {
            foreach (var button in Descendants(shell).OfType<SimpleButton>().Where(button => button.Visible))
                if (button.Text.Contains("giriş", StringComparison.OrdinalIgnoreCase) || button.Text.Contains("Giriş", StringComparison.Ordinal))
                    Failures.Add($"{_currentSet}/{name}: oturum açıkken \"{button.Text}\" düğmesi görünüyor");
            if (shell.Text.Contains("Giriş", StringComparison.Ordinal)) Failures.Add($"{_currentSet}/{name}: pencere başlığı \"{shell.Text}\"");
        }
        // Asistan için açılan giriş tamamlanınca ana sayfa ve ardından asistan penceresi gelmeli.
        void GiristenSonraAsistan(string name)
        {
            if (Atla(name)) return;
            var opened = false;
            using var timer = new System.Windows.Forms.Timer { Interval = 300 };
            timer.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<KonserAsistaniDialog>().FirstOrDefault() is not { } dialog) return;
                timer.Stop();
                opened = true;
                dialog.Close();
            };
            navigate.Invoke(shell, [new FrmUyeGirisi(asistanIcin: true)]);
            Wait(500);
            timer.Start();
            typeof(FrmGiris).GetMethod("UyeGirisiniTamamla", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(shell, [sample.Member, true]);
            Wait(2500);
            timer.Stop();
            if (!opened) Failures.Add($"{_currentSet}/{name}: girişten sonra asistan penceresi açılmadı");
            GirisYazisiAra(name);
            typeof(FrmGiris).GetMethod("SetMemberSession", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(shell, [null]);
            Log($"{_currentSet}/{name}: asistan açıldı mı: {opened}");
        }
        void OturumluAnaSayfa(string name, MemberSession session)
        {
            if (Atla(name)) return;
            var setMember = typeof(FrmGiris).GetMethod("SetMemberSession", BindingFlags.Instance | BindingFlags.NonPublic)!;
            setMember.Invoke(shell, [session]);
            Wait(400);
            Capture(shell, name);
            GirisYazisiAra(name);
            setMember.Invoke(shell, [null]);
            Wait(200);
        }

        // Sayfayı gerçek kullanımdaki gibi, üst çubuk oturumu bilirken açar.
        void OturumluSayfa(string name, string oturumAlani, object oturum, Func<XtraForm> create)
        {
            if (Atla(name)) return;
            var alan = typeof(FrmGiris).GetField(oturumAlani, BindingFlags.Instance | BindingFlags.NonPublic)!;
            var guncelle = typeof(FrmGiris).GetMethod("GirisButonunuGuncelle", BindingFlags.Instance | BindingFlags.NonPublic)!;
            alan.SetValue(shell, oturum);
            guncelle.Invoke(shell, null);
            Page(name, create, _ => { Wait(1500); GirisYazisiAra(name); });
            alan.SetValue(shell, null);
            guncelle.Invoke(shell, null);
        }

        Page("02-seyirci-giris", () => new FrmSeyirciGiris(options));
        Page("03-seyirci-giris-konser-secili", () => new FrmSeyirciGiris(options, sample.ConcertId));
        Page("04-seyirci-oylama", () => new FrmSeyirciOylama(options, new KonserSetlist.Business.YerelOyKanali(options), OrnekOyOturumu(options, sample.TicketId, sample.TicketSerial)));
        Page("05-sanatci-giris", () => new FrmSanatciGiris(options));
        var artistTabs = new List<string>();
        Page("06-sanatci-paneli", () => new FrmSanatciPaneli(options, sample.ArtistId), page =>
        {
            GirisYazisiAra("06-sanatci-paneli");
            foreach (var tabs in Descendants(page).OfType<XtraTabControl>())
                for (var index = 1; index < tabs.TabPages.Count; index++)
                {
                    tabs.SelectedTabPageIndex = index;
                    Wait(700);
                    Capture(shell, $"06-sanatci-paneli-{index + 1}-{Slug(tabs.TabPages[index].Text)}");
                    artistTabs.Add(tabs.TabPages[index].Text);
                }
            foreach (var tabs in Descendants(page).OfType<XtraTabControl>()) tabs.SelectedTabPageIndex = 0;
            Wait(500);
        });
        Page("07-uye-girisi", () => new FrmUyeGirisi());
        OturumluSayfa("08-uye-profili", "_memberSession", sample.Member, () => new FrmUyeProfili(sample.Member));
        Page("09-uye-girisi-asistan-icin", () => new FrmUyeGirisi(asistanIcin: true));
        GiristenSonraAsistan("09-giristen-sonra-asistan");
        OturumluAnaSayfa("10-ana-sayfa-uye", sample.Member);
        OturumluAnaSayfa("10-ana-sayfa-gruba-bagli-uye", sample.Member with { SanatciId = sample.ArtistId, SanatciAdi = "Çok Uzun İsimli Örnek Senfonik Rock Topluluğu" });
        var grupUyesi = sample.Member with { SanatciId = sample.ArtistId, SanatciAdi = "Örnek Grup" };
        OturumluSayfa("08-uye-profili-gruba-bagli", "_memberSession", grupUyesi, () => new FrmUyeProfili(grupUyesi));
        Page("11-admin-giris", () => new FrmAdminGiris(options));
        if (sample.Admin is not null)
        {
            OturumluSayfa("12-admin-paneli", "_adminSession", sample.Admin, () => new FrmAdminPaneli(sample.Admin, options));
            OturumluSayfa("13-admin-ai-basvuru-inceleme", "_adminSession", sample.Admin, () => new FrmAdminAiInceleme(sample.Admin));
            OturumluSayfa("14-admin-hesaplar", "_adminSession", sample.Admin, () => new FrmAdminHesapYonetimi(sample.Admin));
        }

        Dialog(shell, "20-mesaj-bilgi", () => new TemaliMesajDialog("Oyların kaydedildi. Setlist açıklandığında bu ekranda göreceksin.", "Oy gönderildi", MessageBoxButtons.OK, MessageBoxIcon.Information));
        Dialog(shell, "21-mesaj-onay", () => new TemaliMesajDialog("Bu şarkı repertuvardan silinsin mi? Bu işlem geri alınamaz.", "Şarkıyı sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning));
        Dialog(shell, "22-mesaj-hata", () => new TemaliMesajDialog("Bu bilet seri numarası bu konser için geçerli değil.", "Bilet doğrulanamadı", MessageBoxButtons.OK, MessageBoxIcon.Error));
        Dialog(shell, "23-girdi-kutusu", () => new TemaliGirdiDialog("Yeni repertuvar şarkısının adı", "Şarkı ekle", "Kendimden Geriye"));
        Dialog(shell, "24-sarki-onerisi", () => new SarkiOneriDialog(sample.Suggestions, sample.SongNames, 2));
        Dialog(shell, "27-grup-basvurusu", () => new GrupBasvuruDialog());
        Dialog(shell, "33-konser-asistani", () => new KonserAsistaniDialog(sample.Member));
        Dialog(shell, "28-admin-hesabi", () => new AdminHesabiDialog());
        Dialog(shell, "29-sifre-degistir", () => new SifreDegistirmeDialog());
        Dialog(shell, "30-sifre-degistir-ilk-giris", () => new SifreDegistirmeDialog(ilkGiris: true));
        Dialog(shell, "31-yedek-sifresi", () => new YedekSifreDialog());
        shell.Close();
        Wait(200);
    }

    /// <summary>Builds the vote page's session straight from the sample ticket, without the voting-window check.</summary>
    private static KonserSetlist.Interfaces.OyOturumu OrnekOyOturumu(DbContextOptions<KonserDbContext> options, int ticketId, string serial)
    {
        using var db = new KonserDbContext(options);
        var ticket = db.Biletler.Include(item => item.Konser!).ThenInclude(concert => concert.Sanatci).Single(item => item.Id == ticketId);
        var concert = ticket.Konser!;
        var songs = db.Sarkilar.AsNoTracking().Where(song => song.SanatciId == concert.SanatciId).ToList()
            .Select(song => new KonserSetlist.Interfaces.OyOturumuSarkisi(song.Id, song.Ad, song.Tur, song.SureSaniye, song is KonserSetlist.Entities.CoverSarki))
            .ToList();
        return new KonserSetlist.Interfaces.OyOturumu("Yerel veritabanı", ticket.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), serial,
            concert.Id, concert.KonserAdi, concert.Sanatci?.Ad ?? "", concert.Mekan, concert.MaxSetlistSarkiSayisi, songs);
    }

    private static void Dialog(XtraForm owner, string name, Func<XtraForm> create)
    {
        if (Atla(name)) return;
        try
        {
            using var dialog = create();
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.Show(owner);
            dialog.Location = new Point(owner.Left + (owner.Width - dialog.Width) / 2, owner.Top + (owner.Height - dialog.Height) / 2);
            Wait(700);
            Capture(dialog, name);
            dialog.Close();
            Wait(150);
        }
        catch (Exception ex)
        {
            Failures.Add($"{_currentSet}/{name}: {Unwrap(ex).Message}");
        }
    }

    private static void Capture(Form form, string name)
    {
        form.TopMost = true;
        form.Activate();
        form.Refresh();
        Wait(400);
        using (var bitmap = new Bitmap(Math.Max(1, form.Width), Math.Max(1, form.Height)))
        {
            using (var graphics = Graphics.FromImage(bitmap))
            {
                var hdc = graphics.GetHdc();
                try { PrintWindow(form.Handle, hdc, 2); }
                finally { graphics.ReleaseHdc(hdc); }
            }
            bitmap.Save(Path.Combine(_outputRoot, _currentSet, name + ".png"), ImageFormat.Png);
        }
        form.TopMost = false;

        var issues = LayoutAudit.Inspect(form).Distinct().ToList();
        _issueCount += issues.Count;
        Report.Add($"### {name}  ({issues.Count} bulgu)");
        Report.Add($"![{name}]({_currentSet}/{name}.png)");
        foreach (var issue in issues.Take(40)) Report.Add($"- {issue}");
        if (issues.Count > 40) Report.Add($"- … {issues.Count - 40} bulgu daha");
        Report.Add("");
        Log($"{_currentSet}/{name}: {issues.Count} bulgu");
    }

    private static Process StartApi(string dataDirectory, string adminEmail, string adminPassword)
    {
        var root = FindRepoRoot();
        var dll = Directory.GetFiles(Path.Combine(root, "Backend", "bin"), "KonserSetlist.Api.dll", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new FileNotFoundException("Backend derlenmemiş. Önce `dotnet build CalBakalim.csproj` çalıştırın.");
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(dll)! };
        start.ArgumentList.Add(dll);
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add($"http://127.0.0.1:{ApiPort}/");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["KONSERSETLIST_DATA_DIRECTORY"] = dataDirectory;
        start.Environment["KONSERSETLIST_ADMIN_EMAIL"] = adminEmail;
        start.Environment["KONSERSETLIST_ADMIN_PASSWORD"] = adminPassword;
        // Gemini anahtarı verilmez: AI uçları kendi yedek/uyarı yanıtlarını gösterir.
        start.Environment.Remove("GEMINI_API_KEY");
        var process = Process.Start(start) ?? throw new InvalidOperationException("API başlatılamadı.");
        using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(700) };
        var deadline = DateTime.UtcNow.AddSeconds(40);
        while (DateTime.UtcNow < deadline && !process.HasExited)
        {
            try { client.GetAsync($"http://127.0.0.1:{ApiPort}/health").GetAwaiter().GetResult().Dispose(); Log("Yerel API hazır."); return process; }
            catch (Exception) { Thread.Sleep(400); }
        }
        throw new InvalidOperationException("Yerel API 40 saniyede hazır olmadı.");
    }

    internal static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "CalBakalim.csproj"))) return dir.FullName;
        throw new DirectoryNotFoundException("Depo kökü bulunamadı.");
    }

    internal static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    internal static void Wait(int milliseconds)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < milliseconds)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
    }

    private static string Slug(string text)
    {
        var map = new Dictionary<char, char> { ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u' };
        var builder = new StringBuilder();
        foreach (var raw in text.ToLowerInvariant())
        {
            var c = map.GetValueOrDefault(raw, raw);
            builder.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '-');
        }
        return builder.ToString().Trim('-');
    }

    private static Exception Unwrap(Exception ex) => ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;

    private static string? ArgValue(string[] args, string name)
    {
        var index = Array.FindIndex(args, arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static void Log(string message)
    {
        Console.WriteLine(message);
    }

    private static void WriteReport()
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Çal Bakalım ekran turu");
        builder.AppendLine();
        builder.AppendLine($"Oluşturma: {DateTime.Now:yyyy-MM-dd HH:mm}. Ekran: {Screen.PrimaryScreen?.Bounds.Size}, DPI ölçeği tahmini: {Screen.PrimaryScreen?.Bounds.Width}.");
        builder.AppendLine($"Toplam bulgu: {_issueCount}. Açılamayan ekran / hata: {Failures.Count}.");
        builder.AppendLine();
        builder.AppendLine("Denetimler: kırpılan metin, kapsayıcıdan taşan kontrol, üst üste binen kardeş kontroller, WCAG kontrast (normal metin 4.5:1, büyük metin 3:1), 9 pt altı yazı, 32 px altı buton.");
        if (Failures.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("## Hatalar");
            foreach (var failure in Failures) builder.AppendLine($"- {failure}");
        }
        foreach (var line in Report) builder.AppendLine(line);
        File.WriteAllText(Path.Combine(_outputRoot, "rapor.md"), builder.ToString(), new UTF8Encoding(false));
    }
}
