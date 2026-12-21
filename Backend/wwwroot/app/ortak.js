// Ortak yardımcılar: DOM üretimi (metin her zaman textContent ile yazılır), API çağrıları, oturumlar ve biçimlendirme.

/** Metni her zaman textContent ile yazan küçük element üreticisi. */
export function h(etiket, ozellikler, ...cocuklar) {
  const el = document.createElement(etiket);
  for (const [ad, deger] of Object.entries(ozellikler || {})) {
    if (deger === undefined || deger === null || deger === false) continue;
    if (ad === "class") el.className = deger;
    // CSP satır içi style niteliğine izin vermez; CSSOM üzerinden atama izinlidir.
    else if (ad === "stil") Object.assign(el.style, deger);
    else if (ad.startsWith("on") && typeof deger === "function") el.addEventListener(ad.slice(2), deger);
    else if (ad === "hidden" || ad === "disabled" || ad === "checked" || ad === "required" || ad === "selected" || ad === "controls" || ad === "multiple") el[ad] = Boolean(deger);
    else if (ad === "value") el.value = deger;
    else el.setAttribute(ad, deger === true ? "" : String(deger));
  }
  ekle(el, cocuklar);
  return el;
}

function ekle(el, cocuklar) {
  for (const cocuk of cocuklar) {
    if (cocuk === null || cocuk === undefined || cocuk === false) continue;
    if (Array.isArray(cocuk)) ekle(el, cocuk);
    else if (cocuk instanceof Node) el.append(cocuk);
    else el.append(document.createTextNode(String(cocuk)));
  }
}

/** Telefon görünümünde tablo hücreleri kart satırına dönüşür; her hücreye sütun başlığını etiket olarak yazar. */
export function tablolariEtiketle(kok) {
  for (const tablo of kok.querySelectorAll("table")) {
    const basliklar = Array.from(tablo.querySelectorAll("thead th")).map((th) => th.textContent.trim());
    for (const satir of tablo.querySelectorAll("tbody tr")) {
      Array.from(satir.children).forEach((td, i) => { if (!td.hasAttribute("data-etiket")) td.setAttribute("data-etiket", basliklar[i] || ""); });
    }
  }
}

export function sayfayaYaz(...icerik) {
  const sayfa = document.getElementById("sayfa");
  sayfa.replaceChildren(...icerik.flat().filter(Boolean));
  sayfa.focus({ preventScroll: true });
}

let bildirimZamanlayici = null;
export function bildir(mesaj) {
  const kutu = document.getElementById("bildirim");
  kutu.textContent = mesaj;
  kutu.hidden = false;
  clearTimeout(bildirimZamanlayici);
  bildirimZamanlayici = setTimeout(() => { kutu.hidden = true; }, 4000);
}

/** Bir API hatasını kullanıcıya gösterilecek Türkçe mesaja çevirir. */
export class ApiHatasi extends Error {
  constructor(mesaj, durum) {
    super(mesaj);
    this.durum = durum;
  }
}

export async function api(yontem, adres, { govde, belirtec, form } = {}) {
  const basliklar = {};
  if (belirtec) basliklar.Authorization = `Bearer ${belirtec}`;
  let icerik;
  if (form) icerik = form;
  else if (govde !== undefined) {
    basliklar["Content-Type"] = "application/json";
    icerik = JSON.stringify(govde);
  }
  let yanit;
  try {
    yanit = await fetch(adres, { method: yontem, headers: basliklar, body: icerik, cache: "no-store" });
  } catch {
    throw new ApiHatasi("Sunucuya ulaşılamadı. İnternet bağlantını kontrol edip tekrar dene.", 0);
  }
  let veri = null;
  if (yanit.status !== 204) {
    try { veri = await yanit.json(); } catch { veri = null; }
  }
  if (yanit.ok) return veri;
  const sunucuMesaji = veri && typeof veri.message === "string" ? veri.message : null;
  if (yanit.status === 429) throw new ApiHatasi("Çok fazla deneme yapıldı. Biraz bekleyip tekrar dene.", 429);
  if (yanit.status === 401) throw new ApiHatasi(sunucuMesaji || "Oturum bulunamadı veya süresi doldu. Yeniden giriş yap.", 401);
  if (yanit.status === 403) throw new ApiHatasi(sunucuMesaji || "Bu işlem için yetkin yok.", 403);
  if (yanit.status === 413) throw new ApiHatasi("Dosya çok büyük.", 413);
  throw new ApiHatasi(sunucuMesaji || "İşlem tamamlanamadı. Tekrar dene.", yanit.status);
}

