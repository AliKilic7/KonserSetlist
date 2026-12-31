// Topluluk: konser videoları akışı, beğeni / yorum / bildirim, üyelik, video yükleme, sanatçı başvurusu ve AI asistan.
import { h, ikon, api, sayfayaYaz, bildir, oturum, tarihYaz, boyutYaz, mesgul, durumSatiri, sekmeler } from "./ortak.js";

const ROL = "uye";

function uyeOturumu() { return oturum.al(ROL); }

async function cikisYap() {
  const o = uyeOturumu();
  oturum.sil(ROL);
  if (o) { try { await api("POST", "/api/members/logout", { belirtec: o.belirtec }); } catch { /* oturum zaten düşmüş olabilir */ } }
  bildir("Çıkış yapıldı.");
  window.location.hash = "#/topluluk";
  toplulukSayfasi();
}

/** 401 gelirse yerel oturumu da düşürür ki kullanıcı yeniden giriş ekranına yönlensin. */
async function uyeApi(yontem, adres, secenekler = {}) {
  const o = uyeOturumu();
  try {
    return await api(yontem, adres, { ...secenekler, belirtec: o ? o.belirtec : undefined });
  } catch (hata) {
    if (hata.durum === 401) oturum.sil(ROL);
    throw hata;
  }
}

export async function toplulukSayfasi() {
  const o = uyeOturumu();
  const ust = h("div", { class: "bolum-baslik" },
    h("div", {}, h("p", { class: "etiket" }, "Topluluk"), h("h1", {}, "Konserlerden kareler")),
    o
      ? h("div", { class: "dugme-satiri" },
          h("span", { class: "ikincil kucuk" }, o.eposta || ""),
          h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: cikisYap }, "Çıkış"))
      : h("a", { class: "dugme kucuk-dugme", href: "#/giris" }, "Giriş yap / Üye ol"));

  sayfayaYaz(ust, sekmeler(
    o
      ? [["akis", "Videolar"], ["yukle", "Video yükle"], ["asistan", "AI asistan"], ["basvuru", "Sanatçı başvurusu"]]
      : [["akis", "Videolar"]],
    "akis",
    (sekme, govde) => {
      if (sekme === "akis") return akisCiz(govde);
      if (sekme === "yukle") return yuklemeCiz(govde);
      if (sekme === "asistan") return asistanCiz(govde);
      if (sekme === "basvuru") return basvuruCiz(govde);
      return null;
    }));
}

async function akisCiz(govde) {
  const videolar = await uyeApi("GET", "/api/community/videos");
  if (!videolar.length) {
    govde.replaceChildren(h("p", { class: "bos" }, "Henüz onaylanmış video yok. İlk videoyu sen paylaş!"));
    return;
  }
  govde.replaceChildren(h("div", { class: "akis" }, videolar.map(videoKarti)));
}

function videoKarti(v) {
  const girisli = Boolean(uyeOturumu());
  let begenildi = Boolean(v.likedByMe);
  let begeni = v.likes || 0;
  const begenDugmesi = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme begen" });
  const begeniCiz = () => {
    begenDugmesi.replaceChildren(ikon(begenildi ? "kalp" : "kalpBos", 20), String(begeni));
    begenDugmesi.classList.toggle("aktif", begenildi);
    begenDugmesi.setAttribute("aria-pressed", String(begenildi));
    begenDugmesi.setAttribute("aria-label", `${begenildi ? "Beğeniyi geri al" : "Beğen"} (${begeni})`);
  };
  begeniCiz();
  begenDugmesi.addEventListener("click", async () => {
    if (!girisli) { window.location.hash = "#/giris"; return; }
    try {
      await uyeApi(begenildi ? "DELETE" : "POST", `/api/community/videos/${v.id}/like`);
      begenildi = !begenildi;
      begeni += begenildi ? 1 : -1;
      begeniCiz();
    } catch (hata) { bildir(hata.message); }
  });

  const yorumAlani = h("div", { class: "yorumlar", hidden: true });
  const yorumDugmesi = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, `Yorumlar (${v.comments || 0})`);
  yorumDugmesi.addEventListener("click", async () => {
    yorumAlani.hidden = !yorumAlani.hidden;
    if (!yorumAlani.hidden) await yorumlariCiz(v, yorumAlani, yorumDugmesi);
  });

  const bildirDugmesi = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, "Bildir");
  bildirDugmesi.addEventListener("click", async () => {
    if (!girisli) { window.location.hash = "#/giris"; return; }
    const neden = window.prompt("Bu videoyu neden bildiriyorsun? (3–500 karakter)");
    if (!neden) return;
    try {
      await uyeApi("POST", `/api/community/videos/${v.id}/reports`, { govde: { reason: neden.trim() } });
      bildir("Bildirimin admin incelemesine gönderildi.");
    } catch (hata) { bildir(hata.message); }
  });

  return h("article", { class: "kart video-kart" },
    h("video", { controls: true, preload: "metadata", playsinline: true, src: `/api/community/videos/${v.id}/content` }),
    h("div", { class: "video-govde" },
      h("p", { class: "etiket" }, [v.artist, v.concertName].filter(Boolean).join(" · ") || "Konser seçilmedi"),
      h("h3", {}, v.title),
      h("p", { class: "ikincil kucuk" }, [tarihYaz(v.uploadedAtUtc, true), boyutYaz(v.sizeBytes)].filter(Boolean).join(" · ")),
      h("div", { class: "dugme-satiri" }, begenDugmesi, yorumDugmesi, bildirDugmesi),
      yorumAlani));
}

