using KonserSetlist.Entities;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace KonserSetlist.DataAccess;

/// <summary>Creates authenticated encrypted SQLite snapshots and keeps a bounded local history.</summary>
public static class SqliteVeritabaniYedeklemeServisi
{
    private static readonly byte[] LocalMagic = "KSLDB001"u8.ToArray();
    private static readonly byte[] ExportMagic = "KSLEXP01"u8.ToArray();
    private const int SaltLength = 16;
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int ExportIterations = 600_000;

    /// <summary>Creates a local backup whose AES key is protected with the current Windows user profile.</summary>
    public static string? YedekOlustur(string veritabaniYolu, string yedekKlasoru, int saklanacakYedekSayisi = 7)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(veritabaniYolu);
        ArgumentException.ThrowIfNullOrWhiteSpace(yedekKlasoru);
        if (saklanacakYedekSayisi < 1) throw new ArgumentOutOfRangeException(nameof(saklanacakYedekSayisi));
        if (!File.Exists(veritabaniYolu)) return null;

        Directory.CreateDirectory(yedekKlasoru);
        var key = GetOrCreateLocalKey(yedekKlasoru);
        try
        {
            MigrateLegacyPlaintextBackups(yedekKlasoru, key);

            var fileName = $"konser-setlist-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db.enc";
            var backupPath = Path.Combine(yedekKlasoru, fileName);
            var temporaryPath = Path.Combine(yedekKlasoru, $".konser-setlist-{Guid.NewGuid():N}.snapshot.tmp");
            try
            {
                CreateAndValidateBackup(veritabaniYolu, temporaryPath);
                EncryptLocalFile(temporaryPath, backupPath, key);
                ValidateLocalBackup(backupPath, key);

                foreach (var oldBackup in Directory.EnumerateFiles(yedekKlasoru, "konser-setlist-*.db.enc")
                             .Select(path => new FileInfo(path))
                             .OrderByDescending(file => file.LastWriteTimeUtc)
                             .Skip(saklanacakYedekSayisi))
                    oldBackup.Delete();

                return backupPath;
            }
            catch
            {
                TryDelete(backupPath);
                throw;
            }
            finally { TryDelete(temporaryPath); }
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    /// <summary>Exports a portable encrypted backup protected by a user-provided passphrase.</summary>
    public static string YedegiDisariAktar(string veritabaniYolu, string hedefDosyaYolu, string sifre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(veritabaniYolu);
        ArgumentException.ThrowIfNullOrWhiteSpace(hedefDosyaYolu);
        ValidateExportPassword(sifre);
        var sourcePath = Path.GetFullPath(veritabaniYolu);
        var destinationPath = Path.GetFullPath(hedefDosyaYolu);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Dışa aktarılacak uygulama veritabanı bulunamadı.", sourcePath);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Yedek dosyası uygulamanın açık veritabanının üzerine yazamaz.");

        var destinationDirectory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException("Yedek dosyasının klasörü belirlenemedi.");
        Directory.CreateDirectory(destinationDirectory);
        var snapshotPath = Path.Combine(destinationDirectory, $".konser-setlist-{Guid.NewGuid():N}.snapshot.tmp");
        var encryptedTemporaryPath = Path.Combine(destinationDirectory, $".konser-setlist-{Guid.NewGuid():N}.encrypted.tmp");
        try
        {
            CreateAndValidateBackup(sourcePath, snapshotPath);
            EncryptExportFile(snapshotPath, encryptedTemporaryPath, sifre);
            ValidateExportBackup(encryptedTemporaryPath, sifre);
            File.Move(encryptedTemporaryPath, destinationPath, overwrite: true);
            return destinationPath;
        }
        catch (Exception ex)
        {
            TryDelete(encryptedTemporaryPath);
            throw new IOException($"Şifreli veritabanı yedeği dışa aktarılamadı: '{destinationPath}'.", ex);
        }
        finally { TryDelete(snapshotPath); }
    }

    /// <summary>Restores a local per-user or portable passphrase-protected backup after validation, without overwriting data.</summary>
    public static string YedegiGeriYukle(string sifreliYedekYolu, string hedefVeritabaniYolu, string sifre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sifreliYedekYolu);
        ArgumentException.ThrowIfNullOrWhiteSpace(hedefVeritabaniYolu);
        var sourcePath = Path.GetFullPath(sifreliYedekYolu);
        var destinationPath = Path.GetFullPath(hedefVeritabaniYolu);
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Geri yüklenecek şifreli yedek bulunamadı.", sourcePath);
        if (File.Exists(destinationPath)) throw new IOException("Geri yükleme hedefinde dosya zaten var; mevcut verinin üzerine yazılmadı.");

