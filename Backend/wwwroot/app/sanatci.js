// Sanatçı paneli (web): giriş, ilk şifre değişimi, konserler, canlı oy sıralaması ve AI önerileri.
// Setlist kesinleştirme, dışa aktarma ve repertuvar düzenleme masaüstü uygulamasında kalır.
import { h, api, sayfayaYaz, bildir, oturum, tarihYaz, geriSayim, sureYaz, mesgul, durumSatiri, bolum } from "./ortak.js";

const ROL = "sanatci";

async function sanatciApi(yontem, adres, secenekler = {}) {
  const o = oturum.al(ROL);
  try {
    return await api(yontem, adres, { ...secenekler, belirtec: o ? o.belirtec : undefined });
  } catch (hata) {
    if (hata.durum === 401) { oturum.sil(ROL); sanatciSayfasi(); }
    throw hata;
  }
}

export function sanatciSayfasi() {
  const o = oturum.al(ROL);
  if (!o) return girisCiz();
  if (o.sifreDegismeli) return sifreDegistirCiz(o);
  return panelCiz(o);
}

function girisCiz() {
  const eposta = h("input", { type: "email", autocomplete: "username", required: true, maxlength: "254" });
  const sifre = h("input", { type: "password", autocomplete: "current-password", required: true, maxlength: "128" });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Panele gir");
  const form = h("form", { novalidate: true },
    h("label", {}, "Grup e-postası", eposta),
    h("label", {}, "Şifre", sifre),
    durum.el,
    h("div", { class: "dugme-satiri" }, gonder));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    if (!eposta.value.trim() || !sifre.value) { durum.hata("E-posta ve şifre zorunlu."); return; }
    await mesgul(gonder, "Bekle…", async () => {
      try {
        const c = await api("POST", "/api/artists/login-by-email", { govde: { email: eposta.value.trim(), password: sifre.value } });
        oturum.kaydet(ROL, c.accessToken, c.expiresInSeconds, { ad: c.artistName, sifreDegismeli: c.mustChangePassword });
        sifre.value = "";
        sanatciSayfasi();
      } catch (hata) {
        durum.hata(hata.durum === 401 ? "E-posta veya şifre hatalı. Art arda hatalı denemelerde hesap 15 dakika kilitlenir." : hata.message);
      }
    });
  });
  sayfayaYaz(h("div", { class: "kart dar" },
    h("p", { class: "etiket" }, "Sanatçı paneli"),
    h("h1", {}, "Sahneye hazırlan"),
    h("p", { class: "ikincil" }, "Grup hesabının e-posta adresi ve şifresiyle gir. Admin tarafından açılan hesaplarda ilk girişte şifre değiştirmen istenir."),
    form));
}

function sifreDegistirCiz(o) {
  const mevcut = h("input", { type: "password", autocomplete: "current-password", required: true });
  const yeni = h("input", { type: "password", autocomplete: "new-password", required: true });
  const tekrar = h("input", { type: "password", autocomplete: "new-password", required: true });
  const durum = durumSatiri();
  const gonder = h("button", { type: "submit" }, "Şifreyi değiştir");
  const form = h("form", { novalidate: true },
    h("label", {}, "Geçici / mevcut şifre", mevcut),
    h("label", {}, "Yeni şifre", yeni),
    h("label", {}, "Yeni şifre tekrar", tekrar),
    durum.el,
    h("div", { class: "dugme-satiri" }, gonder, h("button", { type: "button", class: "ikincil-dugme", onclick: cikis }, "Vazgeç")));
  form.addEventListener("submit", async (olay) => {
    olay.preventDefault();
    if (yeni.value !== tekrar.value) { durum.hata("Yeni şifreler eşleşmiyor."); return; }
    await mesgul(gonder, "Kaydediliyor…", async () => {
      try {
        await sanatciApi("POST", "/api/artist/password", { govde: { currentPassword: mevcut.value, newPassword: yeni.value, confirmPassword: tekrar.value } });
        oturum.guncelle(ROL, { sifreDegismeli: false });
        bildir("Şifren değiştirildi.");
        sanatciSayfasi();
      } catch (hata) { durum.hata(hata.message); }
    });
  });
  sayfayaYaz(h("div", { class: "kart dar" },
    h("p", { class: "etiket" }, o.ad || "Sanatçı"),
    h("h1", {}, "Önce şifreni değiştir"),
    h("p", { class: "ikincil" }, "Güvenliğin için geçici şifreyi kendi şifrenle değiştirmen gerekiyor."),
    form));
}

