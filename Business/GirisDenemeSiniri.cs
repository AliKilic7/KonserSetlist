namespace KonserSetlist.Business;

/// <summary>
/// Slows down repeated wrong entries on a shared screen (e.g. ticket serials at the venue kiosk).
/// After <see cref="UcretsizDeneme"/> consecutive failures each further failure imposes a wait
/// that doubles from 30 seconds up to 5 minutes. A successful entry resets the counter.
/// </summary>
public sealed class GirisDenemeSiniri(Func<DateTime>? saat = null)
{
    public const int UcretsizDeneme = 5;
    private static readonly TimeSpan IlkBekleme = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EnUzunBekleme = TimeSpan.FromMinutes(5);

    private readonly Func<DateTime> _saat = saat ?? (() => DateTime.UtcNow);
    private readonly object _kilit = new();
    private int _ardisikHata;
    private DateTime _beklemeBitisUtc = DateTime.MinValue;

    /// <summary>Remaining wait, or <see cref="TimeSpan.Zero"/> when a new attempt is allowed.</summary>
    public TimeSpan KalanBekleme
    {
        get
        {
            lock (_kilit)
            {
                var kalan = _beklemeBitisUtc - _saat();
                return kalan > TimeSpan.Zero ? kalan : TimeSpan.Zero;
            }
        }
    }

    public void HataKaydet()
    {
        lock (_kilit)
        {
            _ardisikHata++;
            if (_ardisikHata < UcretsizDeneme) return;
            var kat = Math.Min(_ardisikHata - UcretsizDeneme, 4);
            var bekleme = TimeSpan.FromTicks(Math.Min(IlkBekleme.Ticks << kat, EnUzunBekleme.Ticks));
            _beklemeBitisUtc = _saat().Add(bekleme);
        }
    }

    public void BasariKaydet()
    {
        lock (_kilit)
        {
            _ardisikHata = 0;
            _beklemeBitisUtc = DateTime.MinValue;
        }
    }

    public static string BeklemeMesaji(TimeSpan kalan)
    {
        var saniye = Math.Max(1, (int)Math.Ceiling(kalan.TotalSeconds));
        return saniye < 60
            ? $"Çok sayıda hatalı bilet girişi yapıldı. {saniye} saniye sonra tekrar deneyin."
            : $"Çok sayıda hatalı bilet girişi yapıldı. Yaklaşık {(int)Math.Ceiling(saniye / 60.0)} dakika sonra tekrar deneyin.";
    }
}
