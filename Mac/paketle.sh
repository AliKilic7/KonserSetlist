#!/bin/bash
# Çal Bakalım macOS paketi: "Çal Bakalım.app" ve indirilebilir zip üretir.
# Bir Mac'te (veya GitHub Actions macOS makinesinde) çalışır. Gerekenler: .NET 10 SDK ve
# Xcode komut satırı araçları (swiftc, sips, iconutil, codesign, ditto).
#
# Kullanım: Mac/paketle.sh [arm64|x64] [sürüm]
#   arm64 → Apple Silicon (M1/M2/M3/M4), x64 → Intel işlemcili Mac'ler.
set -euo pipefail

MIMARI="${1:-arm64}"
SURUM="${2:-1.0.0}"
case "$MIMARI" in
  arm64) RID="osx-arm64"; SWIFT_HEDEF="arm64-apple-macos12.0" ;;
  x64)   RID="osx-x64";   SWIFT_HEDEF="x86_64-apple-macos12.0" ;;
  *) echo "Mimari arm64 ya da x64 olmalı." >&2; exit 2 ;;
esac

KOK="$(cd "$(dirname "$0")/.." && pwd)"
CIKTI="$KOK/Mac/cikti/$MIMARI"
APP="$CIKTI/Çal Bakalım.app"
rm -rf "$CIKTI"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources/sunucu"

echo "==> Yerel sunucu ($RID, kendi .NET çalışma zamanıyla)"
dotnet publish "$KOK/Mac/Sunucu/CalBakalim.MacSunucu.csproj" -c Release -r "$RID" --self-contained true \
  -p:Version="$SURUM" -p:DebugType=none -p:GenerateDocumentationFile=false \
  -o "$APP/Contents/Resources/sunucu"
# Windows için örnek ayar dosyaları ve geliştirme kalıntıları pakete girmesin.
find "$APP/Contents/Resources/sunucu" \( -name 'appsettings.Development.json' -o -name '*.pdb' \) -delete

echo "==> Mac penceresi (Swift)"
xcrun swiftc -O -target "$SWIFT_HEDEF" -framework AppKit -framework WebKit \
  "$KOK/Mac/Uygulama/main.swift" -o "$APP/Contents/MacOS/CalBakalim"

echo "==> Info.plist ve simge"
sed "s/__SURUM__/$SURUM/g" "$KOK/Mac/Uygulama/Info.plist" > "$APP/Contents/Info.plist"
GECICI="$(mktemp -d)"
ICONSET="$GECICI/CalBakalim.iconset"
mkdir -p "$ICONSET"
# Logo dikey; kare tuvale ortalanıp her boyut için küçültülür.
sips -s format png --padToHeightWidth 1366 1366 --padColor F8F3E9 "$KOK/Assets/brand-emblem.png" --out "$GECICI/kare.png" >/dev/null
for boy in 16 32 128 256 512; do
  sips -z $boy $boy "$GECICI/kare.png" --out "$ICONSET/icon_${boy}x${boy}.png" >/dev/null
  iki=$((boy * 2))
  sips -z $iki $iki "$GECICI/kare.png" --out "$ICONSET/icon_${boy}x${boy}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/CalBakalim.icns"
rm -rf "$GECICI"

echo "==> İmzalama (ad-hoc)"
# Apple Silicon imzasız ikili dosyaları çalıştırmaz. Geliştirici kimliği olmadığından paket
# yerel (ad-hoc) imzalanır; ilk açılışta macOS onay ister (README'deki adımlar).
find "$APP/Contents/Resources/sunucu" -type f \( -name '*.dylib' -o -name 'CalBakalimSunucu' -o -name 'createdump' \) \
  -exec codesign --force --sign - --timestamp=none {} \;
codesign --force --sign - --timestamp=none "$APP/Contents/MacOS/CalBakalim"
codesign --force --sign - --timestamp=none "$APP"
codesign --verify --deep --strict "$APP"

ZIP="$CIKTI/CalBakalim-mac-$MIMARI-$SURUM.zip"
ditto -c -k --sequesterRsrc --keepParent "$APP" "$ZIP"
echo "==> Hazır: $ZIP ($(du -h "$ZIP" | cut -f1))"
