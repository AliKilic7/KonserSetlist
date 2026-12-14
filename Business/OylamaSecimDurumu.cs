namespace KonserSetlist.Business;

public static class OylamaSecimDurumu
{
    public static bool GonderilebilirMi(int seciliSarkiSayisi, int maksimumSarkiSayisi)
    {
        return maksimumSarkiSayisi is >= 1 and <= 50
            && seciliSarkiSayisi >= 1
            && seciliSarkiSayisi <= maksimumSarkiSayisi;
    }
}
