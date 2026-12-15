using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Net.Http;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using KonserSetlist.DataAccess;
using KonserSetlist.Business;
using KonserSetlist.UI;
using XtraMessageBox = KonserSetlist.UI.KonserMesajKutusu;

namespace KonserSetlist;
internal static class Program
{
    private static readonly HttpClient AiHttpClient = new() { Timeout = TimeSpan.FromSeconds(45) };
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
                    XtraMessageBox.Show("Konser Setlist zaten açık. Açık uygulama penceresini kullanabilirsiniz.", "Uygulama zaten açık");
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
                "Konser Setlist başlatılamadı",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Error);
            return;
        }
        BiletPdfGuncelle(options);
        if (args.Contains(RefreshTicketPdfArgument, StringComparer.OrdinalIgnoreCase)) return;
        Application.Run(new FrmGiris(options));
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
    public static GeminiAiServisi AiServisi() => new(
        AiHttpClient,
        Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
        Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.8-flash");

    public static bool BiletPdfGuncelle(DbContextOptions<KonserDbContext> options)
    {
        try
        {
            BiletSifrePdfRaporu.Guncelle(options);
            var sharedPdf = BiletSifrePdfRaporu.DosyaYolu;
            var localCopy = Path.Combine(AppContext.BaseDirectory, "Biletler-ve-Sifreler.pdf");
            if (!string.Equals(sharedPdf, localCopy, StringComparison.OrdinalIgnoreCase))
                File.Copy(sharedPdf, localCopy, true);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"Bilet ve şifre PDF raporu güncellenemedi: {ex}");
            return false;
        }
    }
}
