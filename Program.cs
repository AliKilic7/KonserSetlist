using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Net.Http;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.Sockets;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using KonserSetlist.DataAccess;
using KonserSetlist.Business;
using KonserSetlist.UI;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;

namespace KonserSetlist;
internal static class Program
{
    private const string RefreshTicketPdfArgument = "--refresh-ticket-pdf";
    private const string InstanceMutexName = @"Local\KonserSetlist";

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr windowHandle, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr windowHandle);

    [STAThread]
    private static void Main(string[] args)
    {
        WindowsFormsSettings.ForceDirectXPaint();
        UserLookAndFeel.Default.SetSkinStyle("WXI");
        KonserSetlist.UI.UiTheme.ApplySkinPalette();
        ApplicationConfiguration.Initialize();
        using var instanceMutex = args.Contains(RefreshTicketPdfArgument, StringComparer.OrdinalIgnoreCase)
            ? null
            : new Mutex(false, InstanceMutexName);
        if (instanceMutex is not null)
        {
            var ownsInstance = false;
            try { ownsInstance = instanceMutex.WaitOne(0); }
            catch (AbandonedMutexException) { ownsInstance = true; }
            if (!ownsInstance)
            {
                if (!VarOlanPencereyeDon())
                    XtraMessageBox.Show("Çal Bakalım zaten açık. Açık uygulama penceresini kullanabilirsiniz.", "Uygulama zaten açık");
                return;
            }
        }

        // Use one per-user database for every build/output folder. This keeps ticket
        // serials in the PDF and the running application in sync.
        var dataDirectory = KonserSetlistKonumlari.VeritabaniDiziniBul(
            Environment.GetEnvironmentVariable(KonserSetlistKonumlari.VeriDiziniOrtamDegiskeni),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        var dbPath = Path.Combine(dataDirectory, "konser-setlist.db");
        try
        {
            Directory.CreateDirectory(dataDirectory);
            SqliteVeritabaniYedeklemeServisi.YedekOlustur(
                dbPath,
                dataDirectory);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"Veritabanı yedeği oluşturulamadı: {ex}");
            XtraMessageBox.Show(
                $"Güvenlik yedeği oluşturulamadığı için veritabanı güncellenmedi. Konser verileriniz korunuyor.\n\n{ex.Message}",
                "Veritabanı yedeği alınamadı",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Error);
            return;
        }
        // UI data sources outlive their DbContext; eager queries are used where navigation data is needed.
        var options = new DbContextOptionsBuilder<KonserDbContext>().UseSqlite($"Data Source={dbPath}").Options;
        try
        {
            using var db = new KonserDbContext(options);
            db.Database.EnsureCreated();
            db.EnsureSchemaUpdates();
            KonserDbContext.Seed(db);
            KonserDbContext.GecmisKonserBiletleriniSifirla(db);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"Uygulama başlatma verileri hazırlanamadı: {ex}");
            XtraMessageBox.Show(
                $"Veritabanı hazırlanamadığı için uygulama açılamadı.\n\n{ex.Message}",
                "Çal Bakalım başlatılamadı",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Error);
            return;
        }
        BiletPdfGuncelle(options);
        if (args.Contains(RefreshTicketPdfArgument, StringComparer.OrdinalIgnoreCase)) return;
        using var backend = YerelApiYonetici.BaslatGerekirse();
        try { Application.Run(new FrmGiris(options)); }
        finally
        {
            SeyirciAgSunucusu.Kapat();
            backend?.Dispose();
        }
    }

    private static bool VarOlanPencereyeDon()
    {
        var currentProcessId = Environment.ProcessId;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Application.ExecutablePath)))
        {
            using (process)
            {
                if (process.Id == currentProcessId) continue;
                try
                {
                    var handle = process.MainWindowHandle;
                    if (handle == IntPtr.Zero) continue;
                    ShowWindowAsync(handle, 9); // SW_RESTORE
                    return SetForegroundWindow(handle);
                }
                catch (InvalidOperationException) { }
            }
        }
        return false;
    }
    public static bool BiletPdfGuncelle(DbContextOptions<KonserDbContext> options)
    {
        try
        {
            BiletSifrePdfRaporu.Guncelle(options);
            // The PDF lists every ticket serial and group password, so it stays only in the
            // per-user data folder. Remove the copy older releases left next to the .exe,
            // where it would travel with a zipped or shared application folder.
            var legacyCopy = Path.Combine(AppContext.BaseDirectory, "Biletler-ve-Sifreler.pdf");
            if (!string.Equals(BiletSifrePdfRaporu.DosyaYolu, legacyCopy, StringComparison.OrdinalIgnoreCase) && File.Exists(legacyCopy))
            {
                try { File.Delete(legacyCopy); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    System.Diagnostics.Trace.TraceWarning($"Uygulama klasöründeki eski bilet PDF kopyası silinemedi: {ex.Message}");
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"Bilet ve şifre PDF raporu güncellenemedi: {ex}");
            return false;
        }
    }
}

