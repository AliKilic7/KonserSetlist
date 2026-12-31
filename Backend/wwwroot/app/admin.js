// Admin paneli (web): özet, grup / konser oluşturma, video onayı, bildirimler, başvurular, kullanıcılar, adminler ve AI incelemeleri.
import { h, api, sayfayaYaz, bildir, oturum, tarihYaz, boyutYaz, mesgul, durumSatiri, bolum, sekmeler } from "./ortak.js";

const ROL = "admin";

async function adminApi(yontem, adres, secenekler = {}) {
  const o = oturum.al(ROL);
  try {
    return await api(yontem, adres, { ...secenekler, belirtec: o ? o.belirtec : undefined });
  } catch (hata) {
    if (hata.durum === 401) { oturum.sil(ROL); bildir("Admin oturumu sona erdi. Yeniden giriş yap."); adminSayfasi(); }
    throw hata;
  }
}

export function adminSayfasi() {
  const o = oturum.al(ROL);
  if (!o) return girisCiz();
  sayfayaYaz(
    h("div", { class: "bolum-baslik" },
      h("div", {}, h("p", { class: "etiket" }, "Admin paneli"), h("h1", {}, "Yönetim")),
      h("div", { class: "dugme-satiri" },
        h("span", { class: "ikincil kucuk" }, o.eposta || ""),
        h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: cikis }, "Çıkış"))),
    sekmeler([
      ["ozet", "Özet"], ["gruplar", "Gruplar ve konserler"], ["videolar", "Video onayı"], ["bildirimler", "Bildirimler"],
      ["basvurular", "Başvurular"], ["kullanicilar", "Kullanıcılar"], ["adminler", "Adminler"], ["ai", "AI asistan"]
    ], "ozet", (sekme, govde) => ({
      ozet: ozetCiz, gruplar: gruplarCiz, videolar: videolarCiz, bildirimler: bildirimlerCiz,
      basvurular: basvurularCiz, kullanicilar: kullanicilarCiz, adminler: adminlerCiz, ai: aiCiz
    })[sekme](govde)));
  return null;
}

function girisCiz() {
  const eposta = h("input", { type: "email", autocomplete: "username", required: true, maxlength: "254" });
  const sifre = h("input", { type: "password", autocomplete: "current-password", required: true, maxlength: "128" });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Giriş yap");
  const form = h("form", { novalidate: true }, h("label", {}, "E-posta", eposta), h("label", {}, "Şifre", sifre), durum.el, h("div", { class: "dugme-satiri" }, gonder));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    if (!eposta.value.trim() || !sifre.value) { durum.hata("E-posta ve şifre zorunlu."); return; }
    await mesgul(gonder, "Bekle…", async () => {
      try {
        const c = await api("POST", "/api/admin/login", { govde: { email: eposta.value.trim(), password: sifre.value } });
        oturum.kaydet(ROL, c.accessToken, c.expiresInSeconds, { eposta: c.email });
        sifre.value = "";
        adminSayfasi();
      } catch (hata) {
        durum.hata(hata.durum === 401 ? "E-posta veya şifre hatalı. Art arda hatalı denemelerde hesap 15 dakika kilitlenir." : hata.message);
      }
    });
  });
  sayfayaYaz(h("div", { class: "kart dar" },
    h("p", { class: "etiket" }, "Admin paneli"), h("h1", {}, "Yönetici girişi"),
    h("p", { class: "ikincil" }, "Oturum 30 dakika sürer ve yalnız bu sekmede tutulur."), form));
}

async function cikis() {
  const o = oturum.al(ROL);
  oturum.sil(ROL);
  if (o) { try { await api("POST", "/api/admin/logout", { belirtec: o.belirtec }); } catch { /* yok say */ } }
  adminSayfasi();
}

