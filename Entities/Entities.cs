using KonserSetlist.Interfaces;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
namespace KonserSetlist.Entities;
public abstract class Sarki : IEntity
{
    private string _ad = ""; private int _sureSaniye; private string _tur = "";
    public int Id { get; set; }
    public string Ad { get => _ad; set => _ad = string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Şarkı adı boş olamaz.") : value.Trim(); }
    public int SureSaniye { get => _sureSaniye; set => _sureSaniye = value <= 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value; }
    public string Tur { get => _tur; set => _tur = string.IsNullOrWhiteSpace(value) ? "Belirtilmedi" : value.Trim(); }
    public int SanatciId { get; set; }
    public virtual Sanatci? Sanatci { get; set; }
    public abstract string SahneBilgisiGetir();
    public virtual string SureFormatliGetir() => $"{SureSaniye / 60}:{SureSaniye % 60:00}";
}
public class OrijinalSarki : Sarki
{
    public string AlbumAdi { get; set; } = ""; public int? CikisYili { get; set; }
    public override string SahneBilgisiGetir() => $"Orijinal · {AlbumAdi}";
}
public class CoverSarki : Sarki
{
    public string OrijinalSanatci { get; set; } = ""; public string DuzenlemeNotu { get; set; } = "";
    public override string SahneBilgisiGetir() => $"Cover · {OrijinalSanatci} · {DuzenlemeNotu}";
}
public class Sanatci : IEntity
{
    public const int EnFazlaBasarisizGiris = 5;
    public static readonly TimeSpan GirisKilitSuresi = TimeSpan.FromMinutes(15);
    public int Id { get; set; } public string Ad { get; set; } = ""; public bool YeniGrupMu { get; set; }
    public string Eposta { get; set; } = ""; public string EpostaNorm { get; set; } = "";
    public string Biyografi { get; set; } = ""; public string Tur { get; set; } = "Rock";
    public string SifreHash { get; private set; } = "";
    public string SifreKasa { get; private set; } = "";
    public bool IlkGirisSifreDegisimiZorunlu { get; private set; }
    public int BasarisizGirisSayisi { get; private set; }
    public DateTime? GirisKilidiBitisUtc { get; private set; }
    public bool SifreTanimliMi => !string.IsNullOrWhiteSpace(SifreHash);
    public virtual ICollection<Sarki> Sarkilar { get; set; } = new List<Sarki>(); public virtual ICollection<Konser> Konserler { get; set; } = new List<Konser>();

    public void SifreBelirle(string sifre, bool ilkGirisSifreDegisimiZorunlu = false, bool kurtarilabilirKopyaSakla = true)
    {
        if (string.IsNullOrWhiteSpace(sifre) || sifre.Length < 6)
            throw new ArgumentException("Şifre en az 6 karakter olmalı.", nameof(sifre));
        var salt = RandomNumberGenerator.GetBytes(16);
        const int iterations = 120_000;
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sifre), salt, iterations, HashAlgorithmName.SHA256, 32);
        SifreHash = $"pbkdf2-sha256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        SifreKasa = kurtarilabilirKopyaSakla && OperatingSystem.IsWindows() ? WindowsSifreKoruma.Koru(sifre) : "";
        IlkGirisSifreDegisimiZorunlu = ilkGirisSifreDegisimiZorunlu;
    }

    public void SifreHashiniAyarla(string hash)
    {
        SifreHash = string.IsNullOrWhiteSpace(hash) ? throw new ArgumentException("Şifre özeti boş olamaz.", nameof(hash)) : hash;
        SifreKasa = "";
        IlkGirisSifreDegisimiZorunlu = false;
    }

    public void IlkGirisSifreDegisiminiZorunluYap() => IlkGirisSifreDegisimiZorunlu = true;

    public void SifreKasala(string sifre) => SifreKasa = OperatingSystem.IsWindows() ? WindowsSifreKoruma.Koru(sifre) : "";

    public string? SifreyiCoz()
    {
        if (!OperatingSystem.IsWindows()) return null;
        if (string.IsNullOrWhiteSpace(SifreKasa)) return null;
        try { return WindowsSifreKoruma.Coz(SifreKasa); }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
    }

    public bool SifreDogrula(string sifre)
    {
        if (string.IsNullOrWhiteSpace(SifreHash)) return false;
        try
        {
            var parts = SifreHash.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2-sha256") return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sifre), salt, int.Parse(parts[1]), HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
    }

    public TimeSpan? GirisKilidiKalanSure(DateTime utcNow)
    {
        if (GirisKilidiBitisUtc is not DateTime kilitBitis) return null;
        var kalan = kilitBitis - utcNow;
        if (kalan > TimeSpan.Zero) return kalan;
        BasarisizGirisSayisi = 0;
        GirisKilidiBitisUtc = null;
        return null;
    }

    public bool BasarisizGirisKaydet(DateTime utcNow)
    {
        if (GirisKilidiKalanSure(utcNow) is not null) return true;
        BasarisizGirisSayisi++;
        if (BasarisizGirisSayisi < EnFazlaBasarisizGiris) return false;
        BasarisizGirisSayisi = 0;
        GirisKilidiBitisUtc = utcNow.Add(GirisKilitSuresi);
        return true;
    }

    public void BasariliGirisKaydet()
    {
        BasarisizGirisSayisi = 0;
        GirisKilidiBitisUtc = null;
    }
}
public class Konser : IEntity
{
    private int _maxSetlistSarkiSayisi = 15;
    public int Id { get; set; } public string KonserAdi { get; set; } = ""; public string Mekan { get; set; } = "";
    public DateTime KonserTarihi { get; set; } public int MaxSetlistSarkiSayisi { get => _maxSetlistSarkiSayisi; set => _maxSetlistSarkiSayisi = value is < 1 or > 50 ? throw new ArgumentOutOfRangeException(nameof(value), "Limit 1–50 arasında olmalı.") : value; }
    public bool EsitOylarinTamaminiDahilEt { get; set; }
    public bool OylamaAcikMi { get; set; } = true;
    public DateTime? OylamaBaslangicUtc { get; set; }
    public DateTime? OylamaBitisUtc { get; set; }
    public int SanatciId { get; set; } public virtual Sanatci? Sanatci { get; set; }
}
public class Bilet : IEntity
{
    private string _seriNo = "";
    public int Id { get; set; } public string SeriNo { get => _seriNo; set { var s = value?.Trim().ToUpperInvariant() ?? ""; _seriNo = s.Length is < 6 or > 40 ? throw new ArgumentException("Seri numarası 6–40 karakter arasında olmalı.") : s; } }
    public string OncekiSeriNo { get; set; } = ""; public bool GecersizMi { get; set; }
    public bool OyKullanildiMi { get; set; } public int KonserId { get; set; } public virtual Konser? Konser { get; set; }
    public void OyHakkiKullan() { if (OyKullanildiMi) throw new InvalidOperationException("Bu biletle daha önce oy kullanılmış."); OyKullanildiMi = true; }
}
public class Oy : IEntity { public int Id { get; set; } public int BiletId { get; set; } public int KonserId { get; set; } public int SarkiId { get; set; } public DateTime OyTarihi { get; set; } = DateTime.UtcNow; }

