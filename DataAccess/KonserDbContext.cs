using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using KonserSetlist.Entities;
namespace KonserSetlist.DataAccess;
public class KonserDbContext(DbContextOptions<KonserDbContext> options) : DbContext(options)
{
    private const int CurrentSchemaVersion = 13;
    public DbSet<Sanatci> Sanatcilar => Set<Sanatci>(); public DbSet<Konser> Konserler => Set<Konser>(); public DbSet<Sarki> Sarkilar => Set<Sarki>(); public DbSet<Bilet> Biletler => Set<Bilet>(); public DbSet<Oy> Oylar => Set<Oy>(); public DbSet<KonserSarkiTercihi> KonserSarkiTercihleri => Set<KonserSarkiTercihi>(); public DbSet<KonserSetlistSarki> KesinlesmisSetlistSarkilari => Set<KonserSetlistSarki>(); public DbSet<BiletIslemKaydi> BiletIslemKayitlari => Set<BiletIslemKaydi>(); public DbSet<AdminHesabi> AdminHesaplari => Set<AdminHesabi>(); public DbSet<KullaniciVideosu> KullaniciVideolari => Set<KullaniciVideosu>(); public DbSet<ToplulukHesabi> ToplulukHesaplari => Set<ToplulukHesabi>(); public DbSet<VideoYorumu> VideoYorumlari => Set<VideoYorumu>(); public DbSet<VideoBegenisi> VideoBegenileri => Set<VideoBegenisi>(); public DbSet<VideoSikayeti> VideoSikayetleri => Set<VideoSikayeti>(); public DbSet<GrupBasvurusu> GrupBasvurulari => Set<GrupBasvurusu>();
    public void EnsureSchemaUpdates()
    {
        var connection = Database.GetDbConnection();
        var wasOpen = connection.State == System.Data.ConnectionState.Open;
        if (!wasOpen) connection.Open();
        try
        {
            var schemaVersion = ReadSchemaVersion(connection);
            if (schemaVersion > CurrentSchemaVersion)
                throw new InvalidOperationException(
                    $"Veritabanı şema sürümü ({schemaVersion}) bu uygulamanın desteklediği sürümden ({CurrentSchemaVersion}) yeni. Verileri korumak için açılış durduruldu; uygulamayı güncelleyin.");

            if (schemaVersion == 0)
            {
                var artistColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Sanatcilar')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) artistColumns.Add(reader.GetString(1));
                }
                if (!artistColumns.Contains("SifreHash")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN SifreHash TEXT NOT NULL DEFAULT ''");
                if (!artistColumns.Contains("SifreKasa")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN SifreKasa TEXT NOT NULL DEFAULT ''");
                if (!artistColumns.Contains("BasarisizGirisSayisi")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN BasarisizGirisSayisi INTEGER NOT NULL DEFAULT 0");
                if (!artistColumns.Contains("GirisKilidiBitisUtc")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN GirisKilidiBitisUtc TEXT NULL");
                if (!artistColumns.Contains("IlkGirisSifreDegisimiZorunlu")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN IlkGirisSifreDegisimiZorunlu INTEGER NOT NULL DEFAULT 0");

                var ticketColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Biletler')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) ticketColumns.Add(reader.GetString(1));
                }
                if (!ticketColumns.Contains("OncekiSeriNo")) AddColumn(connection, "ALTER TABLE Biletler ADD COLUMN OncekiSeriNo TEXT NOT NULL DEFAULT ''");
                if (!ticketColumns.Contains("GecersizMi")) AddColumn(connection, "ALTER TABLE Biletler ADD COLUMN GecersizMi INTEGER NOT NULL DEFAULT 0");

                EnsureOyForeignKeys(connection);
                if (!HasDuplicateVotes(connection))
                {
                    using var voteIndex = connection.CreateCommand();
                    voteIndex.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS IX_Oylar_BiletId_SarkiId ON Oylar(BiletId, SarkiId)";
                    voteIndex.ExecuteNonQuery();
                }
                else
                {
                    System.Diagnostics.Trace.TraceWarning("Oylar tablosunda eski yinelenen kayıtlar bulundu; mevcut oy geçmişi korunarak benzersiz indeks eklenmedi.");
                }

                WriteSchemaVersion(connection, 1);
            }

            if (schemaVersion < 2)
            {
                var concertColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Konserler')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) concertColumns.Add(reader.GetString(1));
                }
                if (!concertColumns.Contains("EsitOylarinTamaminiDahilEt"))
                    AddColumn(connection, "ALTER TABLE Konserler ADD COLUMN EsitOylarinTamaminiDahilEt INTEGER NOT NULL DEFAULT 0");

                using (var create = connection.CreateCommand())
                {
                    create.CommandText = """
                        CREATE TABLE IF NOT EXISTS KonserSarkiTercihleri (
                            Id INTEGER NOT NULL CONSTRAINT PK_KonserSarkiTercihleri PRIMARY KEY AUTOINCREMENT,
                            KonserId INTEGER NOT NULL,
                            SarkiId INTEGER NOT NULL,
                            SetlisttenCikar INTEGER NOT NULL DEFAULT 0,
                            CONSTRAINT FK_KonserSarkiTercihleri_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE CASCADE,
                            CONSTRAINT FK_KonserSarkiTercihleri_Sarkilar_SarkiId FOREIGN KEY (SarkiId) REFERENCES Sarkilar (Id) ON DELETE CASCADE
                        );
                        CREATE UNIQUE INDEX IF NOT EXISTS IX_KonserSarkiTercihleri_KonserId_SarkiId ON KonserSarkiTercihleri(KonserId, SarkiId);
                        """;
                    create.ExecuteNonQuery();
                }
                WriteSchemaVersion(connection, 2);
            }

            if (schemaVersion < 3)
            {
                var concertColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Konserler')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) concertColumns.Add(reader.GetString(1));
                }
                if (!concertColumns.Contains("OylamaAcikMi"))
                    AddColumn(connection, "ALTER TABLE Konserler ADD COLUMN OylamaAcikMi INTEGER NOT NULL DEFAULT 1");
                WriteSchemaVersion(connection, 3);
            }

            if (schemaVersion < 4)
            {
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS KesinlesmisSetlistSarkilari (
                        Id INTEGER NOT NULL CONSTRAINT PK_KesinlesmisSetlistSarkilari PRIMARY KEY AUTOINCREMENT,
                        KonserId INTEGER NOT NULL,
                        SarkiId INTEGER NOT NULL,
                        Sira INTEGER NOT NULL,
                        OySayisi INTEGER NOT NULL,
                        CONSTRAINT FK_KesinlesmisSetlistSarkilari_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE RESTRICT,
                        CONSTRAINT FK_KesinlesmisSetlistSarkilari_Sarkilar_SarkiId FOREIGN KEY (SarkiId) REFERENCES Sarkilar (Id) ON DELETE RESTRICT
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_KesinlesmisSetlistSarkilari_KonserId_Sira ON KesinlesmisSetlistSarkilari(KonserId, Sira);
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_KesinlesmisSetlistSarkilari_KonserId_SarkiId ON KesinlesmisSetlistSarkilari(KonserId, SarkiId);
                    """;
                create.ExecuteNonQuery();
                WriteSchemaVersion(connection, 4);
            }

            if (schemaVersion < 5)
            {
                var concertColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Konserler')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) concertColumns.Add(reader.GetString(1));
                }
                if (!concertColumns.Contains("OylamaBaslangicUtc"))
                    AddColumn(connection, "ALTER TABLE Konserler ADD COLUMN OylamaBaslangicUtc TEXT NULL");
                if (!concertColumns.Contains("OylamaBitisUtc"))
                    AddColumn(connection, "ALTER TABLE Konserler ADD COLUMN OylamaBitisUtc TEXT NULL");
                WriteSchemaVersion(connection, 5);
            }

            if (schemaVersion < 6)
            {
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS BiletIslemKayitlari (
                        Id INTEGER NOT NULL CONSTRAINT PK_BiletIslemKayitlari PRIMARY KEY AUTOINCREMENT,
                        SanatciId INTEGER NOT NULL,
                        KonserId INTEGER NOT NULL,
                        IslemTuru INTEGER NOT NULL,
                        EslesenBiletSayisi INTEGER NOT NULL,
                        DegisenBiletSayisi INTEGER NOT NULL,
                        IslemTarihiUtc TEXT NOT NULL,
                        CONSTRAINT FK_BiletIslemKayitlari_Sanatcilar_SanatciId FOREIGN KEY (SanatciId) REFERENCES Sanatcilar (Id) ON DELETE RESTRICT,
                        CONSTRAINT FK_BiletIslemKayitlari_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE RESTRICT
                    );
                    CREATE INDEX IF NOT EXISTS IX_BiletIslemKayitlari_KonserId_IslemTarihiUtc ON BiletIslemKayitlari(KonserId, IslemTarihiUtc);
                    """;
                create.ExecuteNonQuery();
                WriteSchemaVersion(connection, 6);
            }

            if (schemaVersion < 7)
            {
                var finalizedSetlistColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('KesinlesmisSetlistSarkilari')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) finalizedSetlistColumns.Add(reader.GetString(1));
                }
                if (!finalizedSetlistColumns.Contains("CalindiMi"))
                    AddColumn(connection, "ALTER TABLE KesinlesmisSetlistSarkilari ADD COLUMN CalindiMi INTEGER NOT NULL DEFAULT 0");
                WriteSchemaVersion(connection, 7);
            }

            if (schemaVersion < 8)
            {
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS AdminHesaplari (
                        Id INTEGER NOT NULL CONSTRAINT PK_AdminHesaplari PRIMARY KEY AUTOINCREMENT,
                        Eposta TEXT NOT NULL,
                        EpostaNorm TEXT NOT NULL,
                        SifreHash TEXT NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        EtkinMi INTEGER NOT NULL DEFAULT 1
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_AdminHesaplari_EpostaNorm ON AdminHesaplari(EpostaNorm);
                    """;
                create.ExecuteNonQuery();
                WriteSchemaVersion(connection, 8);
            }

            if (schemaVersion < 9)
            {
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS KullaniciVideolari (
                        Id INTEGER NOT NULL CONSTRAINT PK_KullaniciVideolari PRIMARY KEY AUTOINCREMENT,
                        BiletId INTEGER NOT NULL,
                        KonserId INTEGER NOT NULL,
                        Baslik TEXT NOT NULL,
                        DepolamaAnahtari TEXT NOT NULL,
                        IcerikTuru TEXT NOT NULL,
                        BoyutBayt INTEGER NOT NULL,
                        YuklenmeUtc TEXT NOT NULL,
                        AiRiskSeviyesi INTEGER NOT NULL,
                        AiGerekce TEXT NOT NULL,
                        IncelemeDurumu INTEGER NOT NULL,
                        KararNotu TEXT NOT NULL,
                        KararVerenAdminId INTEGER NULL,
                        KararUtc TEXT NULL,
                        CONSTRAINT FK_KullaniciVideolari_Biletler_BiletId FOREIGN KEY (BiletId) REFERENCES Biletler (Id) ON DELETE RESTRICT,
                        CONSTRAINT FK_KullaniciVideolari_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE RESTRICT
                    );
                    CREATE INDEX IF NOT EXISTS IX_KullaniciVideolari_IncelemeDurumu_YuklenmeUtc ON KullaniciVideolari(IncelemeDurumu, YuklenmeUtc);
                    """;
                create.ExecuteNonQuery();
                WriteSchemaVersion(connection, 9);
            }

            if (schemaVersion < 10)
            {
                using var migration = connection.CreateCommand();
                migration.CommandText = """
                    CREATE TABLE IF NOT EXISTS ToplulukHesaplari (
                        Id INTEGER NOT NULL CONSTRAINT PK_ToplulukHesaplari PRIMARY KEY AUTOINCREMENT,
                        Eposta TEXT NOT NULL,
                        EpostaNorm TEXT NOT NULL,
                        SifreHash TEXT NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        EtkinMi INTEGER NOT NULL DEFAULT 1
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_ToplulukHesaplari_EpostaNorm ON ToplulukHesaplari(EpostaNorm);

                    DROP INDEX IF EXISTS IX_KullaniciVideolari_IncelemeDurumu_YuklenmeUtc;
                    DROP INDEX IF EXISTS IX_KullaniciVideolari_KonserId_IncelemeDurumu;
                    ALTER TABLE KullaniciVideolari RENAME TO KullaniciVideolari_v9;
                    CREATE TABLE KullaniciVideolari (
                        Id INTEGER NOT NULL CONSTRAINT PK_KullaniciVideolari PRIMARY KEY AUTOINCREMENT,
                        BiletId INTEGER NULL,
                        KonserId INTEGER NULL,
                        YukleyenKullaniciId INTEGER NULL,
                        Baslik TEXT NOT NULL,
                        DepolamaAnahtari TEXT NOT NULL,
                        IcerikTuru TEXT NOT NULL,
                        BoyutBayt INTEGER NOT NULL,
                        YuklenmeUtc TEXT NOT NULL,
                        AiRiskSeviyesi INTEGER NOT NULL,
                        AiGerekce TEXT NOT NULL,
                        IncelemeDurumu INTEGER NOT NULL,
                        KararNotu TEXT NOT NULL,
                        KararVerenAdminId INTEGER NULL,
                        KararUtc TEXT NULL,
                        CONSTRAINT FK_KullaniciVideolari_Biletler_BiletId FOREIGN KEY (BiletId) REFERENCES Biletler (Id) ON DELETE RESTRICT,
                        CONSTRAINT FK_KullaniciVideolari_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE SET NULL,
                        CONSTRAINT FK_KullaniciVideolari_ToplulukHesaplari_YukleyenKullaniciId FOREIGN KEY (YukleyenKullaniciId) REFERENCES ToplulukHesaplari (Id) ON DELETE SET NULL
                    );
                    INSERT INTO KullaniciVideolari (Id, BiletId, KonserId, YukleyenKullaniciId, Baslik, DepolamaAnahtari, IcerikTuru, BoyutBayt, YuklenmeUtc, AiRiskSeviyesi, AiGerekce, IncelemeDurumu, KararNotu, KararVerenAdminId, KararUtc)
                    SELECT Id, BiletId, KonserId, NULL, Baslik, DepolamaAnahtari, IcerikTuru, BoyutBayt, YuklenmeUtc, AiRiskSeviyesi, AiGerekce, IncelemeDurumu, KararNotu, KararVerenAdminId, KararUtc FROM KullaniciVideolari_v9;
                    DROP TABLE KullaniciVideolari_v9;
                    CREATE INDEX IF NOT EXISTS IX_KullaniciVideolari_IncelemeDurumu_YuklenmeUtc ON KullaniciVideolari(IncelemeDurumu, YuklenmeUtc);
                    CREATE INDEX IF NOT EXISTS IX_KullaniciVideolari_KonserId_IncelemeDurumu ON KullaniciVideolari(KonserId, IncelemeDurumu);

                    CREATE TABLE IF NOT EXISTS VideoYorumlari (
                        Id INTEGER NOT NULL CONSTRAINT PK_VideoYorumlari PRIMARY KEY AUTOINCREMENT,
                        VideoId INTEGER NOT NULL,
                        KullaniciId INTEGER NOT NULL,
                        Icerik TEXT NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        FOREIGN KEY (VideoId) REFERENCES KullaniciVideolari(Id) ON DELETE CASCADE,
                        FOREIGN KEY (KullaniciId) REFERENCES ToplulukHesaplari(Id) ON DELETE CASCADE
                    );
                    CREATE INDEX IF NOT EXISTS IX_VideoYorumlari_VideoId_OlusturulduUtc ON VideoYorumlari(VideoId, OlusturulduUtc);

                    CREATE TABLE IF NOT EXISTS VideoBegenileri (
                        Id INTEGER NOT NULL CONSTRAINT PK_VideoBegenileri PRIMARY KEY AUTOINCREMENT,
                        VideoId INTEGER NOT NULL,
                        KullaniciId INTEGER NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        FOREIGN KEY (VideoId) REFERENCES KullaniciVideolari(Id) ON DELETE CASCADE,
                        FOREIGN KEY (KullaniciId) REFERENCES ToplulukHesaplari(Id) ON DELETE CASCADE
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_VideoBegenileri_VideoId_KullaniciId ON VideoBegenileri(VideoId, KullaniciId);

                    CREATE TABLE IF NOT EXISTS VideoSikayetleri (
                        Id INTEGER NOT NULL CONSTRAINT PK_VideoSikayetleri PRIMARY KEY AUTOINCREMENT,
                        VideoId INTEGER NOT NULL,
                        KullaniciId INTEGER NOT NULL,
                        Neden TEXT NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        IncelendiMi INTEGER NOT NULL DEFAULT 0,
                        FOREIGN KEY (VideoId) REFERENCES KullaniciVideolari(Id) ON DELETE CASCADE,
                        FOREIGN KEY (KullaniciId) REFERENCES ToplulukHesaplari(Id) ON DELETE CASCADE
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS IX_VideoSikayetleri_VideoId_KullaniciId ON VideoSikayetleri(VideoId, KullaniciId);

                    CREATE TABLE IF NOT EXISTS GrupBasvurulari (
                        Id INTEGER NOT NULL CONSTRAINT PK_GrupBasvurulari PRIMARY KEY AUTOINCREMENT,
                        KullaniciId INTEGER NOT NULL,
                        GrupAdi TEXT NOT NULL,
                        Tur TEXT NOT NULL,
                        Mesaj TEXT NOT NULL,
                        OlusturulduUtc TEXT NOT NULL,
                        Durum TEXT NOT NULL DEFAULT 'Bekliyor',
                        FOREIGN KEY (KullaniciId) REFERENCES ToplulukHesaplari(Id) ON DELETE CASCADE
                    );
                    CREATE INDEX IF NOT EXISTS IX_GrupBasvurulari_Durum_OlusturulduUtc ON GrupBasvurulari(Durum, OlusturulduUtc);
                    PRAGMA user_version = 10;
                    """;
                migration.ExecuteNonQuery();
            }

            if (schemaVersion < 11)
            {
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('Sanatcilar')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) columns.Add(reader.GetString(1));
                }
                if (!columns.Contains("Eposta")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN Eposta TEXT NOT NULL DEFAULT ''");
                if (!columns.Contains("EpostaNorm")) AddColumn(connection, "ALTER TABLE Sanatcilar ADD COLUMN EpostaNorm TEXT NOT NULL DEFAULT ''");
                using var index = connection.CreateCommand();
                index.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS IX_Sanatcilar_EpostaNorm ON Sanatcilar(EpostaNorm) WHERE EpostaNorm <> ''";
                index.ExecuteNonQuery();
                WriteSchemaVersion(connection, 11);
            }

            if (schemaVersion < 12)
            {
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var check = connection.CreateCommand())
                {
                    check.CommandText = "PRAGMA table_info('ToplulukHesaplari')";
                    using var reader = check.ExecuteReader();
                    while (reader.Read()) columns.Add(reader.GetString(1));
                }
                if (!columns.Contains("Rol")) AddColumn(connection, "ALTER TABLE ToplulukHesaplari ADD COLUMN Rol TEXT NOT NULL DEFAULT 'Uye'");
                if (!columns.Contains("SanatciId")) AddColumn(connection, "ALTER TABLE ToplulukHesaplari ADD COLUMN SanatciId INTEGER NULL");
                using var index = connection.CreateCommand();
                index.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS IX_ToplulukHesaplari_SanatciId ON ToplulukHesaplari(SanatciId) WHERE SanatciId IS NOT NULL";
                index.ExecuteNonQuery();
                WriteSchemaVersion(connection, 12);
            }

            if (schemaVersion < 13)
            {
                // Admin and community sign-in lockout (same rule as group sign-in).
                foreach (var table in new[] { "AdminHesaplari", "ToplulukHesaplari" })
                {
                    var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var check = connection.CreateCommand())
                    {
                        check.CommandText = table == "AdminHesaplari"
                            ? "PRAGMA table_info('AdminHesaplari')"
                            : "PRAGMA table_info('ToplulukHesaplari')";
                        using var reader = check.ExecuteReader();
                        while (reader.Read()) columns.Add(reader.GetString(1));
                    }
                    if (!columns.Contains("BasarisizGirisSayisi"))
                        AddColumn(connection, table == "AdminHesaplari"
                            ? "ALTER TABLE AdminHesaplari ADD COLUMN BasarisizGirisSayisi INTEGER NOT NULL DEFAULT 0"
                            : "ALTER TABLE ToplulukHesaplari ADD COLUMN BasarisizGirisSayisi INTEGER NOT NULL DEFAULT 0");
                    if (!columns.Contains("GirisKilidiBitisUtc"))
                        AddColumn(connection, table == "AdminHesaplari"
                            ? "ALTER TABLE AdminHesaplari ADD COLUMN GirisKilidiBitisUtc TEXT NULL"
                            : "ALTER TABLE ToplulukHesaplari ADD COLUMN GirisKilidiBitisUtc TEXT NULL");
                }
                WriteSchemaVersion(connection, 13);
            }
        }
        finally { if (!wasOpen) connection.Close(); }
    }

    private static int ReadSchemaVersion(System.Data.Common.DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void WriteSchemaVersion(System.Data.Common.DbConnection connection, int version)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA user_version = {version}";
        command.ExecuteNonQuery();
    }

    private static void AddColumn(System.Data.Common.DbConnection connection, string sql)
    {
        using var alter = connection.CreateCommand();
        alter.CommandText = sql;
        alter.ExecuteNonQuery();
    }

    private static void EnsureOyForeignKeys(System.Data.Common.DbConnection connection)
    {
        var referencedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "PRAGMA foreign_key_list('Oylar')";
            using var reader = check.ExecuteReader();
            while (reader.Read()) referencedTables.Add(reader.GetString(2));
        }
        if (referencedTables.Contains("Biletler") && referencedTables.Contains("Konserler") && referencedTables.Contains("Sarkilar"))
            return;

        using (var orphanCheck = connection.CreateCommand())
        {
            orphanCheck.CommandText = """
                SELECT COUNT(*) FROM Oylar o
                LEFT JOIN Biletler b ON b.Id = o.BiletId
                LEFT JOIN Konserler k ON k.Id = o.KonserId
                LEFT JOIN Sarkilar s ON s.Id = o.SarkiId
                WHERE b.Id IS NULL OR k.Id IS NULL OR s.Id IS NULL
                """;
            var orphanCount = Convert.ToInt64(orphanCheck.ExecuteScalar());
            if (orphanCount > 0)
                throw new InvalidOperationException($"Veritabanında {orphanCount} hedefi bulunmayan oy kaydı var. Oy geçmişi korunarak otomatik yükseltme yapılamadı; veritabanının yedeğini alın ve bu kayıtları onarın.");
        }

        using var transaction = connection.BeginTransaction();
        try
        {
            Execute(connection, transaction, """
                CREATE TABLE Oylar_yeni (
                    Id INTEGER NOT NULL CONSTRAINT PK_Oylar_yeni PRIMARY KEY AUTOINCREMENT,
                    BiletId INTEGER NOT NULL,
                    KonserId INTEGER NOT NULL,
                    SarkiId INTEGER NOT NULL,
                    OyTarihi TEXT NOT NULL,
                    CONSTRAINT FK_Oylar_Biletler_BiletId FOREIGN KEY (BiletId) REFERENCES Biletler (Id) ON DELETE RESTRICT,
                    CONSTRAINT FK_Oylar_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE RESTRICT,
                    CONSTRAINT FK_Oylar_Sarkilar_SarkiId FOREIGN KEY (SarkiId) REFERENCES Sarkilar (Id) ON DELETE RESTRICT
                )
                """);
            Execute(connection, transaction, "INSERT INTO Oylar_yeni (Id, BiletId, KonserId, SarkiId, OyTarihi) SELECT Id, BiletId, KonserId, SarkiId, OyTarihi FROM Oylar");
            Execute(connection, transaction, "DROP TABLE Oylar");
            Execute(connection, transaction, "ALTER TABLE Oylar_yeni RENAME TO Oylar");
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static bool HasDuplicateVotes(System.Data.Common.DbConnection connection)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT EXISTS(SELECT 1 FROM Oylar GROUP BY BiletId, SarkiId HAVING COUNT(*) > 1)";
        return Convert.ToInt64(check.ExecuteScalar()) != 0;
    }

    private static void Execute(System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Sarki>().HasDiscriminator<string>("SarkiTipi").HasValue<OrijinalSarki>("Orijinal").HasValue<CoverSarki>("Cover");
        b.Entity<Bilet>().HasIndex(x => x.SeriNo).IsUnique();
        b.Entity<Oy>().HasIndex(x => new { x.BiletId, x.SarkiId }).IsUnique();
        b.Entity<Oy>().HasOne<Bilet>().WithMany().HasForeignKey(x => x.BiletId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Oy>().HasOne<Konser>().WithMany().HasForeignKey(x => x.KonserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Oy>().HasOne<Sarki>().WithMany().HasForeignKey(x => x.SarkiId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<KonserSarkiTercihi>().HasIndex(x => new { x.KonserId, x.SarkiId }).IsUnique();
        b.Entity<KonserSarkiTercihi>().HasOne<Konser>().WithMany().HasForeignKey(x => x.KonserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<KonserSarkiTercihi>().HasOne<Sarki>().WithMany().HasForeignKey(x => x.SarkiId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<KonserSetlistSarki>().HasIndex(x => new { x.KonserId, x.Sira }).IsUnique();
        b.Entity<KonserSetlistSarki>().HasIndex(x => new { x.KonserId, x.SarkiId }).IsUnique();
        b.Entity<KonserSetlistSarki>().HasOne(x => x.Konser).WithMany().HasForeignKey(x => x.KonserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<KonserSetlistSarki>().HasOne(x => x.Sarki).WithMany().HasForeignKey(x => x.SarkiId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BiletIslemKaydi>().HasOne<Sanatci>().WithMany().HasForeignKey(x => x.SanatciId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BiletIslemKaydi>().HasOne<Konser>().WithMany().HasForeignKey(x => x.KonserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BiletIslemKaydi>().HasIndex(x => new { x.KonserId, x.IslemTarihiUtc });
        b.Entity<AdminHesabi>().HasIndex(x => x.EpostaNorm).IsUnique();
        b.Entity<AdminHesabi>().Property(x => x.EpostaNorm).HasMaxLength(254).IsRequired();
        b.Entity<KullaniciVideosu>().HasIndex(x => new { x.IncelemeDurumu, x.YuklenmeUtc });
        b.Entity<KullaniciVideosu>().HasOne<Bilet>().WithMany().HasForeignKey(x => x.BiletId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<KullaniciVideosu>().HasOne<Konser>().WithMany().HasForeignKey(x => x.KonserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<KullaniciVideosu>().HasOne<ToplulukHesabi>().WithMany().HasForeignKey(x => x.YukleyenKullaniciId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<ToplulukHesabi>().HasIndex(x => x.EpostaNorm).IsUnique();
        b.Entity<Sanatci>().HasIndex(x => x.EpostaNorm).IsUnique().HasFilter("EpostaNorm <> ''");
        b.Entity<VideoYorumu>().HasIndex(x => new { x.VideoId, x.OlusturulduUtc });
        b.Entity<VideoYorumu>().HasOne<ToplulukHesabi>().WithMany().HasForeignKey(x => x.KullaniciId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<VideoBegenisi>().HasIndex(x => new { x.VideoId, x.KullaniciId }).IsUnique();
        b.Entity<VideoSikayeti>().HasIndex(x => new { x.VideoId, x.KullaniciId }).IsUnique();
        b.Entity<GrupBasvurusu>().HasIndex(x => new { x.Durum, x.OlusturulduUtc });
        b.Entity<Sanatci>().HasMany(x => x.Sarkilar).WithOne(x => x.Sanatci).HasForeignKey(x => x.SanatciId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Sanatci>().HasMany(x => x.Konserler).WithOne(x => x.Sanatci).HasForeignKey(x => x.SanatciId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Sarki>().Property(x => x.Ad).HasMaxLength(160); b.Entity<Bilet>().Property(x => x.SeriNo).HasMaxLength(40).IsRequired();
        base.OnModelCreating(b);
    }
    public static void Seed(KonserDbContext db)
    {
        // A future-dated demo event; it is not a real or announced Çilekeş concert.
        var cilekes = db.Sanatcilar.SingleOrDefault(x => x.Ad == "Çilekeş");
        if (cilekes is null)
        {
            cilekes = new Sanatci { Ad = "Çilekeş", Tur = "Alternatif Rock", Biyografi = "Demo verisi; konser kaydı gerçek etkinlik duyurusu değildir." };
            db.Sanatcilar.Add(cilekes);
            db.SaveChanges();
        }

        var demoKonser = db.Konserler.SingleOrDefault(x => x.KonserAdi == "Çilekeş Demo Konseri");
        if (demoKonser is null)
        {
            demoKonser = new Konser { KonserAdi = "Çilekeş Demo Konseri", Mekan = "İstanbul · Demo Etkinlik", KonserTarihi = new DateTime(2027, 6, 12), SanatciId = cilekes.Id };
            db.Konserler.Add(demoKonser);
            db.SaveChanges();
        }

        if (!db.Sarkilar.Any(x => x.SanatciId == cilekes.Id))
        {
            db.Sarkilar.AddRange(
                new OrijinalSarki { Ad="Kendimden Geriye",SureSaniye=235,Tur=cilekes.Tur,SanatciId=cilekes.Id,AlbumAdi="Y.O.K.",CikisYili=2005 },
                new OrijinalSarki { Ad="Y.O.K.",SureSaniye=281,Tur=cilekes.Tur,SanatciId=cilekes.Id,AlbumAdi="Y.O.K.",CikisYili=2005 },
                new OrijinalSarki { Ad="Çilekeş",SureSaniye=221,Tur=cilekes.Tur,SanatciId=cilekes.Id,AlbumAdi="Y.O.K.",CikisYili=2005 },
                new OrijinalSarki { Ad="Gözaltı",SureSaniye=230,Tur=cilekes.Tur,SanatciId=cilekes.Id,AlbumAdi="Y.O.K.",CikisYili=2005 },
                new OrijinalSarki { Ad="Sorma",SureSaniye=279,Tur=cilekes.Tur,SanatciId=cilekes.Id,AlbumAdi="Y.O.K.",CikisYili=2005 });
            db.SaveChanges();
        }

        SanatciKatalogSeed.Ekle(db);
        SanatciSifreSeed.Ekle(db);
        KonserBiletSeed.Ekle(db);
    }

    public static int GecmisKonserBiletleriniSifirla(KonserDbContext db)
        => GecmisKonserBiletleriniSifirla(db, konserId: null);

    internal static int GecmisKonserBiletleriniSifirla(KonserDbContext db, int konserId)
        => GecmisKonserBiletleriniSifirla(db, (int?)konserId);

    private static int GecmisKonserBiletleriniSifirla(KonserDbContext db, int? konserId)
    {
        var query = db.Biletler
            .Include(x => x.Konser)
            .Where(x => !x.GecersizMi && x.Konser != null && x.Konser.KonserTarihi.Date < DateTime.Today);
        if (konserId is int id) query = query.Where(ticket => ticket.KonserId == id);
        var expired = query.ToList();
        if (expired.Count == 0) return 0;

        var used = db.Biletler.AsNoTracking().Select(x => x.SeriNo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var ticket in expired)
        {
            var archiveSerial = $"ARSIV-{ticket.Id:000000}";
            var suffix = 1;
            while (used.Contains(archiveSerial)) archiveSerial = $"ARSIV-{ticket.Id:000000}-{suffix++:00}";
            used.Add(archiveSerial);
            ticket.OncekiSeriNo = ticket.SeriNo;
            ticket.SeriNo = archiveSerial;
            ticket.GecersizMi = true;
        }
        db.SaveChanges();
        return expired.Count;
    }
}