/**
 * Oturum belirteçleri yalnız bu sekmede (sessionStorage) tutulur; sekme kapanınca silinir.
 * Bilet seri numaraları hiçbir yerde saklanmaz.
 */
export const oturum = {
  al(rol) {
    try {
      const ham = sessionStorage.getItem(`cb-oturum-${rol}`);
      if (!ham) return null;
      const veri = JSON.parse(ham);
      if (!veri || !veri.belirtec || Date.now() >= veri.bitis) {
        sessionStorage.removeItem(`cb-oturum-${rol}`);
        return null;
      }
      return veri;
    } catch {
      return null;
    }
  },
  kaydet(rol, belirtec, saniye, bilgi) {
    const veri = { belirtec, bitis: Date.now() + (saniye || 1800) * 1000, ...bilgi };
    sessionStorage.setItem(`cb-oturum-${rol}`, JSON.stringify(veri));
    return veri;
  },
  guncelle(rol, alanlar) {
    const mevcut = this.al(rol);
    if (mevcut) sessionStorage.setItem(`cb-oturum-${rol}`, JSON.stringify({ ...mevcut, ...alanlar }));
  },
  sil(rol) { sessionStorage.removeItem(`cb-oturum-${rol}`); }
};

export function tarihParcala(deger) {
  const tarih = new Date(deger);
  if (Number.isNaN(tarih.getTime())) return null;
  return {
    gun: tarih.toLocaleDateString("tr-TR", { day: "numeric" }),
    ay: tarih.toLocaleDateString("tr-TR", { month: "short" }),
    uzun: tarih.toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric", weekday: "long" })
  };
}

export function tarihYaz(deger, saatli = false) {
  const tarih = new Date(deger);
  if (Number.isNaN(tarih.getTime())) return "";
  return saatli
    ? tarih.toLocaleString("tr-TR", { day: "numeric", month: "long", year: "numeric", hour: "2-digit", minute: "2-digit" })
    : tarih.toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" });
}

/** "3 gün kaldı", "Bugün", "Geçti" gibi geri sayım rozeti metni. */
export function geriSayim(deger) {
  const tarih = new Date(deger);
  if (Number.isNaN(tarih.getTime())) return "";
  const bugun = new Date();
  bugun.setHours(0, 0, 0, 0);
  const gun = new Date(tarih);
  gun.setHours(0, 0, 0, 0);
  const fark = Math.round((gun - bugun) / 86400000);
  if (fark === 0) return "Bugün";
  if (fark === 1) return "Yarın";
  if (fark > 1) return `${fark} gün kaldı`;
  return "Geçti";
}

export function sureYaz(saniye) {
  if (!saniye) return "";
  return `${Math.floor(saniye / 60)}:${String(saniye % 60).padStart(2, "0")}`;
}

export function boyutYaz(bayt) {
  if (!bayt) return "";
  return bayt >= 1048576 ? `${(bayt / 1048576).toFixed(1)} MB` : `${Math.max(1, Math.round(bayt / 1024))} KB`;
}

/** Bir düğmeyi işlem sürerken kilitler ve metnini değiştirir. */
export async function mesgul(dugme, metin, is) {
  const eski = dugme.textContent;
  dugme.disabled = true;
  dugme.textContent = metin;
  try {
    return await is();
  } finally {
    dugme.disabled = false;
    dugme.textContent = eski;
  }
}

/** Form içinde gösterilen hata / başarı satırı. */
export function durumSatiri() {
  const p = h("p", { class: "hata", role: "alert", hidden: true });
  return {
    el: p,
    hata(mesaj) { p.className = "hata"; p.textContent = mesaj; p.hidden = !mesaj; },
    basari(mesaj) { p.className = "basarili"; p.textContent = mesaj; p.hidden = !mesaj; },
    temizle() { p.textContent = ""; p.hidden = true; }
  };
}

export function bolum(baslik, sagIcerik, ...icerik) {
  return h("section", { class: "bolum" },
    h("div", { class: "bolum-baslik" }, h("h2", {}, baslik), sagIcerik || null),
    ...icerik);
}