function aiKutusu(baslik, aciklama, adres, ciktiAl) {
  const alan = h("div");
  const dugme = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, baslik);
  dugme.addEventListener("click", () => mesgul(dugme, "Düşünüyor…", async () => {
    try {
      const c = await adminApi("POST", adres);
      alan.replaceChildren(h("pre", { class: "ai-cevap" }, ciktiAl(c) || "Yanıt alınamadı."),
        h("p", { class: "ai-not" }, "AI çıktısı yalnız yardımcıdır; veriyi değiştirmez, karar adminindir."));
    } catch (hata) { alan.replaceChildren(h("p", { class: "hata" }, hata.message)); }
  }));
  return h("article", { class: "kart" }, h("h3", {}, baslik), h("p", { class: "ikincil kucuk" }, aciklama), dugme, alan);
}

async function ozetCiz(govde) {
  const p = await adminApi("GET", "/api/admin/dashboard");
  govde.replaceChildren(
    h("div", { class: "istatistikler" },
      [["Grup", p.groups], ["Konser", p.concerts], ["Bilet", p.tickets], ["Oy", p.votes]].map(([ad, deger]) =>
        h("div", { class: "istatistik" }, h("span", { class: "ikincil kucuk" }, ad), h("strong", {}, deger)))),
    h("div", { class: "iki-sutun bolum" },
      aiKutusu("AI sistem özeti", "Grupların konser, şarkı, bilet ve oy sayılarına göre kısa değerlendirme.", "/api/admin/ai/summary", (c) => c.summary),
      aiKutusu("AI oy örüntüsü incelemesi", "Anonim konser toplamlarından olağandışı oy örüntülerini özetler.", "/api/admin/ai/vote-review", (c) => c.summary)));
}