public class AdminHesabi : IGirisKilitliHesap
{
    public int Id { get; set; }
    public string Eposta { get; set; } = "";
    public string EpostaNorm { get; set; } = "";
    public string SifreHash { get; set; } = "";
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
    public bool EtkinMi { get; set; } = true;
    public int BasarisizGirisSayisi { get; set; }
    public DateTime? GirisKilidiBitisUtc { get; set; }
}

public enum VideoIncelemeDurumu { Bekliyor, Onaylandi, Reddedildi }
public enum VideoRiskSeviyesi { Bilinmiyor, Dusuk, Orta, Yuksek }

/// <summary>Stores private user video metadata; binary files stay outside the web root.</summary>
public class KullaniciVideosu : IEntity
{
    public int Id { get; set; }
    public int? BiletId { get; set; }
    public int? KonserId { get; set; }
    public int? YukleyenKullaniciId { get; set; }
    public string Baslik { get; set; } = "";
    public string DepolamaAnahtari { get; set; } = "";
    public string IcerikTuru { get; set; } = "";
    public long BoyutBayt { get; set; }
    public DateTime YuklenmeUtc { get; set; } = DateTime.UtcNow;
    public VideoRiskSeviyesi AiRiskSeviyesi { get; set; }
    public string AiGerekce { get; set; } = "";
    public VideoIncelemeDurumu IncelemeDurumu { get; set; } = VideoIncelemeDurumu.Bekliyor;
    public string KararNotu { get; set; } = "";
    public int? KararVerenAdminId { get; set; }
    public DateTime? KararUtc { get; set; }
}

public class KonserSarkiTercihi : IEntity
{
    public int Id { get; set; }
    public int KonserId { get; set; }
    public int SarkiId { get; set; }
    public bool SetlisttenCikar { get; set; }
}

/// <summary>Immutable song order captured when an artist finalizes a concert setlist.</summary>
public class KonserSetlistSarki : IEntity
{
    public int Id { get; set; }
    public int KonserId { get; set; }
    public int SarkiId { get; set; }
    public int Sira { get; set; }
    public int OySayisi { get; set; }
    public bool CalindiMi { get; set; }
    public virtual Konser? Konser { get; set; }
    public virtual Sarki? Sarki { get; set; }
}

internal static class WindowsSifreKoruma
{
    private const string UserScopePrefix = "dpapi-user-v1:";
    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob { public int Length; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public static string Koru(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var inputMemory = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, inputMemory, bytes.Length);
        var input = new DataBlob { Length = bytes.Length, Data = inputMemory };
        try
        {
            if (!CryptProtectData(ref input, "Konser Setlist group password", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
                throw new CryptographicException(Marshal.GetLastWin32Error());
            try
            {
                var protectedBytes = new byte[output.Length];
                Marshal.Copy(output.Data, protectedBytes, 0, output.Length);
                return UserScopePrefix + Convert.ToBase64String(protectedBytes);
            }
            finally { if (output.Data != IntPtr.Zero) LocalFree(output.Data); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            Marshal.FreeHGlobal(inputMemory);
        }
    }

    public static string Coz(string protectedValue)
    {
        var payload = protectedValue.StartsWith(UserScopePrefix, StringComparison.Ordinal)
            ? protectedValue[UserScopePrefix.Length..]
            : protectedValue;
        var bytes = Convert.FromBase64String(payload);
        var inputMemory = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, inputMemory, bytes.Length);
        var input = new DataBlob { Length = bytes.Length, Data = inputMemory };
        try
        {
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output))
                throw new CryptographicException(Marshal.GetLastWin32Error());
            try
            {
                var plainBytes = new byte[output.Length];
                Marshal.Copy(output.Data, plainBytes, 0, output.Length);
                try { return Encoding.UTF8.GetString(plainBytes); }
                finally { CryptographicOperations.ZeroMemory(plainBytes); }
            }
            finally { if (output.Data != IntPtr.Zero) LocalFree(output.Data); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            Marshal.FreeHGlobal(inputMemory);
        }
    }

    public static bool KullaniciKapsamindaMi(string protectedValue) =>
        protectedValue.StartsWith(UserScopePrefix, StringComparison.Ordinal);
}
