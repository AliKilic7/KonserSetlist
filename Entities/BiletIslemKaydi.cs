using KonserSetlist.Interfaces;

namespace KonserSetlist.Entities;

public enum BiletIslemTuru
{
    Aktarim = 1,
    Iptal = 2
}

/// <summary>Ticket import/cancellation audit data without retaining uploaded serial lists.</summary>
public sealed class BiletIslemKaydi : IEntity
{
    public int Id { get; set; }
    public int SanatciId { get; set; }
    public int KonserId { get; set; }
    public BiletIslemTuru IslemTuru { get; set; }
    public int EslesenBiletSayisi { get; set; }
    public int DegisenBiletSayisi { get; set; }
    public DateTime IslemTarihiUtc { get; set; } = DateTime.UtcNow;
}