async function cikis() {
  const o = oturum.al(ROL);
  oturum.sil(ROL);
  if (o) { try { await api("POST", "/api/artist/logout", { belirtec: o.belirtec }); } catch { /* yok say */ } }
  sanatciSayfasi();
}

async function panelCiz(o) {
  const konserAlani = h("div", {}, h("p", { class: "yukleniyor" }, "Konserler yükleniyor…"));
  const detayAlani = h("div");
  const coverAlani = h("div");
  const coverDugmesi = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme" }, "AI cover önerisi al");
  coverDugmesi.addEventListener("click", () => mesgul(coverDugmesi, "Düşünüyor…", async () => {
    try {
      const c = await sanatciApi("POST", "/api/artist/ai/cover-suggestions");
      coverAlani.replaceChildren(h("pre", { class: "ai-cevap" }, c.suggestions || "Öneri alınamadı."),
        h("p", { class: "ai-not" }, "AI önerisi yalnız fikir verir; repertuvara eklemek senin kararın."));
    } catch (hata) { coverAlani.replaceChildren(h("p", { class: "hata" }, hata.message)); }
  }));

  sayfayaYaz(
    h("div", { class: "bolum-baslik" },
      h("div", {}, h("p", { class: "etiket" }, "Sanatçı paneli"), h("h1", {}, o.ad || "Panel")),
      h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: cikis }, "Çıkış")),
    konserAlani,
    detayAlani,
    bolum("Repertuvar fikirleri", coverDugmesi, coverAlani,
      h("p", { class: "ikincil kucuk" }, "Setlisti kesinleştirme, PDF / Excel dışa aktarma ve repertuvar düzenleme şimdilik masaüstü uygulamasında.")));

  let pano;
  try { pano = await sanatciApi("GET", "/api/artist/dashboard"); }
  catch (hata) { konserAlani.replaceChildren(h("p", { class: "hata" }, hata.message)); return; }
  const konserler = pano.concerts || [];
  if (!konserler.length) {
    konserAlani.replaceChildren(h("p", { class: "bos" }, "Henüz konserin yok. Konserleri admin oluşturur."));
    return;
  }
  const satirlar = [];
  const tablo = h("table", {},
    h("thead", {}, h("tr", {}, h("th", {}, "Konser"), h("th", {}, "Tarih"), h("th", { class: "sayi tel-gizle" }, "Bilet"), h("th", { class: "sayi tel-gizle" }, "Oy kullanan"), h("th", { class: "sayi" }, "Oy"), h("th", {}, ""))),
    h("tbody", {}, konserler.map((k) => {
      const satir = h("tr", {},
        h("td", {}, h("strong", {}, k.konserAdi), h("div", { class: "ikincil kucuk" }, k.mekan)),
        h("td", {}, tarihYaz(k.konserTarihi), " ", h("span", { class: "rozet" }, geriSayim(k.konserTarihi))),
        h("td", { class: "sayi tel-gizle" }, k.biletSayisi),
        h("td", { class: "sayi tel-gizle" }, k.oyKullananBilet),
        h("td", { class: "sayi" }, k.oySayisi),
        h("td", {}, h("button", { type: "button", class: "kucuk-dugme", onclick: () => sec(k.id, satir) }, "Oyları gör")));
      satirlar.push(satir);
      return satir;
    })));
  konserAlani.replaceChildren(bolum("Konserlerin", null, h("div", { class: "kart tablo-sarici" }, tablo)));

  function sec(id, satir) {
    satirlar.forEach((s) => s.classList.toggle("secili-satir", s === satir));
    siralamaCiz(id, detayAlani);
  }
  const yaklasan = konserler.find((k) => new Date(k.konserTarihi) >= new Date(new Date().toDateString())) || konserler[konserler.length - 1];
  sec(yaklasan.id, satirlar[konserler.indexOf(yaklasan)]);
}

