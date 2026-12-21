// Çal Bakalım web uygulaması: masaüstü uygulamasının yanında, aynı API'yi kullanan tarayıcı sürümü.
import { h, ikon, api, sayfayaYaz, tablolariEtiketle, bolum, tarihParcala, tarihYaz, geriSayim } from "./ortak.js";
import { toplulukSayfasi, uyeGirisSayfasi } from "./topluluk.js";
import { sanatciSayfasi } from "./sanatci.js";
import { adminSayfasi } from "./admin.js";

const MASAUSTU_INDIRME_ADRESI = "https://github.com/AliKilic7/KonserSetlist/releases/latest";

// ---- Tema (açık / koyu) ----
function temaUygula(tema) {
  document.documentElement.dataset.tema = tema;
  const dugme = document.getElementById("tema-dugmesi");
  dugme.replaceChildren(ikon(tema === "koyu" ? "gunes" : "ay", 20));
  dugme.setAttribute("aria-label", tema === "koyu" ? "Açık temaya geç" : "Koyu temaya geç");
}
function kayitliTema() {
  try {
    const t = localStorage.getItem("cb-tema");
    if (t === "acik" || t === "koyu") return t;
  } catch { /* tarayıcı depolamayı kapatmış olabilir */ }
  return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches ? "koyu" : "acik";
}
temaUygula(kayitliTema());
document.getElementById("tema-dugmesi").addEventListener("click", () => {
  const yeni = document.documentElement.dataset.tema === "koyu" ? "acik" : "koyu";
  temaUygula(yeni);
  try { localStorage.setItem("cb-tema", yeni); } catch { /* yok say */ }
});

// ---- Sayfalar ----
async function anaSayfa() {
  const konserListesi = h("div", { class: "izgara" }, h("p", { class: "yukleniyor" }, "Konserler yükleniyor…"));
  const gecmisListesi = h("div");
  sayfayaYaz(
    h("section", { class: "kahraman" },
      h("div", {},
        h("p", { class: "etiket" }, "Seyirci oylamalı konserler"),
        h("h1", {}, "Setliste sen karar ver"),
        h("p", { class: "ikincil" }, "Biletinle konserde hangi şarkıların çalınacağına oy ver, konser videolarını paylaş, sanatçılar setlistini canlı oylara göre kursun. İster buradan, ister masaüstü uygulamasından kullan."),
        h("div", { class: "dugme-satiri" },
          h("button", { type: "button", class: "dugme", onclick: konserlereKaydir }, "Oy vereceğim konseri seç"),
          h("a", { class: "dugme ikincil-dugme", href: "#/indir" }, "Masaüstü uygulamasını indir"))),
      h("div", { class: "kahraman-yan" },
        secenek("nota", "Seyirci", "Bilet seri numaranla oy ver", "#/", konserlereKaydir),
        secenek("oynat", "Topluluk", "Konser videolarını izle ve paylaş", "#/topluluk"),
        secenek("yildiz", "Sanatçı", "Canlı oy sıralaması ve AI önerileri", "#/sanatci"))),
    h("div", { id: "konserler" }, bolum("Yaklaşan konserler", null, konserListesi)),
    bolum("Geçmiş konserler", null, gecmisListesi)
  );

  let konserler;
  try {
    konserler = await api("GET", "/api/community/concerts");
  } catch (hata) {
    konserListesi.replaceChildren(h("p", { class: "hata" }, hata.message));
    return;
  }
  const bugun = new Date();
  bugun.setHours(0, 0, 0, 0);
  const yaklasan = konserler.filter((k) => new Date(k.konserTarihi) >= bugun)
    .sort((a, b) => new Date(a.konserTarihi) - new Date(b.konserTarihi));
  const gecmis = konserler.filter((k) => new Date(k.konserTarihi) < bugun);

  const ILK_GOSTERIM = 12; // 1, 2, 3 ve 4 sütunlu ızgarada boş hücre bırakmaz
  konserListesi.replaceChildren(...(yaklasan.length ? yaklasan.slice(0, ILK_GOSTERIM).map(konserKarti) : [h("p", { class: "bos" }, "Şu anda yaklaşan konser yok.")]));
  if (yaklasan.length > ILK_GOSTERIM) {
    const tumu = h("button", { type: "button", class: "ikincil-dugme" }, `Tüm konserleri göster (${yaklasan.length})`);
    tumu.addEventListener("click", () => {
      konserListesi.append(...yaklasan.slice(ILK_GOSTERIM).map(konserKarti));
      tumu.remove();
    });
    konserListesi.after(h("div", { class: "dugme-satiri bolum-alt" }, tumu));
  }
  gecmisListesi.replaceChildren(gecmis.length
    ? h("div", { class: "tablo-sarici kart" }, h("table", {},
        h("thead", {}, h("tr", {}, h("th", {}, "Tarih"), h("th", {}, "Sanatçı"), h("th", {}, "Konser"), h("th", {}, "Mekan"))),
        h("tbody", {}, gecmis.slice(0, 20).map((k) => h("tr", {},
          h("td", {}, tarihYaz(k.konserTarihi)), h("td", {}, k.artist), h("td", {}, k.name), h("td", {}, k.venue || ""))))))
    : h("p", { class: "bos" }, "Henüz geçmiş konser yok."));
}

