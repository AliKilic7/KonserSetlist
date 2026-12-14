using Microsoft.Data.Sqlite;
using System.IO;

namespace KonserSetlist.DataAccess;

/// <summary>Creates a consistent SQLite snapshot before startup schema updates and keeps a small rolling history.</summary>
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
            using (var source = new SqliteConnection(new SqliteConnectionStringBuilder
                   {
                       DataSource = Path.GetFullPath(veritabaniYolu),
                       Pooling = false
                   }.ToString()))
            using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
                   {
                       DataSource = Path.GetFullPath(backupPath),
                       Pooling = false
                   }.ToString()))
            {
                source.Open();
                source.BackupDatabase(destination);
            }

            using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
                   {
                       DataSource = Path.GetFullPath(backupPath),
                       Mode = SqliteOpenMode.ReadOnly,
                       Pooling = false
                   }.ToString()))
            {
                destination.Open();
                using var command = destination.CreateCommand();
                command.CommandText = "PRAGMA integrity_check";
                var integrity = Convert.ToString(command.ExecuteScalar());
                if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"SQLite yedek bütünlük kontrolü başarısız: {integrity}");
            }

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
}
