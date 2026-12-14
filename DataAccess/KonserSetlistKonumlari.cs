using System.IO;

namespace KonserSetlist.DataAccess;

public static class KonserSetlistKonumlari
{
    public const string VeriDiziniOrtamDegiskeni = "KONSER_SETLIST_DATA_DIR";

    public static string VeritabaniDiziniBul(string? ayarlanmisDizin, string yerelUygulamaDizini)
    {
        var directory = string.IsNullOrWhiteSpace(ayarlanmisDizin)
            ? Path.Combine(yerelUygulamaDizini, "KonserSetlist")
            : ayarlanmisDizin.Trim();
        return Path.GetFullPath(directory);
    }
}
