using KonserSetlist.Interfaces;

namespace KonserSetlist.Entities;

public class ToplulukHesabi : IGirisKilitliHesap
{
    public int Id { get; set; }
    public string Eposta { get; set; } = "";
    public string EpostaNorm { get; set; } = "";
    public string SifreHash { get; set; } = "";
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
    public bool EtkinMi { get; set; } = true;
    public string Rol { get; set; } = "Uye";
    public int? SanatciId { get; set; }
    public int BasarisizGirisSayisi { get; set; }
    public DateTime? GirisKilidiBitisUtc { get; set; }
}

public class VideoYorumu : IEntity
{
    public int Id { get; set; }
    public int VideoId { get; set; }
    public int KullaniciId { get; set; }
    public string Icerik { get; set; } = "";
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
}

public class VideoBegenisi : IEntity
{
    public int Id { get; set; }
    public int VideoId { get; set; }
    public int KullaniciId { get; set; }
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
}

public class VideoSikayeti : IEntity
{
    public int Id { get; set; }
    public int VideoId { get; set; }
    public int KullaniciId { get; set; }
    public string Neden { get; set; } = "";
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
    public bool IncelendiMi { get; set; }
}

public class GrupBasvurusu : IEntity
{
    public int Id { get; set; }
    public int KullaniciId { get; set; }
    public string GrupAdi { get; set; } = "";
    public string Tur { get; set; } = "";
    public string Mesaj { get; set; } = "";
    public DateTime OlusturulduUtc { get; set; } = DateTime.UtcNow;
    public string Durum { get; set; } = "Bekliyor";
}