async function gruplarCiz(govde) {
  const gruplar = await adminApi("GET", "/api/admin/groups");
  // Grup oluşturma
  const ad = h("input", { type: "text", maxlength: "120", required: true });
  const tur = h("input", { type: "text", maxlength: "80", placeholder: "Örn. Rock" });
  const eposta = h("input", { type: "email", maxlength: "254", required: true });
  const grupDurum = durumSatiri();
  const sonuc = h("div");
  const grupGonder = h("button", { type: "submit" }, "Grup hesabı aç");
  const grupForm = h("form", { novalidate: true }, h("label", {}, "Grup adı", ad), h("label", {}, "Tür", tur), h("label", {}, "Grup e-postası", eposta), grupDurum.el, sonuc, h("div", { class: "dugme-satiri" }, grupGonder));
  grupForm.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    grupDurum.temizle();
    sonuc.replaceChildren();
    if (!ad.value.trim()) { grupDurum.hata("Grup adı zorunlu."); return; }
    if (!eposta.value.trim() || !eposta.checkValidity()) { grupDurum.hata("Geçerli bir e-posta yaz."); return; }
    await mesgul(grupGonder, "Oluşturuluyor…", async () => {
      try {
        const c = await adminApi("POST", "/api/admin/groups", { govde: { name: ad.value.trim(), genre: tur.value.trim(), email: eposta.value.trim() } });
        grupForm.reset();
        grupDurum.basari(c.invitationEmailSent ? `${c.ad} oluşturuldu; ilk giriş şifresi e-postayla gönderildi.` : `${c.ad} oluşturuldu.`);
        if (c.temporaryPassword) {
          sonuc.replaceChildren(h("p", { class: "kucuk" }, "E-posta gönderilemedi. Geçici şifre yalnız şimdi görünür; gruba güvenli bir yoldan ilet:"),
            h("p", { class: "gizli-deger" }, c.temporaryPassword));
        }
        await listeyiYenile();
      } catch (hata) { grupDurum.hata(hata.message); }
    });
  });

  // Konser oluşturma
  const grupSec = h("select", { required: true });
  const kAd = h("input", { type: "text", maxlength: "120", required: true });
  const mekan = h("input", { type: "text", maxlength: "120", required: true });
  const tarih = h("input", { type: "datetime-local", required: true });
  const limit = h("input", { type: "number", min: "1", max: "50", value: "15", required: true });
  const kDurum = durumSatiri();
  const kGonder = h("button", { type: "submit" }, "Konser oluştur");
  const konserForm = h("form", { novalidate: true }, h("label", {}, "Grup", grupSec), h("label", {}, "Konser adı", kAd), h("label", {}, "Mekan", mekan),
    h("label", {}, "Tarih ve saat", tarih), h("label", {}, "Setlist limiti (1–50 şarkı)", limit), kDurum.el, h("div", { class: "dugme-satiri" }, kGonder));
  konserForm.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    kDurum.temizle();
    const sayi = Number.parseInt(limit.value, 10);
    if (!grupSec.value) { kDurum.hata("Önce bir grup seç."); return; }
    if (!kAd.value.trim() || !mekan.value.trim()) { kDurum.hata("Konser adı ve mekan zorunlu."); return; }
    if (!tarih.value) { kDurum.hata("Konser tarihini seç."); return; }
    if (!(sayi >= 1 && sayi <= 50)) { kDurum.hata("Setlist limiti 1–50 arasında olmalı."); return; }
    await mesgul(kGonder, "Oluşturuluyor…", async () => {
      try {
        await adminApi("POST", "/api/admin/concerts", { govde: { artistId: Number(grupSec.value), name: kAd.value.trim(), venue: mekan.value.trim(), date: tarih.value, maxSongs: sayi } });
        konserForm.reset();
        limit.value = "15";
        kDurum.basari("Konser oluşturuldu. Biletleri masaüstü uygulamasından üretebilirsin.");
        await listeyiYenile();
      } catch (hata) { kDurum.hata(hata.message); }
    });
  });

  const tabloAlani = h("div", { class: "kart tablo-sarici" });
  function ciz(liste) {
    grupSec.replaceChildren(h("option", { value: "" }, "Grup seç"), ...liste.map((g) => h("option", { value: String(g.id) }, g.ad)));
    tabloAlani.replaceChildren(liste.length
      ? h("table", {},
          h("thead", {}, h("tr", {}, h("th", {}, "Grup"), h("th", {}, "Tür"), h("th", {}, "E-posta"), h("th", { class: "sayi" }, "Konser"), h("th", { class: "sayi" }, "Şarkı"), h("th", { class: "sayi" }, "Bilet"), h("th", { class: "sayi" }, "Oy"))),
          h("tbody", {}, liste.map((g) => h("tr", {}, h("td", {}, h("strong", {}, g.ad)), h("td", {}, g.tur), h("td", {}, g.eposta || ""),
            h("td", { class: "sayi" }, g.konserSayisi), h("td", { class: "sayi" }, g.sarkiSayisi), h("td", { class: "sayi" }, g.biletSayisi), h("td", { class: "sayi" }, g.oySayisi)))))
      : h("p", { class: "bos" }, "Henüz grup yok."));
  }
  async function listeyiYenile() { ciz(await adminApi("GET", "/api/admin/groups")); }
  ciz(gruplar);

  govde.replaceChildren(
    tabloAlani,
    h("div", { class: "iki-sutun bolum" },
      h("article", { class: "kart" }, h("h2", {}, "Yeni grup"), grupForm),
      h("article", { class: "kart" }, h("h2", {}, "Yeni konser"), konserForm)));
}