async function yorumlariCiz(v, alan, sayacDugmesi) {
  alan.replaceChildren(h("p", { class: "yukleniyor" }, "Yorumlar yükleniyor…"));
  let yorumlar;
  try { yorumlar = await uyeApi("GET", `/api/community/videos/${v.id}/comments`); }
  catch (hata) { alan.replaceChildren(h("p", { class: "hata" }, hata.message)); return; }
  const liste = h("div", { class: "yorumlar" }, yorumlar.length
    ? yorumlar.map((y) => h("div", { class: "yorum" }, h("small", {}, `${y.author} · ${tarihYaz(y.createdAtUtc, true)}`), y.content))
    : h("p", { class: "ikincil kucuk" }, "Henüz yorum yok."));
  if (!uyeOturumu()) {
    alan.replaceChildren(liste, h("a", { href: "#/giris", class: "kucuk" }, "Yorum yazmak için giriş yap"));
    return;
  }
  const metin = h("textarea", { maxlength: "1000", required: true, placeholder: "Yorumunu yaz", "aria-label": "Yorum" });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit", class: "kucuk-dugme" }, "Gönder");
  const form = h("form", { novalidate: true }, metin, durum.el, h("div", { class: "dugme-satiri" }, gonder));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    const icerik = metin.value.trim();
    if (!icerik) { durum.hata("Yorum boş olamaz."); return; }
    await mesgul(gonder, "Gönderiliyor…", async () => {
      try {
        await uyeApi("POST", `/api/community/videos/${v.id}/comments`, { govde: { content: icerik } });
        v.comments = (v.comments || 0) + 1;
        sayacDugmesi.textContent = `Yorumlar (${v.comments})`;
        await yorumlariCiz(v, alan, sayacDugmesi);
      } catch (hata) { durum.hata(hata.message); }
    });
  });
  alan.replaceChildren(liste, form);
}