async function siralamaCiz(konserId, alan) {
  alan.replaceChildren(h("p", { class: "yukleniyor" }, "Oy sıralaması yükleniyor…"));
  let s;
  try { s = await sanatciApi("GET", `/api/artist/concerts/${konserId}/ranking`); }
  catch (hata) { alan.replaceChildren(h("p", { class: "hata" }, hata.message)); return; }
  const enCok = Math.max(1, ...s.songs.map((x) => x.votes));
  const setlistSarkilari = s.setlist.map((id) => s.songs.find((x) => x.id === id)).filter(Boolean);
  const toplamSure = setlistSarkilari.reduce((t, x) => t + (x.sureSaniye || 0), 0);

  const aiAlani = h("div");
  const aiDugmesi = h("button", { type: "button", class: "kucuk-dugme", disabled: setlistSarkilari.length === 0 }, "AI sahne sırası öner");
  aiDugmesi.addEventListener("click", () => mesgul(aiDugmesi, "Düşünüyor…", async () => {
    try {
      const c = await sanatciApi("POST", "/api/artist/ai/setlist-order", { govde: { concertId: s.id, selectedSongIds: s.setlist.slice(0, s.maxSetlistSarkiSayisi) } });
      aiAlani.replaceChildren(h("pre", { class: "ai-cevap" }, c.advice || "Öneri alınamadı."),
        h("p", { class: "ai-not" }, "Bu yalnız bir öneridir; setlistin değişmez. Son karar senin."));
    } catch (hata) { aiAlani.replaceChildren(h("p", { class: "hata" }, hata.message)); }
  }));
  const yenile = h("button", { type: "button", class: "ikincil-dugme kucuk-dugme", onclick: () => siralamaCiz(konserId, alan) }, "Yenile");

  alan.replaceChildren(bolum(`${s.konserAdi} · canlı oylar`, h("div", { class: "dugme-satiri" }, yenile, aiDugmesi),
    h("div", { class: "dugme-satiri" },
      h("span", { class: "rozet notr" }, s.votingStatus),
      s.finalized ? h("span", { class: "rozet yesil" }, "Setlist kesinleşti") : h("span", { class: "rozet" }, "Setlist oylara göre canlı"),
      h("span", { class: "ikincil kucuk" }, `İlk ${s.maxSetlistSarkiSayisi} şarkı setliste girer · Süre ${sureYaz(toplamSure) || "-"}`)),
    h("p", {}),
    s.songs.length
      ? h("ol", { class: "siralama" }, s.songs.map((x, i) => h("li", { class: [x.inSetlist ? "setlistte" : "", x.included ? "" : "haric"].join(" ").trim() || null },
          h("span", { class: "sira" }, i + 1),
          h("div", {},
            h("strong", {}, x.ad), " ",
            h("span", { class: "ikincil kucuk" }, [x.tur, sureYaz(x.sureSaniye), x.included ? "" : "setlistten çıkarıldı"].filter(Boolean).join(" · ")),
            h("div", { class: "cubuk" }, h("span", { stil: { width: `${Math.round((x.votes / enCok) * 100)}%` } }))),
          h("span", { class: "sayi" }, h("strong", {}, x.votes), h("span", { class: "ikincil kucuk" }, ` oy${x.pastVotes ? ` · geçmiş ${x.pastVotes}` : ""}`)))))
      : h("p", { class: "bos" }, "Repertuvarda şarkı yok."),
    aiAlani));
}
