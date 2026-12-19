using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace KonserSetlist.UI;

/// <summary>
/// Telefonla oylama QR kodunun taşıyacağı adresi üretir. Adres yalnız sayfayı ve konser numarasını
/// içerir; bilet seri numarası veya oy yetkisi QR'a hiçbir zaman eklenmez.
/// </summary>
public static class OylamaQrBaglantisi
{
    public const int ApiPort = 5147;
    /// <summary>Telefon oylaması için ayrı, yalnız seyirci uçlarını açan sunucunun portu.</summary>
    public const int SeyirciAgPortu = 5148;
    public const string AdresAyari = "KONSERSETLIST_PUBLIC_VOTE_URL";
    public const string AgAyari = "KONSERSETLIST_SEYIRCI_AGI";

    /// <summary>
    /// Yerel ağ oylaması varsayılan olarak kapalıdır: uygulama her açılışta yalnız bu bilgisayara
    /// (127.0.0.1) hizmet verir. Sanatçı QR kodunu istediğinde onay sorulur ve oy sayfası yalnız
    /// o oturum için ağa açılır. KONSERSETLIST_SEYIRCI_AGI=0 bu seçeneği tamamen kapatır.
    /// </summary>
    public static bool YerelAgOylamasiKullanilabilir =>
        !string.Equals(Environment.GetEnvironmentVariable(AgAyari)?.Trim(), "0", StringComparison.Ordinal);

    /// <summary>Verilen kök adres ve konser için oylama sayfası adresini oluşturur.</summary>
    public static Uri AdresOlustur(Uri kokAdres, int konserId)
    {
        ArgumentNullException.ThrowIfNull(kokAdres);
        if (konserId <= 0) throw new ArgumentOutOfRangeException(nameof(konserId), "Konser numarası pozitif olmalı.");
        if (!kokAdres.IsAbsoluteUri || (kokAdres.Scheme != Uri.UriSchemeHttp && kokAdres.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Oylama adresi http veya https ile başlamalı.", nameof(kokAdres));
        if (!string.IsNullOrEmpty(kokAdres.UserInfo))
            throw new ArgumentException("Oylama adresi kullanıcı adı veya parola içeremez.", nameof(kokAdres));

        var builder = new UriBuilder(kokAdres)
        {
            Path = kokAdres.AbsolutePath.TrimEnd('/') + "/oy/",
            Query = $"konser={konserId}",
            Fragment = string.Empty
        };
        return builder.Uri;
    }

    /// <summary>
    /// QR kökünü belirler: önce KONSERSETLIST_PUBLIC_VOTE_URL ayarı, yoksa bilgisayarın yerel ağ IPv4 adresi.
    /// Kullanılabilir adres yoksa null ve kullanıcıya gösterilecek açıklama döner. YerelAg true ise adres
    /// bu bilgisayarda açılması gereken seyirci ağı sunucusunu gösterir.
    /// </summary>
    public static (Uri? KokAdres, string? Sorun, bool YerelAg) KokAdresiBul()
    {
        var ayar = Environment.GetEnvironmentVariable(AdresAyari)?.Trim();
        if (!string.IsNullOrEmpty(ayar))
        {
            return Uri.TryCreate(ayar, UriKind.Absolute, out var ayarAdresi) &&
                   (ayarAdresi.Scheme == Uri.UriSchemeHttp || ayarAdresi.Scheme == Uri.UriSchemeHttps) &&
                   string.IsNullOrEmpty(ayarAdresi.UserInfo)
                ? (ayarAdresi, null, false)
                : (null, $"{AdresAyari} ayarı geçerli bir http/https adresi değil.", false);
        }

        if (!YerelAgOylamasiKullanilabilir)
            return (null, $"Telefonla oylama bu bilgisayarda kapatılmış ({AgAyari}=0). Açmak için bu ayarı kaldırıp uygulamayı yeniden başlatın.", false);

        var ip = YerelAgIpv4Bul();
        return ip is null
            ? (null, "Bilgisayar bir Wi-Fi veya kablolu ağa bağlı görünmüyor. Telefonla aynı ağa (ör. telefonun hotspot'u) bağlanıp tekrar deneyin.", false)
            : (new Uri($"http://{ip}:{SeyirciAgPortu}/"), null, true);
    }

    /// <summary>Ağ geçidi olan, çalışan Wi-Fi veya Ethernet kartının özel IPv4 adresini seçer.</summary>
    public static IPAddress? YerelAgIpv4Bul()
    {
        try
        {
            var adaylar = NetworkInterface.GetAllNetworkInterfaces()
                .Where(kart => kart.OperationalStatus == OperationalStatus.Up &&
                               kart.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .Select(kart => (Kart: kart, Ozellik: kart.GetIPProperties()))
                .Where(x => x.Ozellik.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(x => x.Ozellik.UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && OzelAgAdresiMi(a.Address))
                    .Select(a => (x.Kart, a.Address)))
                .OrderBy(x => x.Kart.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
                .ToList();
            return adaylar.Count == 0 ? null : adaylar[0].Address;
        }
        catch (NetworkInformationException) { return null; }
    }

    /// <summary>10.x, 172.16–31.x ve 192.168.x özel ağ aralıklarını tanır.</summary>
    public static bool OzelAgAdresiMi(IPAddress adres)
    {
        ArgumentNullException.ThrowIfNull(adres);
        if (adres.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = adres.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }
}