async function yuklemeCiz(govde) {
  const konserler = await api("GET", "/api/community/concerts");
  const baslik = h("input", { type: "text", minlength: "3", maxlength: "120", required: true, placeholder: "Örn. Bis şarkısında salon yıkıldı" });
  const aciklama = h("textarea", { maxlength: "500", placeholder: "Kısa açıklama (AI başlık önerisi için isteğe bağlı)" });
  const konser = h("select", {},
    h("option", { value: "" }, "Konser seçilmedi"),
    konserler.map((k) => h("option", { value: String(k.id) }, `${k.artist} · ${k.name} (${tarihYaz(k.konserTarihi)})`)));
  const dosya = h("input", { type: "file", accept: "video/mp4,video/quicktime,video/webm,.mp4,.mov,.webm", required: true });
  const onay = h("input", { type: "checkbox" });
  const oneriler = h("div", { class: "dugme-satiri" });
  const durum = durumSatiri();
  const oneriDugmesi = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, "AI başlık öner");
  const gonder = h("button", { type: "submit" }, "Videoyu yükle");

  oneriDugmesi.addEventListener("click", () => mesgul(oneriDugmesi, "Düşünüyor…", async () => {
    durum.temizle();
    try {
      const cevap = await uyeApi("POST", "/api/community/ai/video-titles", { govde: { title: baslik.value.trim(), description: aciklama.value.trim() } });
      oneriler.replaceChildren(...(cevap.suggestions || []).map((o) =>
        h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: () => { baslik.value = o.slice(0, 120); } }, o)));
      if (!oneriler.children.length) durum.hata("Şu anda öneri alınamadı.");
    } catch (hata) { durum.hata(hata.message); }
  }));

  const form = h("form", { novalidate: true },
    h("label", {}, "Başlık", baslik),
    h("label", {}, "Açıklama", aciklama),
    h("div", { class: "dugme-satiri" }, oneriDugmesi),
    oneriler,
    h("label", {}, "Konser", konser),
    h("label", {}, "Video dosyası (MP4, MOV veya WebM, en fazla 40 MB)", dosya),
    h("label", { class: "onay" }, onay, h("span", {}, "Videonun güvenlik ön incelemesi için sunucuda saklanmasını ve yapay zekâ hizmetine gönderilmesini kabul ediyorum. Video, admin onayından sonra yayımlanır.")),
    durum.el,
    h("div", { class: "dugme-satiri" }, gonder));

  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    durum.temizle();
    const secilen = dosya.files && dosya.files[0];
    if (baslik.value.trim().length < 3) { durum.hata("Başlık en az 3 karakter olmalı."); return; }
    if (!secilen) { durum.hata("Bir video dosyası seç."); return; }
    if (secilen.size > 40 * 1024 * 1024) { durum.hata("Video en fazla 40 MB olabilir."); return; }
    if (!/\.(mp4|mov|webm)$/i.test(secilen.name)) { durum.hata("Yalnız MP4, MOV veya WebM videoları kabul edilir."); return; }
    if (!onay.checked) { durum.hata("Devam etmek için inceleme onayını işaretle."); return; }
    const veri = new FormData();
    veri.append("title", baslik.value.trim());
    if (konser.value) veri.append("concertId", konser.value);
    veri.append("video", secilen, secilen.name);
    await mesgul(gonder, "Yükleniyor…", async () => {
      try {
        await uyeApi("POST", "/api/community/videos", { form: veri });
        form.reset();
        oneriler.replaceChildren();
        durum.basari("Video alındı. AI ön incelemesi ve admin onayından sonra akışta görünecek.");
      } catch (hata) { durum.hata(hata.message); }
    });
  });

  govde.replaceChildren(h("div", { class: "kart dar" }, h("h2", {}, "Video paylaş"), form));
}

async function asistanCiz(govde) {
  const gecmis = [];
  const sohbet = h("div", { class: "sohbet", "aria-live": "polite" },
    h("div", { class: "balon asistan" }, "Merhaba! Konserler, sanatçılar ve repertuvar hakkında sorabilirsin."));
  const mesaj = h("input", { type: "text", maxlength: "1000", placeholder: "Örn. Bu ay hangi konserler var?", "aria-label": "Mesaj" });
  const gonder = h("button", { type: "submit" }, "Sor");
  const form = h("form", { class: "dugme-satiri", novalidate: true }, mesaj, gonder);
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    const metin = mesaj.value.trim();
    if (!metin) return;
    sohbet.append(h("div", { class: "balon ben" }, metin));
    mesaj.value = "";
    sohbet.scrollTop = sohbet.scrollHeight;
    await mesgul(gonder, "…", async () => {
      try {
        const cevap = await uyeApi("POST", "/api/community/ai/chat", { govde: { message: metin, history: gecmis.slice(-8) } });
        gecmis.push({ role: "user", content: metin }, { role: "assistant", content: (cevap.reply || "").slice(0, 1000) });
        sohbet.append(h("div", { class: "balon asistan" }, cevap.reply || "Yanıt alınamadı."));
      } catch (hata) {
        sohbet.append(h("div", { class: "balon asistan" }, hata.message));
      }
      sohbet.scrollTop = sohbet.scrollHeight;
    });
  });
  govde.replaceChildren(h("div", { class: "kart dar" },
    h("h2", {}, "AI konser asistanı"),
    sohbet, form,
    h("p", { class: "ai-not" }, "Yanıtlar yapay zekâ tarafından uygulamadaki kayıtlara dayanarak üretilir; hata içerebilir.")));
}