async function videolarCiz(govde) {
  const videolar = await adminApi("GET", "/api/admin/videos/pending");
  if (!videolar.length) { govde.replaceChildren(h("p", { class: "bos" }, "Onay bekleyen video yok.")); return; }
  govde.replaceChildren(h("div", { class: "akis" }, videolar.map((v) => {
    const oynatici = h("div");
    const izle = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, "Videoyu aç");
    izle.addEventListener("click", () => mesgul(izle, "Açılıyor…", async () => {
      // Admin içeriği bearer oturumu ister; bu yüzden video önce indirilip yerel bir blob adresinden oynatılır.
      const o = oturum.al(ROL);
      try {
        const yanit = await fetch(`/api/admin/videos/${v.id}/content`, { headers: { Authorization: `Bearer ${o ? o.belirtec : ""}` }, cache: "no-store" });
        if (!yanit.ok) throw new Error(yanit.status === 401 ? "Oturum sona erdi." : "Video açılamadı.");
        const adres = URL.createObjectURL(await yanit.blob());
        oynatici.replaceChildren(h("video", { controls: true, playsinline: true, src: adres }));
      } catch (hata) { oynatici.replaceChildren(h("p", { class: "hata" }, hata.message)); }
    }));
    const not = h("input", { type: "text", maxlength: "500", placeholder: "Admin notu (isteğe bağlı)", "aria-label": "Admin notu" });
    const durum = durumSatiri();
    const karar = (deger) => async (olay) => {
      const dugme = olay.currentTarget;
      await mesgul(dugme, "Kaydediliyor…", async () => {
        try {
          await adminApi("POST", `/api/admin/videos/${v.id}/decision`, { govde: { decision: deger, note: not.value.trim() } });
          bildir(deger === "approve" ? "Video onaylandı ve yayımlandı." : "Video reddedildi.");
          await videolarCiz(govde);
        } catch (hata) { durum.hata(hata.message); }
      });
    };
    const riskSinif = v.aiRisk === "Yuksek" ? "rozet" : v.aiRisk === "Dusuk" ? "rozet yesil" : "rozet notr";
    return h("article", { class: "kart video-kart" }, oynatici,
      h("div", { class: "video-govde" },
        h("p", { class: "etiket" }, [v.artist, v.concert].filter(Boolean).join(" · ") || "Konser seçilmedi"),
        h("h3", {}, v.baslik),
        h("p", { class: "ikincil kucuk" }, [tarihYaz(v.yuklenmeUtc, true), boyutYaz(v.boyutBayt), v.icerikTuru].filter(Boolean).join(" · ")),
        h("div", { class: "dugme-satiri" }, h("span", { class: riskSinif }, `AI risk: ${({ Dusuk: "Düşük", Orta: "Orta", Yuksek: "Yüksek" })[v.aiRisk] || "Bilinmiyor"}`)),
        v.aiGerekce ? h("p", { class: "kucuk" }, v.aiGerekce) : null,
        not, durum.el,
        h("div", { class: "dugme-satiri" }, izle,
          h("button", { type: "button", class: "kucuk-dugme", onclick: karar("approve") }, "Onayla"),
          h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: karar("reject") }, "Reddet"))));
  })));
}

async function bildirimlerCiz(govde) {
  const liste = await adminApi("GET", "/api/admin/community/reports");
  if (!liste.length) { govde.replaceChildren(h("p", { class: "bos" }, "Açık kullanıcı bildirimi yok.")); return; }
  govde.replaceChildren(h("div", { class: "kart tablo-sarici" }, h("table", {},
    h("thead", {}, h("tr", {}, h("th", {}, "Video"), h("th", {}, "Neden"), h("th", {}, "Bildiren"), h("th", {}, "Tarih"), h("th", {}, ""))),
    h("tbody", {}, liste.map((r) => {
      const karar = (kaldir) => async (olay) => {
        if (kaldir && !window.confirm(`"${r.title || "Video"}" yayından kaldırılsın mı?`)) return;
        await mesgul(olay.currentTarget, "…", async () => {
          try {
            await adminApi("POST", `/api/admin/community/reports/${r.id}/decision`, { govde: { removeVideo: kaldir } });
            bildir(kaldir ? "Video yayından kaldırıldı." : "Bildirim kapatıldı.");
            await bildirimlerCiz(govde);
          } catch (hata) { bildir(hata.message); }
        });
      };
      return h("tr", {}, h("td", {}, r.title || `#${r.videoId}`), h("td", {}, r.reason), h("td", {}, r.reporter || ""), h("td", {}, tarihYaz(r.createdAtUtc, true)),
        h("td", {}, h("div", { class: "dugme-satiri" },
          h("button", { type: "button", class: "kucuk-dugme", onclick: karar(true) }, "Videoyu kaldır"),
          h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: karar(false) }, "Sorun yok"))));
    })))));
}

