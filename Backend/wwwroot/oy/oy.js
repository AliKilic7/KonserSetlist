"use strict";

(function () {
  const $ = (id) => document.getElementById(id);
  const parametreler = new URLSearchParams(window.location.search);
  const konserParametresi = Number.parseInt(parametreler.get("konser") || "", 10);
  const beklenenKonserId = Number.isInteger(konserParametresi) && konserParametresi > 0 ? konserParametresi : null;

  let oyBelirteci = null;
  let belirtecBitis = 0;
  let sayacZamanlayici = null;
  let limit = 0;
  let sarkilar = [];
  const secilenler = new Set();

  function goster(adim) {
    $("adim-bilet").hidden = adim !== "bilet";
    $("adim-oy").hidden = adim !== "oy";
    $("adim-tamam").hidden = adim !== "tamam";
    $("alt-cubuk").hidden = adim !== "oy";
    window.scrollTo(0, 0);
  }

  function hataGoster(id, mesaj) {
    const alan = $(id);
    alan.textContent = mesaj || "";
    alan.hidden = !mesaj;
  }

  async function gonder(adres, govde) {
    let yanit;
    try {
      yanit = await fetch(adres, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(govde),
        cache: "no-store"
      });
    } catch {
      throw new Error("Sunucuya ulaşılamadı. Telefonun bilgisayarla aynı Wi-Fi ağında olduğundan emin ol.");
    }
    let veri = null;
    try { veri = await yanit.json(); } catch { veri = null; }
    if (yanit.status === 429) throw new Error("Çok fazla deneme yapıldı. Bir dakika bekleyip tekrar dene.");
    if (yanit.status === 401) {
      const hata = new Error("Doğrulama süresi doldu veya bu bilet kullanıldı. Bileti yeniden doğrula.");
      hata.yenidenDogrula = true;
      throw hata;
    }
    if (!yanit.ok) throw new Error((veri && veri.message) || "İşlem tamamlanamadı. Tekrar dene.");
    return veri;
  }

  function tarihYaz(deger) {
    const tarih = new Date(deger);
    if (Number.isNaN(tarih.getTime())) return "";
    return tarih.toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" });
  }

  function sayacGuncelle() {
    $("secim-sayaci").textContent = `${secilenler.size} / ${limit} seçildi`;
    $("oy-gonder").disabled = secilenler.size === 0;
    $("oy-gonder").textContent = secilenler.size === 0 ? "En az bir şarkı seç" : `${secilenler.size} şarkıya oy ver`;
    const doldu = secilenler.size >= limit;
    document.querySelectorAll("#sarki-listesi input").forEach((kutu) => {
      const kapali = doldu && !kutu.checked;
      kutu.disabled = kapali;
      kutu.parentElement.classList.toggle("kapali", kapali);
    });
  }

  function sureGuncelle() {
    const kalan = Math.max(0, Math.round((belirtecBitis - Date.now()) / 1000));
    const dakika = Math.floor(kalan / 60);
    const saniye = String(kalan % 60).padStart(2, "0");
    $("sure-sayaci").textContent = `Kalan süre ${dakika}:${saniye}`;
    if (kalan === 0) {
      clearInterval(sayacZamanlayici);
      oyBelirteci = null;
      goster("bilet");
      hataGoster("bilet-hata", "Oy verme süresi doldu. Bileti yeniden doğrula.");
    }
  }

  function listeyiCiz() {
    const liste = $("sarki-listesi");
    liste.replaceChildren();
    for (const sarki of sarkilar) {
      const satir = document.createElement("li");
      const etiket = document.createElement("label");
      const kutu = document.createElement("input");
      kutu.type = "checkbox";
      kutu.value = String(sarki.id);
      kutu.checked = secilenler.has(sarki.id);
      const metin = document.createElement("span");
      const ad = document.createElement("span");
      ad.className = "ad";
      ad.textContent = sarki.ad;
      const tur = document.createElement("span");
      tur.className = "tur";
      tur.textContent = sarki.tur || "";
      metin.append(ad, tur);
      etiket.append(kutu, metin);
      etiket.classList.toggle("secili", kutu.checked);
      kutu.addEventListener("change", () => {
        if (kutu.checked) secilenler.add(sarki.id); else secilenler.delete(sarki.id);
        etiket.classList.toggle("secili", kutu.checked);
        hataGoster("oy-hata", "");
        sayacGuncelle();
      });
      etiket.dataset.ara = `${sarki.ad} ${sarki.tur || ""}`.toLocaleLowerCase("tr-TR");
      satir.append(etiket);
      liste.append(satir);
    }
    sayacGuncelle();
  }

  $("ara").addEventListener("input", () => {
    const aranan = $("ara").value.trim().toLocaleLowerCase("tr-TR");
    document.querySelectorAll("#sarki-listesi label").forEach((etiket) => {
      etiket.parentElement.hidden = aranan.length > 0 && !etiket.dataset.ara.includes(aranan);
    });
  });

  $("bilet-form").addEventListener("submit", async (olay) => {
    olay.preventDefault();
    const seri = $("seri").value.trim();
    hataGoster("bilet-hata", "");
    if (seri.length < 6 || seri.length > 40) {
      hataGoster("bilet-hata", "Seri numarası 6 ile 40 karakter arasında olmalı.");
      return;
    }
    const dugme = $("bilet-gonder");
    dugme.disabled = true;
    dugme.textContent = "Doğrulanıyor…";
    try {
      const veri = await gonder("/api/tickets/validate", { serial: seri, concertId: beklenenKonserId });
      $("seri").value = "";
      oyBelirteci = veri.voteToken;
      belirtecBitis = Date.now() + (veri.expiresInSeconds || 600) * 1000;
      limit = veri.maxSetlistSarkiSayisi || 1;
      sarkilar = Array.isArray(veri.songs) ? veri.songs : [];
      secilenler.clear();
      $("konser-sanatci").textContent = (veri.artist || "").toLocaleUpperCase("tr-TR");
      $("konser-adi").textContent = veri.konserAdi || "Konser";
      $("konser-detay").textContent = [veri.mekan, tarihYaz(veri.konserTarihi), `En fazla ${limit} şarkı seçebilirsin.`].filter(Boolean).join(" · ");
      $("ara").value = "";
      listeyiCiz();
      clearInterval(sayacZamanlayici);
      sayacZamanlayici = setInterval(sureGuncelle, 1000);
      sureGuncelle();
      goster("oy");
    } catch (hata) {
      hataGoster("bilet-hata", hata.message);
    } finally {
      dugme.disabled = false;
      dugme.textContent = "Bileti doğrula";
    }
  });

  $("oy-gonder").addEventListener("click", async () => {
    if (!oyBelirteci || secilenler.size === 0) return;
    const dugme = $("oy-gonder");
    dugme.disabled = true;
    dugme.textContent = "Gönderiliyor…";
    hataGoster("oy-hata", "");
    const secim = Array.from(secilenler);
    const belirtec = oyBelirteci;
    // Sunucu belirteci ilk denemede tüketir; aynı belirteçle ikinci gönderim yapılmaz.
    oyBelirteci = null;
    try {
      await gonder("/api/votes", { voteToken: belirtec, songIds: secim });
      clearInterval(sayacZamanlayici);
      const ozet = $("tamam-listesi");
      ozet.replaceChildren();
      for (const sarki of sarkilar.filter((s) => secilenler.has(s.id))) {
        const madde = document.createElement("li");
        madde.textContent = sarki.ad;
        ozet.append(madde);
      }
      goster("tamam");
    } catch (hata) {
      clearInterval(sayacZamanlayici);
      goster("bilet");
      hataGoster("bilet-hata", hata.yenidenDogrula ? hata.message : `${hata.message} Oy kaydedilmediyse bileti yeniden doğrulayıp tekrar deneyebilirsin.`);
    } finally {
      sayacGuncelle();
    }
  });

  goster("bilet");
})();
