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