async function basvurularCiz(govde) {
  const liste = await adminApi("GET", "/api/admin/community/group-requests");
  if (!liste.length) { govde.replaceChildren(h("p", { class: "bos" }, "Sanatçı / grup başvurusu yok.")); return; }
  govde.replaceChildren(h("div", { class: "kart tablo-sarici" }, h("table", {},
    h("thead", {}, h("tr", {}, h("th", {}, "Grup"), h("th", {}, "Tür"), h("th", {}, "Başvuran"), h("th", {}, "Açıklama"), h("th", {}, "Durum"), h("th", {}, ""))),
    h("tbody", {}, liste.map((b) => {
      const karar = (onay) => async (olay) => {
        await mesgul(olay.currentTarget, "…", async () => {
          try {
            await adminApi("POST", `/api/admin/community/group-requests/${b.id}/decision`, { govde: { approve: onay } });
            bildir(onay ? `${b.grupAdi} onaylandı; başvuran sanatçı paneline girebilir.` : "Başvuru reddedildi.");
            await basvurularCiz(govde);
          } catch (hata) { bildir(hata.message); }
        });
      };
      return h("tr", {}, h("td", {}, h("strong", {}, b.grupAdi)), h("td", {}, b.tur), h("td", {}, b.eposta || ""), h("td", {}, b.mesaj),
        h("td", {}, h("span", { class: b.durum === "Bekliyor" ? "rozet" : "rozet notr" }, b.durum)),
        h("td", {}, b.durum === "Bekliyor" ? h("div", { class: "dugme-satiri" },
          h("button", { type: "button", class: "kucuk-dugme", onclick: karar(true) }, "Onayla"),
          h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: karar(false) }, "Reddet")) : ""));
    })))));
}

async function kullanicilarCiz(govde) {
  const [uyeler, gruplar] = await Promise.all([adminApi("GET", "/api/admin/community/members"), adminApi("GET", "/api/admin/groups")]);
  if (!uyeler.length) { govde.replaceChildren(h("p", { class: "bos" }, "Kayıtlı topluluk kullanıcısı yok.")); return; }
  govde.replaceChildren(
    h("p", { class: "ikincil kucuk" }, "Bir kullanıcı yalnız e-postası aynı olan sanatçı hesabına atanabilir; atama sanatçı paneli şifresini kullanıcının şifresiyle eşitler."),
    h("div", { class: "kart tablo-sarici" }, h("table", {},
      h("thead", {}, h("tr", {}, h("th", {}, "E-posta"), h("th", {}, "Rol"), h("th", {}, "Sanatçı"), h("th", {}, "Kayıt"), h("th", {}, "Durum"), h("th", {}, ""))),
      h("tbody", {}, uyeler.map((u) => {
        const uygun = gruplar.filter((g) => (g.eposta || "").toLocaleLowerCase("tr-TR") === (u.eposta || "").toLocaleLowerCase("tr-TR"));
        let islem = "";
        if (!u.sanatciId && u.etkinMi && uygun.length) {
          islem = h("button", { type: "button", class: "kucuk-dugme", onclick: async (olay) => {
            if (!window.confirm(`${u.eposta} kullanıcısı ${uygun[0].ad} sanatçı hesabına atansın mı?`)) return;
            await mesgul(olay.currentTarget, "…", async () => {
              try {
                await adminApi("PUT", `/api/admin/community/members/${u.id}/artist`, { govde: { artistId: uygun[0].id } });
                bildir("Kullanıcı sanatçı hesabına atandı.");
                await kullanicilarCiz(govde);
              } catch (hata) { bildir(hata.message); }
            });
          } }, `${uygun[0].ad} hesabına ata`);
        }
        return h("tr", {}, h("td", {}, u.eposta), h("td", {}, u.rol), h("td", {}, u.sanatciAdi || ""), h("td", {}, tarihYaz(u.olusturulduUtc)),
          h("td", {}, h("span", { class: u.etkinMi ? "rozet yesil" : "rozet notr" }, u.etkinMi ? "Etkin" : "Devre dışı")), h("td", {}, islem));
      })))));
}

