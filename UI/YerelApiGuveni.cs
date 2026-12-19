namespace KonserSetlist.UI;

/// <summary>
/// Masaüstü, 5147 portundaki sunucunun kendi başlattığı API olduğunu doğrulayamazsa bu oturumda
/// o adrese hiçbir parola, belirteç veya bilet bilgisi göndermez.
/// </summary>
internal static class YerelApiGuveni
{
    public const string EngelMesaji =
        "Bu bilgisayarda 5147 portunu Çal Bakalım dışında bir program kullanıyor. Güvenlik için yönetici girişi, " +
        "yapay zekâ ve topluluk özellikleri bu oturumda kapalı. Diğer programı kapatıp uygulamayı yeniden açın; " +
        "masaüstünden bilet ile oylama çalışmaya devam eder.";

    private static volatile bool _engelli;

    public static bool Engelli => _engelli;

    public static void Engelle() => _engelli = true;

    /// <summary>Yerel adres doğrulanmamışsa kullanmayı reddeder; uzak (HTTPS) adresler bu denetime girmez.</summary>
    public static Uri Denetle(Uri adres)
    {
        if (_engelli && adres.IsLoopback) throw new InvalidOperationException(EngelMesaji);
        return adres;
    }
}