function konserlereKaydir(olay) {
  if (olay) olay.preventDefault();
  const hedef = document.getElementById("konserler");
  if (hedef) hedef.scrollIntoView({ behavior: "smooth" });
}

function secenek(simge, baslik, aciklama, adres, tikla) {
  return h("a", { class: "secenek", href: adres, onclick: tikla },
    h("span", { class: "secenek-ikon", "aria-hidden": "true" }, ikon(simge)),
    h("span", {}, h("strong", {}, baslik), h("span", { class: "ikincil kucuk" }, aciklama)));
}

function konserKarti(k) {
  const t = tarihParcala(k.konserTarihi);
  return h("article", { class: "kart konser-kart" },
    h("div", { class: "konser-ust" },
      h("div", { class: "tarih-kutu" }, h("span", { class: "gun" }, t ? t.gun : ""), h("span", { class: "ay" }, t ? t.ay : "")),
      h("span", { class: "rozet" }, geriSayim(k.konserTarihi))),
    h("p", { class: "etiket" }, k.artist || ""),
    h("h3", {}, k.name),
    h("p", { class: "ikincil kucuk" }, [k.venue, t ? t.uzun : ""].filter(Boolean).join(" · ")),
    h("p", { class: "kucuk" }, `Setlist: en fazla ${k.maxSongs} şarkı`),
    h("div", { class: "dugme-satiri" },
      k.votingOpen
        ? h("a", { class: "dugme", href: `/oy/?konser=${encodeURIComponent(k.id)}` }, "Oy ver")
        : h("span", { class: "rozet notr" }, "Oylama şu an kapalı")));
}

function indirSayfasi() {
  sayfayaYaz(
    h("p", { class: "etiket" }, "İki yol, aynı hesap"),
    h("h1", {}, "Çal Bakalım'ı nasıl kullanmak istersin?"),
    h("p", { class: "ikincil" }, "Web sürümü ve masaüstü uygulaması aynı sunucuya ve aynı verilere bağlanır. Birinde yaptığın oy, yüklediğin video veya sanatçı paneli işlemi diğerinde de görünür."),
    h("div", { class: "iki-sutun bolum" },
      h("article", { class: "kart" },
        h("p", { class: "etiket" }, "Web"),
        h("h2", {}, "Tarayıcıdan kullan"),
        h("p", {}, "Kurulum gerekmez. Telefonda ve bilgisayarda çalışır. Oy verme, topluluk videoları, sanatçı ve admin panelleri burada."),
        h("a", { class: "dugme", href: "#/" }, "Web'de devam et")),
      h("article", { class: "kart" },
        h("p", { class: "etiket" }, "Windows"),
        h("h2", {}, "Masaüstü uygulamasını indir"),
        h("p", {}, "Windows için tam uygulama: setlist kesinleştirme, PDF / Excel dışa aktarma, repertuvar düzenleme ve bilet üretimi masaüstünde. Zip dosyasını indir, klasöre çıkar, \"Çal Bakalım\" kısayoluna çift tıkla."),
        h("a", { class: "dugme", href: MASAUSTU_INDIRME_ADRESI, rel: "noopener noreferrer", target: "_blank" }, "Windows sürümünü indir"),
        h("p", { class: "ikincil kucuk" }, "İndirme sayfası GitHub'da açılır. Windows 10 veya 11 gerekir.")))
  );
}

function bulunamadi() {
  sayfayaYaz(h("div", { class: "kart dar" },
    h("h1", {}, "Sayfa bulunamadı"),
    h("p", { class: "ikincil" }, "Aradığın sayfa yok ya da taşınmış."),
    h("a", { class: "dugme", href: "#/" }, "Ana sayfaya dön")));
}

const rotalar = {
  "": ["ana", anaSayfa],
  "indir": ["", indirSayfasi],
  "topluluk": ["topluluk", toplulukSayfasi],
  "giris": ["topluluk", uyeGirisSayfasi],
  "sanatci": ["sanatci", sanatciSayfasi],
  "admin": ["admin", adminSayfasi]
};

function yonlendir() {
  const hash = window.location.hash.startsWith("#/") ? window.location.hash : "#/";
  const yol = hash.replace(/^#\/?/, "").split(/[/?]/)[0];
  const [menu, ciz] = rotalar[yol] || ["", bulunamadi];
  document.querySelectorAll("[data-rota]").forEach((a) => a.classList.toggle("aktif", a.dataset.rota === menu));
  window.scrollTo(0, 0);
  Promise.resolve(ciz()).catch((hata) => {
    sayfayaYaz(h("div", { class: "kart dar" }, h("h1", {}, "Bir sorun oluştu"), h("p", { class: "hata" }, hata.message || "Sayfa yüklenemedi.")));
  });
}

// Tablolar sekmeler ve yenilemelerle sonradan eklendiği için sayfa değiştikçe etiketlenir.
const sayfaKoku = document.getElementById("sayfa");
new MutationObserver(() => tablolariEtiketle(sayfaKoku)).observe(sayfaKoku, { childList: true, subtree: true });

window.addEventListener("hashchange", yonlendir);
yonlendir();