async function adminlerCiz(govde) {
  const liste = await adminApi("GET", "/api/admin/admins");
  const eposta = h("input", { type: "email", maxlength: "254", required: true });
  const sifre = h("input", { type: "password", autocomplete: "new-password", minlength: "12", maxlength: "128", required: true });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Admin ekle");
  const form = h("form", { novalidate: true }, h("label", {}, "E-posta", eposta), h("label", {}, "Şifre (12–128 karakter)", sifre), durum.el, h("div", { class: "dugme-satiri" }, gonder));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    if (!eposta.value.trim() || !eposta.checkValidity()) { durum.hata("Geçerli bir e-posta yaz."); return; }
    if (sifre.value.length < 12 || sifre.value.length > 128) { durum.hata("Admin şifresi 12–128 karakter arasında olmalı."); return; }
    await mesgul(gonder, "Ekleniyor…", async () => {
      try {
        await adminApi("POST", "/api/admin/admins", { govde: { email: eposta.value.trim(), password: sifre.value } });
        bildir("Admin hesabı eklendi.");
        await adminlerCiz(govde);
      } catch (hata) { durum.hata(hata.message); }
    });
  });
  govde.replaceChildren(h("div", { class: "iki-sutun" },
    h("div", { class: "kart tablo-sarici" }, h("table", {},
      h("thead", {}, h("tr", {}, h("th", {}, "E-posta"), h("th", {}, "Oluşturulma"), h("th", {}, "Durum"))),
      h("tbody", {}, liste.map((a) => h("tr", {}, h("td", {}, a.eposta), h("td", {}, tarihYaz(a.olusturulduUtc)),
        h("td", {}, h("span", { class: a.etkinMi ? "rozet yesil" : "rozet notr" }, a.etkinMi ? "Etkin" : "Devre dışı"))))))),
    h("article", { class: "kart" }, h("h2", {}, "Yeni admin"), form)));
}

function aiCiz(govde) {
  const sohbet = h("div", { class: "sohbet", "aria-live": "polite" },
    h("div", { class: "balon asistan" }, "Bekleyen videolar ve açık bildirimler hakkında sorabilirsin."));
  const mesaj = h("input", { type: "text", maxlength: "1000", placeholder: "Örn. Hangi videolar öncelikli incelenmeli?", "aria-label": "Mesaj" });
  const gonder = h("button", { type: "submit" }, "Sor");
  const form = h("form", { class: "dugme-satiri", novalidate: true }, mesaj, gonder);
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    const metin = mesaj.value.trim();
    if (!metin) return;
    sohbet.append(h("div", { class: "balon ben" }, metin));
    mesaj.value = "";
    await mesgul(gonder, "…", async () => {
      try {
        const c = await adminApi("POST", "/api/admin/ai/chat", { govde: { message: metin } });
        sohbet.append(h("div", { class: "balon asistan" }, c.reply || "Yanıt alınamadı."));
      } catch (hata) { sohbet.append(h("div", { class: "balon asistan" }, hata.message)); }
      sohbet.scrollTop = sohbet.scrollHeight;
    });
  });
  govde.replaceChildren(bolum("Moderasyon asistanı", null, h("div", { class: "kart" }, sohbet, form,
    h("p", { class: "ai-not" }, "AI yalnız öneri verir; video onayı ve bildirim kararları adminindir."))));
}