internal sealed class YerelApiYonetici : IDisposable
{
    private const string ApiAddress = "http://127.0.0.1:5147/";
    private readonly Process? _process;

    private YerelApiYonetici(Process? process) => _process = process;

    public static YerelApiYonetici? BaslatGerekirse()
    {
        var acikAyar = Environment.GetEnvironmentVariable("KONSERSETLIST_API_BASE_URL");
        var configured = acikAyar ?? ApiAddress;
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) || uri.Port != 5147 || !uri.IsLoopback)
            return null;
        EskiApiSureciniKapat();
        if (Erisilebilir(uri))
        {
            // Adres elle ayarlandıysa (geliştirici API'yi ayrı çalıştırıyor) eskisi gibi kullanılır.
            // Ayar yokken portta bilinmeyen bir sunucu varsa ona parola veya bilet bilgisi gönderilmez.
            if (acikAyar is not null) return new YerelApiYonetici(null);
            GuvenilmeyenSunucu("5147 portunda uygulamanın başlatmadığı bir sunucu yanıt veriyor.");
            return null;
        }

        var packagedDll = Path.Combine(AppContext.BaseDirectory, "Backend", "KonserSetlist.Api.dll");
        // Zip paketinde API kendi .NET çalışma zamanıyla gelir (self-contained); bilgisayarda
        // dotnet kurulu olmasa da exe doğrudan çalışır. Exe yalnız bu pakette aranır.
        var packagedExe = PaketliApiExeYolu();
        var project = ProjeYolunuBul();
        if (packagedExe is null && !File.Exists(packagedDll) && project is null)
        {
            Trace.TraceWarning("Yerel API proje dosyası bulunamadı; otomatik başlatma atlandı.");
            return null;
        }

        try
        {
            var start = SurecBilgisiOlustur(packagedExe, packagedDll, project);
            start.ArgumentList.Add("--urls");
            // Uygulama her açılışta API'yi yalnız bu bilgisayara açar. Telefon oylaması gerekirse
            // sanatçının onayıyla ayrı bir seyirci sunucusu açılır (SeyirciAgSunucusu).
            start.ArgumentList.Add(ApiAddress);
            // Oturumluk kimlik anahtarı yalnız bu sürecin ortamına verilir; diske ve günlüğe yazılmaz.
            var kimlikAnahtari = YerelApiKimligi.AnahtarUret();
            start.Environment[YerelApiKimligi.AnahtarOrtamDegiskeni] = kimlikAnahtari;
            start.Environment[YerelApiKimligi.EbeveynSurecOrtamDegiskeni] = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var process = Process.Start(start);
            if (process is null) return null;
            var ready = SpinWait.SpinUntil(() => process.HasExited || Erisilebilir(uri), TimeSpan.FromSeconds(30));
            if (ready && !process.HasExited && KimligiDogrula(uri, kimlikAnahtari)) return new YerelApiYonetici(process);
            if (ready && !process.HasExited) GuvenilmeyenSunucu("5147 portundaki sunucu kimlik doğrulamasını geçemedi.");
            else if (process.HasExited && Erisilebilir(uri)) GuvenilmeyenSunucu("API başlatılamadı; 5147 portunu başka bir program tutuyor.");
            else Trace.TraceWarning("Yerel API 30 saniye içinde hazır olmadı.");
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            process.Dispose();
        }
        catch (Exception ex) { Trace.TraceError($"Yerel API başlatılamadı: {ex.Message}"); }
        return null;
    }

    /// <summary>API sürecini paketli exe, derlenmiş dll veya kaynak proje üzerinden başlatacak bilgiyi hazırlar (adres hariç).</summary>
    internal static ProcessStartInfo? SurecBilgisiOlustur()
    {
        var packagedDll = Path.Combine(AppContext.BaseDirectory, "Backend", "KonserSetlist.Api.dll");
        var packagedExe = PaketliApiExeYolu();
        var project = ProjeYolunuBul();
        return packagedExe is null && !File.Exists(packagedDll) && project is null
            ? null
            : SurecBilgisiOlustur(packagedExe, packagedDll, project);
    }

    private static ProcessStartInfo SurecBilgisiOlustur(string? packagedExe, string packagedDll, string? project)
    {
        var start = new ProcessStartInfo(packagedExe ?? "dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = packagedExe is not null || File.Exists(packagedDll) ? Path.GetDirectoryName(packagedDll)! : Path.GetDirectoryName(project)!
        };
        // Paketli exe argümansız başlar; diğer yollar dotnet'e dll ya da proje verir.
        if (packagedExe is not null) { /* exe kendini başlatır */ }
        else if (File.Exists(packagedDll)) start.ArgumentList.Add(packagedDll);
        else
        {
            start.ArgumentList.Add("run");
            start.ArgumentList.Add("--project");
            start.ArgumentList.Add(project!);
            start.ArgumentList.Add("--no-launch-profile");
        }
        return start;
    }

    private static bool KimligiDogrula(Uri uri, string kimlikAnahtari)
    {
        var meydan = YerelApiKimligi.MeydanOkumaUret();
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            using var response = client.GetAsync(new Uri(uri, $"{YerelApiKimligi.KimlikYolu}?meydan={meydan}")).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return false;
            using var belge = System.Text.Json.JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            return belge.RootElement.TryGetProperty("kanit", out var kanit) && kanit.ValueKind == System.Text.Json.JsonValueKind.String &&
                   YerelApiKimligi.KanitGecerli(kimlikAnahtari, meydan, kanit.GetString());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private static void GuvenilmeyenSunucu(string neden)
    {
        Trace.TraceWarning($"Yerel API doğrulanamadı: {neden}");
        YerelApiGuveni.Engelle();
        XtraMessageBox.Show(YerelApiGuveni.EngelMesaji, "Yerel sunucu doğrulanamadı",
            System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
    }

    /// <summary>
    /// Önceki sürümlerden ya da çöken bir oturumdan kalmış, bu kurulumun kendi API exe'sini kapatır.
    /// Yalnız tam olarak aynı dosya yolundaki süreç kapatılır; başka programlara dokunulmaz.
    /// Tek örnek kilidi sayesinde o anda bu API'yi kullanan başka bir masaüstü penceresi yoktur.
    /// </summary>
    private static void EskiApiSureciniKapat()
    {
        var exe = PaketliApiExeYolu();
        if (exe is null) return;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
        {
            using (process)
            {
                try
                {
                    if (!string.Equals(process.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) continue;
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    Trace.TraceWarning($"Eski API süreci kapatılamadı: {ex.Message}");
                }
            }
        }
    }

    internal static bool Erisilebilir(Uri uri)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(500) };
            using var response = client.GetAsync(uri).GetAwaiter().GetResult();
            return true;
        }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) { return false; }
        catch (SocketException) { return false; }
    }

    private static string? PaketliApiExeYolu()
    {
        // Yalnız kendi çalışma zamanını taşıyan pakette (hostfxr.dll yanında) exe'yi kullan;
        // normal derleme çıktısında eskisi gibi "dotnet KonserSetlist.Api.dll" ile başlatılır.
        var backendDirectory = Path.Combine(AppContext.BaseDirectory, "Backend");
        var exe = Path.Combine(backendDirectory, "KonserSetlist.Api.exe");
        return File.Exists(exe) && File.Exists(Path.Combine(backendDirectory, "hostfxr.dll")) ? exe : null;
    }

    private static string? ProjeYolunuBul()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "Backend", "KonserSetlist.Api.csproj");
            if (File.Exists(candidate)) return candidate;
        }
        var current = Path.Combine(Environment.CurrentDirectory, "Backend", "KonserSetlist.Api.csproj");
        return File.Exists(current) ? Path.GetFullPath(current) : null;
    }

    public void Dispose()
    {
        if (_process is null) return;
        try
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            _process.WaitForExit(5000);
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception ex) { Trace.TraceWarning($"Başlatılan API süreci kapatılamadı: {ex.Message}"); }
        finally { _process.Dispose(); }
    }
}