        var directory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException("Geri yükleme klasörü belirlenemedi.");
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".konser-setlist-restore-{Guid.NewGuid():N}.tmp");
        try
        {
            var header = new byte[ExportMagic.Length];
            using (var input = File.OpenRead(sourcePath))
            {
                if (input.Read(header, 0, header.Length) != header.Length)
                    throw new InvalidDataException("Şifreli yedek dosyası eksik veya bozuk.");
            }
            if (header.AsSpan().SequenceEqual(LocalMagic))
            {
                var key = LoadLocalKey(Path.GetDirectoryName(sourcePath)!);
                try { DecryptLocalFile(sourcePath, temporaryPath, key); }
                finally { CryptographicOperations.ZeroMemory(key); }
            }
            else
            {
                ValidateExportPassword(sifre);
                DecryptExportFile(sourcePath, temporaryPath, sifre);
            }
            ValidateSqliteFile(temporaryPath);
            File.Move(temporaryPath, destinationPath);
            return destinationPath;
        }
        finally { TryDelete(temporaryPath); }
    }

    private static byte[] GetOrCreateLocalKey(string directory)
    {
        var keyPath = Path.Combine(directory, "konser-setlist-backup-key.dpapi");
        if (File.Exists(keyPath))
            return LoadLocalKey(directory);

        var generatedKey = RandomNumberGenerator.GetBytes(32);
        var tempKeyPath = Path.Combine(directory, $".konser-setlist-key-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempKeyPath, WindowsSifreKoruma.Koru(Convert.ToBase64String(generatedKey)), Encoding.UTF8);
            try { File.Move(tempKeyPath, keyPath); }
            catch (IOException) when (File.Exists(keyPath))
            {
                // Another application instance created the per-user key first.
                CryptographicOperations.ZeroMemory(generatedKey);
                return GetOrCreateLocalKey(directory);
            }
            return generatedKey;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(generatedKey);
            throw;
        }
        finally { TryDelete(tempKeyPath); }
    }

    private static byte[] LoadLocalKey(string directory)
    {
        var keyPath = Path.Combine(directory, "konser-setlist-backup-key.dpapi");
        if (!File.Exists(keyPath)) throw new FileNotFoundException("Yerel yedek anahtar dosyası bulunamadı.", keyPath);
        var protectedKey = File.ReadAllText(keyPath, Encoding.UTF8);
        var key = Convert.FromBase64String(WindowsSifreKoruma.Coz(protectedKey));
        if (key.Length != 32)
        {
            CryptographicOperations.ZeroMemory(key);
            throw new CryptographicException("Yerel yedek anahtarının boyutu geçersiz.");
        }
        return key;
    }

    private static void MigrateLegacyPlaintextBackups(string directory, byte[] key)
    {
        foreach (var plaintextPath in Directory.EnumerateFiles(directory, "konser-setlist-*.db"))
        {
            var encryptedPath = plaintextPath + ".enc";
            if (!File.Exists(encryptedPath))
            {
                ValidateSqliteFile(plaintextPath);
                EncryptLocalFile(plaintextPath, encryptedPath, key);
            }
            ValidateLocalBackup(encryptedPath, key);
            // Remove the old plaintext snapshot only after an authenticated encrypted copy passes SQLite integrity_check.
            File.Delete(plaintextPath);
        }
    }

    private static void EncryptLocalFile(string sourcePath, string destinationPath, byte[] key)
    {
        var plaintext = File.ReadAllBytes(sourcePath);
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagLength];
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, LocalMagic);
            WriteEnvelope(destinationPath, LocalMagic, [], nonce, tag, ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(ciphertext);
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(tag);
        }
    }

    private static void ValidateLocalBackup(string path, byte[] key)
    {
        var plaintext = DecryptEnvelope(File.ReadAllBytes(path), LocalMagic, key);
        var validationPath = Path.Combine(Path.GetDirectoryName(path)!, $".konser-setlist-check-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(validationPath, plaintext);
            ValidateSqliteFile(validationPath);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            TryDelete(validationPath);
        }
    }

    private static void DecryptLocalFile(string sourcePath, string destinationPath, byte[] key)
    {
        var plaintext = DecryptEnvelope(File.ReadAllBytes(sourcePath), LocalMagic, key);
        try { File.WriteAllBytes(destinationPath, plaintext); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    private static void EncryptExportFile(string sourcePath, string destinationPath, string password)
    {
        var plaintext = File.ReadAllBytes(sourcePath);
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, ExportIterations, HashAlgorithmName.SHA256, 32);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagLength];
        var metadata = new byte[4];
        BitConverter.TryWriteBytes(metadata, ExportIterations);
        try
        {
            using var aes = new AesGcm(key, TagLength);
            var associatedData = Combine(ExportMagic, metadata, salt);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
            WriteEnvelope(destinationPath, ExportMagic, Combine(metadata, salt), nonce, tag, ciphertext);
            CryptographicOperations.ZeroMemory(associatedData);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(ciphertext);
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(tag);
            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(metadata);
        }
    }

    private static void ValidateExportBackup(string path, string password)
    {
        var plaintext = DecryptExportEnvelope(File.ReadAllBytes(path), password);
        var validationPath = Path.Combine(Path.GetDirectoryName(path)!, $".konser-setlist-check-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(validationPath, plaintext);
            ValidateSqliteFile(validationPath);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            TryDelete(validationPath);
        }
    }

    private static void DecryptExportFile(string sourcePath, string destinationPath, string password)
    {
        var plaintext = DecryptExportEnvelope(File.ReadAllBytes(sourcePath), password);
        try { File.WriteAllBytes(destinationPath, plaintext); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    private static byte[] DecryptExportEnvelope(byte[] envelope, string password)
    {
        if (envelope.Length < ExportMagic.Length + 4 + SaltLength + NonceLength + TagLength ||
            !envelope.AsSpan(0, ExportMagic.Length).SequenceEqual(ExportMagic))
            throw new InvalidDataException("Dosya, desteklenen şifreli Çal Bakalım yedeği değil.");
        var cursor = ExportMagic.Length;
        var iterations = BitConverter.ToInt32(envelope, cursor);
        cursor += 4;
        if (iterations is < 100_000 or > 2_000_000) throw new InvalidDataException("Yedek parola türetme parametresi geçersiz.");
        var salt = envelope.AsSpan(cursor, SaltLength).ToArray(); cursor += SaltLength;
        var nonce = envelope.AsSpan(cursor, NonceLength).ToArray(); cursor += NonceLength;
        var tag = envelope.AsSpan(cursor, TagLength).ToArray(); cursor += TagLength;
        var ciphertext = envelope.AsSpan(cursor).ToArray();
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        var plaintext = new byte[ciphertext.Length];
        var associatedData = Combine(ExportMagic, BitConverter.GetBytes(iterations), salt);
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(tag);
            CryptographicOperations.ZeroMemory(ciphertext);
            CryptographicOperations.ZeroMemory(associatedData);
        }
    }

    private static byte[] DecryptEnvelope(byte[] envelope, byte[] expectedMagic, byte[] key)
    {
        if (envelope.Length < expectedMagic.Length + NonceLength + TagLength ||
            !envelope.AsSpan(0, expectedMagic.Length).SequenceEqual(expectedMagic))
            throw new InvalidDataException("Yerel yedek dosyasının biçimi geçersiz.");
        var cursor = expectedMagic.Length;
        var nonce = envelope.AsSpan(cursor, NonceLength).ToArray(); cursor += NonceLength;
        var tag = envelope.AsSpan(cursor, TagLength).ToArray(); cursor += TagLength;
        var ciphertext = envelope.AsSpan(cursor).ToArray();
        var plaintext = new byte[ciphertext.Length];
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, expectedMagic);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(tag);
            CryptographicOperations.ZeroMemory(ciphertext);
        }
    }

    private static void WriteEnvelope(string path, byte[] magic, byte[] metadata, byte[] nonce, byte[] tag, byte[] ciphertext)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(magic);
        stream.Write(metadata);
        stream.Write(nonce);
        stream.Write(tag);
        stream.Write(ciphertext);
        stream.Flush(flushToDisk: true);
    }

    private static byte[] Combine(params byte[][] chunks)
    {
        var result = new byte[chunks.Sum(x => x.Length)];
        var cursor = 0;
        foreach (var chunk in chunks) { chunk.CopyTo(result, cursor); cursor += chunk.Length; }
        return result;
    }

    private static void ValidateExportPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            throw new ArgumentException("Yedek parolası en az 12 karakter olmalıdır.", nameof(password));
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
        ValidateSqliteFile(destinationPath);
    }

    private static void ValidateSqliteFile(string path)
    {
        using var validation = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(path),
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

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
