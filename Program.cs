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
        finally { backend?.Dispose(); }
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
        var configured = Environment.GetEnvironmentVariable("KONSERSETLIST_API_BASE_URL") ?? ApiAddress;
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) || uri.Port != 5147 || !uri.IsLoopback)
            return null;
        if (Erisilebilir(uri)) return new YerelApiYonetici(null);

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
            start.ArgumentList.Add("--urls");
            if (OylamaQrBaglantisi.YerelAgOylamasiAcik)
            {
                // Telefonlar aynı Wi-Fi ağından oy sayfasına ulaşabilsin. API bu modda dış
                // isteklere yalnız seyirci oylama sayfasını ve oy uçlarını açar.
                start.ArgumentList.Add($"http://0.0.0.0:{OylamaQrBaglantisi.ApiPort}");
                start.Environment["KONSERSETLIST_SEYIRCI_AGI"] = "1";
            }
            else start.ArgumentList.Add(ApiAddress);
            var process = Process.Start(start);
            if (process is null) return null;
            var ready = SpinWait.SpinUntil(() => process.HasExited || Erisilebilir(uri), TimeSpan.FromSeconds(30));
            if (ready && !process.HasExited) return new YerelApiYonetici(process);
            Trace.TraceWarning("Yerel API 30 saniye içinde hazır olmadı.");
            process.Kill(entireProcessTree: true);
            process.Dispose();
        }
        catch (Exception ex) { Trace.TraceError($"Yerel API başlatılamadı: {ex.Message}"); }
        return null;
    }

    private static bool Erisilebilir(Uri uri)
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