/// <summary>
/// Telefonla oylama için, yalnız sanatçı onay verdiğinde ve yalnız bu oturum boyunca açılan ikinci API süreci.
/// Tüm ağ kartlarına değil, yalnız bilgisayarın yerel ağ adresine ve ayrı porta bağlanır; KONSERSETLIST_SEYIRCI_AGI=1 ile
/// başladığı için dışarıdan yalnız oy sayfası, /health ve iki oy ucu yanıt verir. Uygulama kapanınca kapanır.
/// </summary>
internal static class SeyirciAgSunucusu
{
    private static readonly object Kilit = new();
    private static Process? _process;
    private static Uri? _adres;

    public static bool AcikMi(Uri kokAdres)
    {
        lock (Kilit)
            return _process is { HasExited: false } && _adres is not null && Uri.Compare(_adres, kokAdres, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
    }

    /// <summary>Sunucuyu verilen yerel ağ adresinde açar. Başarılıysa null, değilse kullanıcıya gösterilecek açıklama döner.</summary>
    public static string? Ac(Uri kokAdres)
    {
        ArgumentNullException.ThrowIfNull(kokAdres);
        if (!System.Net.IPAddress.TryParse(kokAdres.Host, out var ip) || !OylamaQrBaglantisi.OzelAgAdresiMi(ip))
            return "Telefonla oylama yalnız ev, mekân veya telefon hotspot'u gibi özel bir yerel ağda açılabilir.";
        lock (Kilit)
        {
            if (AcikMi(kokAdres)) return null;
            Kapat();
            try
            {
                var start = YerelApiYonetici.SurecBilgisiOlustur();
                if (start is null) return "Oylama sunucusu dosyaları bulunamadı.";
                start.ArgumentList.Add("--urls");
                start.ArgumentList.Add($"http://{ip}:{OylamaQrBaglantisi.SeyirciAgPortu}");
                start.Environment["KONSERSETLIST_SEYIRCI_AGI"] = "1";
                var process = Process.Start(start);
                if (process is null) return "Oylama sunucusu başlatılamadı.";
                var saglik = new Uri(kokAdres, "/health");
                var hazir = SpinWait.SpinUntil(() => process.HasExited || YerelApiYonetici.Erisilebilir(saglik), TimeSpan.FromSeconds(30));
                if (hazir && !process.HasExited)
                {
                    _process = process;
                    _adres = kokAdres;
                    return null;
                }
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.Dispose();
                return $"Oylama sunucusu {OylamaQrBaglantisi.SeyirciAgPortu} portunda açılamadı. Bu portu kullanan başka bir program olabilir.";
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Seyirci ağı sunucusu başlatılamadı: {ex.Message}");
                return "Oylama sunucusu başlatılamadı.";
            }
        }
    }

    public static void Kapat()
    {
        lock (Kilit)
        {
            if (_process is null) return;
            try
            {
                if (!_process.HasExited) _process.Kill(entireProcessTree: true);
                _process.WaitForExit(5000);
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception ex) { Trace.TraceWarning($"Seyirci ağı sunucusu kapatılamadı: {ex.Message}"); }
            finally
            {
                _process.Dispose();
                _process = null;
                _adres = null;
            }
        }
    }
}