function basvuruCiz(govde) {
  const ad = h("input", { type: "text", minlength: "2", maxlength: "120", required: true });
  const tur = h("input", { type: "text", maxlength: "80", placeholder: "Örn. Rock" });
  const mesaj = h("textarea", { maxlength: "2000", placeholder: "Kendinizi kısaca tanıtın" });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Başvuruyu gönder");
  const form = h("form", { novalidate: true },
    h("label", {}, "Sanatçı / grup adı", ad),
    h("label", {}, "Tür", tur),
    h("label", {}, "Açıklama", mesaj),
    durum.el,
    h("div", { class: "dugme-satiri" }, gonder));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    if (ad.value.trim().length < 2) { durum.hata("Sanatçı / grup adı en az 2 karakter olmalı."); return; }
    await mesgul(gonder, "Gönderiliyor…", async () => {
      try {
        await uyeApi("POST", "/api/group-requests", { govde: { name: ad.value.trim(), genre: tur.value.trim(), message: mesaj.value.trim() } });
        form.reset();
        durum.basari("Başvurun alındı. Admin onaylarsa bu hesapla sanatçı paneline girebilirsin.");
      } catch (hata) { durum.hata(hata.message); }
    });
  });
  govde.replaceChildren(h("div", { class: "kart dar" },
    h("h2", {}, "Sanatçı / grup başvurusu"),
    h("p", { class: "ikincil" }, "Onaylanırsa bu hesabın sanatçı hesabına dönüşür; aynı e-posta ve şifreyle sanatçı paneline girersin."),
    form));
}

export function uyeGirisSayfasi() {
  if (uyeOturumu()) { window.location.hash = "#/topluluk"; return; }
  let kayitModu = false;
  const baslik = h("h1", {}, "Giriş yap");
  const eposta = h("input", { type: "email", autocomplete: "email", required: true, maxlength: "254" });
  const sifre = h("input", { type: "password", autocomplete: "current-password", required: true, maxlength: "128" });
  const sifreTekrar = h("input", { type: "password", autocomplete: "new-password", maxlength: "128" });
  const tekrarAlani = h("label", { hidden: true }, "Şifre tekrar", sifreTekrar);
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Giriş yap");
  const degistir = h("button", { type: "button", class: "ikincil-dugme" }, "Hesabın yok mu? Üye ol");
  degistir.addEventListener("click", () => {
    kayitModu = !kayitModu;
    baslik.textContent = kayitModu ? "Üye ol" : "Giriş yap";
    gonder.textContent = kayitModu ? "Hesap oluştur" : "Giriş yap";
    degistir.textContent = kayitModu ? "Zaten üye misin? Giriş yap" : "Hesabın yok mu? Üye ol";
    tekrarAlani.hidden = !kayitModu;
    sifre.autocomplete = kayitModu ? "new-password" : "current-password";
    durum.temizle();
  });
  const form = h("form", { novalidate: true },
    h("label", {}, "E-posta", eposta),
    h("label", {}, "Şifre", sifre),
    tekrarAlani,
    durum.el,
    h("div", { class: "dugme-satiri" }, gonder, degistir));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    durum.temizle();
    const e = eposta.value.trim();
    if (!e || !eposta.checkValidity()) { durum.hata("Geçerli bir e-posta adresi yaz."); return; }
    if (kayitModu && (sifre.value.length < 10 || sifre.value.length > 128)) { durum.hata("Şifre 10–128 karakter arasında olmalı."); return; }
    if (kayitModu && sifre.value !== sifreTekrar.value) { durum.hata("Şifreler eşleşmiyor."); return; }
    if (!sifre.value) { durum.hata("Şifreni yaz."); return; }
    await mesgul(gonder, "Bekle…", async () => {
      try {
        const cevap = await api("POST", kayitModu ? "/api/members/register" : "/api/members/login", { govde: { email: e, password: sifre.value } });
        oturum.kaydet(ROL, cevap.accessToken, cevap.expiresInSeconds, { eposta: (cevap.email || e).toLocaleLowerCase("tr-TR") });
        sifre.value = "";
        sifreTekrar.value = "";
        bildir(kayitModu ? "Hoş geldin! Hesabın oluşturuldu." : "Giriş yapıldı.");
        window.location.hash = "#/topluluk";
      } catch (hata) {
        durum.hata(hata.durum === 401 ? "E-posta veya şifre hatalı. Art arda hatalı denemelerde hesap 15 dakika kilitlenir." : hata.message);
      }
    });
  });
  sayfayaYaz(h("div", { class: "kart dar" },
    h("p", { class: "etiket" }, "Topluluk hesabı"), baslik,
    h("p", { class: "ikincil" }, "Video paylaşmak, beğenmek, yorum yapmak ve AI asistanı kullanmak için hesabınla giriş yap. Oy vermek için hesap gerekmez; bilet seri numaran yeterli."),
    form));
}

