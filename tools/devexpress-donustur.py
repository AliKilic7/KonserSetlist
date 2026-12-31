"""DevExpress kullanan ekran kodunu projenin kendi kontrollerine (UI/Kontroller) çevirir.

Bu dal ana daldan yeni değişiklik aldığında tekrar çalıştırılır; daha önce çevrilmiş kodu değiştirmez.
Kullanım (depo kökünde): python tools/devexpress-donustur.py [dosya veya klasör ...]
"""
import re
import sys
from pathlib import Path

ADLAR = {
    "XtraTabControl": "SekmeControl", "XtraTabPage": "SekmePage", "XtraScrollableControl": "KaydirmaControl",
    "XtraMessageBox": "KonserMesajKutusu", "XtraForm": "KonserForm",
}
# Kendi kontrollerimizde karşılığı olmayan, zaten varsayılan davranış olan ayarlar.
GEREKSIZ = ("NullValuePromptShowForEmptyValue|ShowGroupPanel|ShowIndicator|ShowVerticalLines|ShowHorizontalLines|EnableAppearanceEvenRow|"
            "EnableAppearanceFocusedCell|EnableAppearanceHotTrackedRow|EditorShowMode|FocusRectStyle|SvgImageColorizationMode|ImageToTextAlignment|"
            "FormatType|UseMaskAsDisplayFormat|AllowNullInput|ShowFocusRectangle|ButtonStyle|AllowFocus|ShowHeader|ShowFooter")
DEGER = r"[\w.:?()= ]+?"


def cevir(kod: str) -> str:
    kod = re.sub(r"^using XtraMessageBox = [^;]+;\r?\n", "", kod, flags=re.M)
    kod = re.sub(r"^using DevExpress[\w.]*;[ \t]*(\r?\n)?", "", kod, flags=re.M)
    kod = re.sub(r"(?<=;)[ \t]*using DevExpress[\w.]*;", "", kod)
    kod = re.sub(r"^[^\n]*\bLookAndFeel\.[^\n]*;[ \t]*\r?\n", "", kod, flags=re.M)
    kod = re.sub(r"\bDevExpress\.(?:XtraEditors|XtraGrid|XtraTab|Utils)\.(?:(?:Controls|Repository|Columns|Views\.Grid)\.)?", "", kod)
    kod = re.sub(rf"^[ \t]*[\w.]+\.(?:{GEREKSIZ}) = [^;\n]+;[ \t]*\r?\n", "", kod, flags=re.M)
    kod = re.sub(rf"\b(?:{GEREKSIZ}) = {DEGER}, ", "", kod)
    kod = re.sub(rf",\s*(?:{GEREKSIZ}) = {DEGER}(?=\s*[,}}])", "", kod)
    kod = re.sub(rf"\b(?:OptionsView|OptionsSelection) = \{{ (?:{GEREKSIZ}) = {DEGER} \}},?\s*", "", kod)
    kod = re.sub(r"\bProperties\.Mask\.EditMask\b", "Properties.EditMask", kod)
    kod = re.sub(r"^[^\n]*\.Properties\.(?:DisplayFormat|EditFormat)\.[^\n]*;[ \t]*\r?\n", "", kod, flags=re.M)
    kod = re.sub(r"\.DisplayFormat\.FormatString\b", ".FormatString", kod)
    kod = re.sub(r"^[^\n]*\.ViewCollection\.Add\([^\n]*\);[ \t]*\r?\n", "", kod, flags=re.M)
    for eski, yeni in ADLAR.items():
        kod = re.sub(rf"\b{eski}\b", yeni, kod)
    return re.sub(r'"(?:svgimages|fluentimages)/[^"\n]*/([^"/\n]+\.svg)"', r'"\1"', kod)


def main() -> None:
    yollar = [Path(p) for p in sys.argv[1:]] or [Path("Program.cs"), Path("UI"), Path("tools/EkranTuru")]
    dosyalar = [f for y in yollar for f in ([y] if y.is_file() else sorted(y.rglob("*.cs")))]
    for dosya in dosyalar:
        if {"Kontroller", "bin", "obj"} & set(dosya.parts):
            continue
        ham = dosya.read_bytes()
        yeni = cevir(ham.decode("utf-8")).encode("utf-8")
        if yeni != ham:
            dosya.write_bytes(yeni)
            print("çevrildi:", dosya)


if __name__ == "__main__":
    main()