export function sekmeler(tanimlar, baslangic, ciz) {
  const kap = h("div");
  const govde = h("div");
  const dugmeler = tanimlar.map(([anahtar, ad]) => h("button", {
    type: "button",
    onclick: () => sec(anahtar)
  }, ad));
  function sec(anahtar) {
    tanimlar.forEach(([a], i) => dugmeler[i].classList.toggle("aktif", a === anahtar));
    govde.replaceChildren(h("p", { class: "yukleniyor" }, "Yükleniyor…"));
    Promise.resolve(ciz(anahtar, govde)).catch((hata) => {
      govde.replaceChildren(h("p", { class: "hata" }, hata.message || "Yüklenemedi."));
    });
  }
  kap.append(h("div", { class: "sekmeler", role: "tablist" }, dugmeler), govde);
  sec(baslangic);
  return kap;
}

/** Tüm tarayıcılarda aynı görünen SVG simgeler (iOS / Android bazı karakterleri renkli emojiye çevirir). */
const SIMGELER = {
  "nota": "M12 3v10.55A4 4 0 1 0 14 17V7h4V3h-6z",
  "oynat": "M8 5v14l11-7z",
  "yildiz": "M12 17.27 18.18 21l-1.64-7.03L22 9.24l-7.19-.61L12 2 9.19 8.63 2 9.24l5.46 4.73L5.82 21z",
  "disli": "M19.14 12.94c.04-.3.06-.61.06-.94 0-.32-.02-.64-.07-.94l2.03-1.58a.49.49 0 0 0 .12-.61l-1.92-3.32a.49.49 0 0 0-.59-.22l-2.39.96c-.5-.38-1.03-.7-1.62-.94l-.36-2.54a.48.48 0 0 0-.48-.41h-3.84c-.24 0-.43.17-.47.41l-.36 2.54c-.59.24-1.13.57-1.62.94l-2.39-.96a.48.48 0 0 0-.59.22L2.74 8.87c-.12.21-.08.47.12.61l2.03 1.58c-.05.3-.09.63-.09.94s.02.64.07.94l-2.03 1.58a.49.49 0 0 0-.12.61l1.92 3.32c.12.22.37.29.59.22l2.39-.96c.5.38 1.03.7 1.62.94l.36 2.54c.05.24.24.41.48.41h3.84c.24 0 .44-.17.47-.41l.36-2.54c.59-.24 1.13-.56 1.62-.94l2.39.96c.22.08.47 0 .59-.22l1.92-3.32c.12-.22.07-.47-.12-.61l-2.01-1.58zM12 15.6c-1.98 0-3.6-1.62-3.6-3.6s1.62-3.6 3.6-3.6 3.6 1.62 3.6 3.6-1.62 3.6-3.6 3.6z",
  "ay": "M12 3a9 9 0 1 0 9 9c0-.46-.04-.92-.1-1.36a5.39 5.39 0 0 1-4.4 2.26 5.4 5.4 0 0 1-3.14-9.8c-.44-.06-.9-.1-1.36-.1z",
  "gunes": "M12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10zM11 1h2v3h-2zm0 19h2v3h-2zM1 11h3v2H1zm19 0h3v2h-3zM4.22 5.64l1.42-1.42 2.12 2.12-1.42 1.42zm12.02 12.02 1.42-1.42 2.12 2.12-1.42 1.42zM4.22 18.36l2.12-2.12 1.42 1.42-2.12 2.12zM16.24 6.34l2.12-2.12 1.42 1.42-2.12 2.12z",
  "kalp": "M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54L12 21.35z",
  "kalpBos": "M16.5 3c-1.74 0-3.41.81-4.5 2.09C10.91 3.81 9.24 3 7.5 3 4.42 3 2 5.42 2 8.5c0 3.78 3.4 6.86 8.55 11.54L12 21.35l1.45-1.32C18.6 15.36 22 12.28 22 8.5 22 5.42 19.58 3 16.5 3zm-4.4 15.55-.1.1-.1-.1C7.14 14.24 4 11.39 4 8.5 4 6.5 5.5 5 7.5 5c1.54 0 3.04.99 3.57 2.36h1.87C13.46 5.99 14.96 5 16.5 5c2 0 3.5 1.5 3.5 3.5 0 2.89-3.14 5.74-7.9 10.05z"
};

export function ikon(ad, boyut = 24) {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("width", String(boyut));
  svg.setAttribute("height", String(boyut));
  svg.setAttribute("aria-hidden", "true");
  svg.setAttribute("focusable", "false");
  svg.setAttribute("class", "ikon");
  const yol = document.createElementNS(ns, "path");
  yol.setAttribute("d", SIMGELER[ad] || "");
  yol.setAttribute("fill", "currentColor");
  svg.append(yol);
  return svg;
}
