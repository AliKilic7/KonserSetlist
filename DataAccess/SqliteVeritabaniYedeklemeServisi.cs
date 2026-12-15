using Microsoft.Data.Sqlite;
using System.IO;

namespace KonserSetlist.DataAccess;

/// <summary>Creates validated SQLite snapshots and keeps the rolling startup backup history.</summary>
public static class SqliteVeritabaniYedeklemeServisi
{
    public static string? YedekOlustur(string veritabaniYolu, string yedekKlasoru, int saklanacakYedekSayisi = 7)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(veritabaniYolu);
        ArgumentException.ThrowIfNullOrWhiteSpace(yedekKlasoru);
        if (saklanacakYedekSayisi < 1) throw new ArgumentOutOfRangeException(nameof(saklanacakYedekSayisi));
        if (!File.Exists(veritabaniYolu)) return null;

        Directory.CreateDirectory(yedekKlasoru);
        var fileName = $"konser-setlist-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db";
        var backupPath = Path.Combine(yedekKlasoru, fileName);
        try
        {
            CreateAndValidateBackup(veritabaniYolu, backupPath);
            foreach (var oldBackup in Directory.EnumerateFiles(yedekKlasoru, "konser-setlist-*.db")
                         .Select(path => new FileInfo(path))
                         .OrderByDescending(file => file.LastWriteTimeUtc)
                         .Skip(saklanacakYedekSayisi))
                oldBackup.Delete();

            return backupPath;
        }
        catch (Exception ex)
        {
            try { if (File.Exists(backupPath)) File.Delete(backupPath); }
            catch (IOException) { }
            throw new IOException($"SQLite yedeği oluşturulamadı. Kaynak: '{Path.GetFullPath(veritabaniYolu)}'; hedef: '{Path.GetFullPath(backupPath)}'.", ex);
        }
    }

    public static string YedegiDisariAktar(string veritabaniYolu, string hedefDosyaYolu)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(veritabaniYolu);
        ArgumentException.ThrowIfNullOrWhiteSpace(hedefDosyaYolu);
        var sourcePath = Path.GetFullPath(veritabaniYolu);
        var destinationPath = Path.GetFullPath(hedefDosyaYolu);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Dışa aktarılacak uygulama veritabanı bulunamadı.", sourcePath);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Yedek dosyası uygulamanın açık veritabanının üzerine yazamaz.");

        var destinationDirectory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException("Yedek dosyasının klasörü belirlenemedi.");
        Directory.CreateDirectory(destinationDirectory);
        var temporaryPath = Path.Combine(destinationDirectory, $".konser-setlist-backup-{Guid.NewGuid():N}.tmp");
        try
        {
            CreateAndValidateBackup(sourcePath, temporaryPath);
            File.Move(temporaryPath, destinationPath, overwrite: true);
            return destinationPath;
        }
        catch (Exception ex)
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
            catch (IOException) { }
            throw new IOException($"Veritabanı yedeği dışa aktarılamadı: '{destinationPath}'.", ex);
        }
    }

    private static void CreateAndValidateBackup(string sourcePath, string destinationPath)
    {
        using (var source = new SqliteConnection(new SqliteConnectionStringBuilder
               {
                   DataSource = Path.GetFullPath(sourcePath),
                   Pooling = false
               }.ToString()))
        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
               {
                   DataSource = Path.GetFullPath(destinationPath),
                   Pooling = false
               }.ToString()))
        {
            source.Open();
            source.BackupDatabase(destination);
        }

        using var validation = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(destinationPath),
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        validation.Open();
        using var command = validation.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        var integrity = Convert.ToString(command.ExecuteScalar());
        if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SQLite yedek bütünlük kontrolü başarısız: {integrity}");
    }
}
