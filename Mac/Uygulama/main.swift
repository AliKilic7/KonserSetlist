// Çal Bakalım · macOS penceresi
//
// Windows'taki DevExpress masaüstü uygulaması Mac'te çalışamaz. Bu küçük AppKit uygulaması,
// paketin içindeki yerel sunucuyu (Mac/Sunucu: aynı Backend API'si ve web arayüzü) yalnız bu
// bilgisayara açık 127.0.0.1 adresinde başlatır ve arayüzü yerel bir WKWebView penceresinde
// gösterir. İnternete veya buluta bağlanmaz; veriler ~/Library/Application Support/Cal Bakalim
// altında durur. Uygulama kapanınca sunucu da kapanır.

import AppKit
import WebKit

private let uygulamaAdi = "Çal Bakalım"
private let tercihEdilenPort: UInt16 = 5147

// MARK: - Yerel sunucu

final class YerelSunucu {
    private var surec: Process?
    private(set) var port: UInt16 = tercihEdilenPort
    let veriDizini: URL
    let gunlukDosyasi: URL
    var beklenmedikKapanis: ((Int32) -> Void)?

    init() {
        let destek = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        veriDizini = destek.appendingPathComponent("Cal Bakalim", isDirectory: true)
        let gunlukler = FileManager.default.urls(for: .libraryDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Logs/Cal Bakalim", isDirectory: true)
        try? FileManager.default.createDirectory(at: gunlukler, withIntermediateDirectories: true)
        gunlukDosyasi = gunlukler.appendingPathComponent("sunucu.log")
    }

    var adres: URL { URL(string: "http://127.0.0.1:\(port)/")! }
    var girisBilgileri: URL { veriDizini.appendingPathComponent("giris-bilgileri.html") }

    func baslat() throws {
        guard let kaynaklar = Bundle.main.resourceURL else { throw Hata.paketBozuk }
        let klasor = kaynaklar.appendingPathComponent("sunucu", isDirectory: true)
        let calistirilabilir = klasor.appendingPathComponent("CalBakalimSunucu")
        guard FileManager.default.isExecutableFile(atPath: calistirilabilir.path) else { throw Hata.paketBozuk }

        // Windows sürümüyle aynı port tercih edilir (tarayıcı ayarları kalıcı olsun diye);
        // doluysa sistemin verdiği boş bir porta geçilir.
        port = YerelSunucu.portBosMu(tercihEdilenPort) ? tercihEdilenPort : YerelSunucu.bosPortAl()

        try? FileManager.default.createDirectory(at: veriDizini, withIntermediateDirectories: true,
                                                 attributes: [.posixPermissions: 0o700])
        FileManager.default.createFile(atPath: gunlukDosyasi.path, contents: nil)
        let gunluk = try FileHandle(forWritingTo: gunlukDosyasi)

        let p = Process()
        p.executableURL = calistirilabilir
        p.currentDirectoryURL = klasor
        p.arguments = ["--urls", "http://127.0.0.1:\(port)", "--contentRoot", klasor.path]
        var ortam = ProcessInfo.processInfo.environment
        ortam["CALBAKALIM_MAC"] = "1"
        ortam["KONSERSETLIST_DATA_DIRECTORY"] = veriDizini.path
        ortam["ASPNETCORE_ENVIRONMENT"] = "Production"
        ortam["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
        // Yerel ağ oylaması (QR) bu sürümde kapalı: sunucu yalnız bu Mac'e açıktır.
        ortam["KONSERSETLIST_SEYIRCI_AGI"] = "0"
        p.environment = ortam
        p.standardOutput = gunluk
        p.standardError = gunluk
        p.terminationHandler = { [weak self] surec in
            DispatchQueue.main.async {
                guard let self, self.surec === surec else { return }
                self.surec = nil
                self.beklenmedikKapanis?(surec.terminationStatus)
            }
        }
        try p.run()
        surec = p
    }

    /// /health yanıt verene kadar bekler (ilk açılışta veritabanı kurulumu birkaç saniye sürer).
    func hazirOlunca(zamanAsimi: TimeInterval = 90, _ tamam: @escaping (Bool) -> Void) {
        let bitis = Date().addingTimeInterval(zamanAsimi)
        let saglik = adres.appendingPathComponent("health")
        func dene() {
            guard surec != nil else { tamam(false); return }
            var istek = URLRequest(url: saglik)
            istek.timeoutInterval = 1
            URLSession.shared.dataTask(with: istek) { _, yanit, _ in
                DispatchQueue.main.async {
                    if (yanit as? HTTPURLResponse)?.statusCode == 200 { tamam(true) }
                    else if Date() > bitis { tamam(false) }
                    else { DispatchQueue.main.asyncAfter(deadline: .now() + 0.3, execute: dene) }
                }
            }.resume()
        }
        dene()
    }

    func durdur() {
        guard let p = surec else { return }
        surec = nil
        if p.isRunning {
            p.terminate()
            let sinir = Date().addingTimeInterval(5)
            while p.isRunning && Date() < sinir { usleep(50_000) }
            if p.isRunning { kill(p.processIdentifier, SIGKILL) }
        }
    }

    enum Hata: LocalizedError {
        case paketBozuk
        var errorDescription: String? { "Uygulama paketi eksik görünüyor. Lütfen Çal Bakalım'ı yeniden indirin." }
    }

    private static func soket(_ port: UInt16) -> (Int32, Bool) {
        let fd = socket(AF_INET, SOCK_STREAM, 0)
        guard fd >= 0 else { return (-1, false) }
        var adres = sockaddr_in()
        adres.sin_family = sa_family_t(AF_INET)
        adres.sin_port = port.bigEndian
        adres.sin_addr.s_addr = inet_addr("127.0.0.1")
        let sonuc = withUnsafePointer(to: &adres) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
                bind(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size))
            }
        }
        return (fd, sonuc == 0)
    }

    static func portBosMu(_ port: UInt16) -> Bool {
        let (fd, bos) = soket(port)
        if fd >= 0 { close(fd) }
        return bos
    }

    static func bosPortAl() -> UInt16 {
        let (fd, tamam) = soket(0)
        defer { if fd >= 0 { close(fd) } }
        guard tamam else { return tercihEdilenPort }
        var adres = sockaddr_in()
        var boy = socklen_t(MemoryLayout<sockaddr_in>.size)
        _ = withUnsafeMutablePointer(to: &adres) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { getsockname(fd, $0, &boy) }
        }
        return UInt16(bigEndian: adres.sin_port)
    }
}

// MARK: - Uygulama

final class UygulamaTemsilcisi: NSObject, NSApplicationDelegate, NSWindowDelegate,
                                 WKNavigationDelegate, WKUIDelegate, WKDownloadDelegate {
    private let sunucu = YerelSunucu()
    private var pencere: NSWindow!
    private var web: WKWebView!
    private var bekleme: NSView!
    private var bilgiPenceresi: NSWindow?
    private var kapaniyor = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        menuKur()
        pencereKur()
        sunucu.beklenmedikKapanis = { [weak self] kod in self?.sunucuKapandi(kod) }
        do { try sunucu.baslat() } catch { hataGoster(error.localizedDescription); return }
        sunucu.hazirOlunca { [weak self] hazir in
            guard let self else { return }
            guard hazir else {
                self.hataGoster("Yerel sunucu başlatılamadı. Ayrıntılar: \(self.sunucu.gunlukDosyasi.path)")
                return
            }
            self.bekleme.isHidden = true
            self.web.load(URLRequest(url: self.sunucu.adres))
            let anahtar = "girisBilgileriGosterildi"
            if !UserDefaults.standard.bool(forKey: anahtar) {
                UserDefaults.standard.set(true, forKey: anahtar)
                self.girisBilgileriniGoster(nil)
            }
        }
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }

    func applicationWillTerminate(_ notification: Notification) {
        kapaniyor = true
        sunucu.durdur()
    }

    // MARK: Pencereler

    private func pencereKur() {
        let ekran = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
        let boyut = NSSize(width: min(1280, ekran.width * 0.9), height: min(820, ekran.height * 0.9))
        pencere = NSWindow(contentRect: NSRect(origin: .zero, size: boyut),
                           styleMask: [.titled, .closable, .miniaturizable, .resizable],
                           backing: .buffered, defer: false)
        pencere.title = uygulamaAdi
        pencere.minSize = NSSize(width: 360, height: 560)
        pencere.setFrameAutosaveName("AnaPencere")
        if pencere.frame.origin == .zero { pencere.center() }
        pencere.delegate = self

        let ayar = WKWebViewConfiguration()
        ayar.websiteDataStore = .default()
        web = WKWebView(frame: .zero, configuration: ayar)
        web.navigationDelegate = self
        web.uiDelegate = self
        web.allowsBackForwardNavigationGestures = true
        web.allowsMagnification = true

        let kok = NSView()
        web.translatesAutoresizingMaskIntoConstraints = false
        kok.addSubview(web)

        let yazi = NSTextField(labelWithString: "Çal Bakalım hazırlanıyor…")
        yazi.font = .systemFont(ofSize: 15, weight: .medium)
        yazi.textColor = .secondaryLabelColor
        let donen = NSProgressIndicator()
        donen.style = .spinning
        donen.controlSize = .small
        donen.startAnimation(nil)
        let yigin = NSStackView(views: [donen, yazi])
        yigin.orientation = .vertical
        yigin.spacing = 12
        yigin.translatesAutoresizingMaskIntoConstraints = false
        bekleme = yigin
        kok.addSubview(yigin)

        NSLayoutConstraint.activate([
            web.leadingAnchor.constraint(equalTo: kok.leadingAnchor),
            web.trailingAnchor.constraint(equalTo: kok.trailingAnchor),
            web.topAnchor.constraint(equalTo: kok.topAnchor),
            web.bottomAnchor.constraint(equalTo: kok.bottomAnchor),
            yigin.centerXAnchor.constraint(equalTo: kok.centerXAnchor),
            yigin.centerYAnchor.constraint(equalTo: kok.centerYAnchor),
        ])
        pencere.contentView = kok
        pencere.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc func girisBilgileriniGoster(_ sender: Any?) {
        let dosya = sunucu.girisBilgileri
        guard FileManager.default.fileExists(atPath: dosya.path) else {
            uyar("Giriş bilgileri henüz hazır değil.", ayrinti: "Uygulama ilk açılışını tamamladığında bu sayfa oluşur.")
            return
        }
        if let p = bilgiPenceresi {
            (p.contentView as? WKWebView)?.loadFileURL(dosya, allowingReadAccessTo: dosya)
            p.makeKeyAndOrderFront(nil)
            return
        }
        let p = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 820, height: 640),
                         styleMask: [.titled, .closable, .miniaturizable, .resizable],
                         backing: .buffered, defer: false)
        p.title = "\(uygulamaAdi) · Giriş bilgileri"
        p.isReleasedWhenClosed = false
        let gorunum = WKWebView(frame: .zero, configuration: WKWebViewConfiguration())
        gorunum.loadFileURL(dosya, allowingReadAccessTo: dosya)
        p.contentView = gorunum
        p.center()
        p.makeKeyAndOrderFront(nil)
        bilgiPenceresi = p
    }

    @objc func veriKlasorunuAc(_ sender: Any?) {
        NSWorkspace.shared.activateFileViewerSelecting([sunucu.veriDizini])
    }

    @objc func yenile(_ sender: Any?) { web.reload() }
    @objc func geri(_ sender: Any?) { web.goBack() }
    @objc func ileri(_ sender: Any?) { web.goForward() }
    @objc func buyut(_ sender: Any?) { web.pageZoom = min(web.pageZoom + 0.1, 2.0) }
    @objc func kucult(_ sender: Any?) { web.pageZoom = max(web.pageZoom - 0.1, 0.6) }
    @objc func gercekBoyut(_ sender: Any?) { web.pageZoom = 1.0 }

    // MARK: Menü

    private func menuKur() {
        let ana = NSMenu()

        let uygulama = NSMenu()
        uygulama.addItem(withTitle: "\(uygulamaAdi) Hakkında",
                         action: #selector(NSApplication.orderFrontStandardAboutPanel(_:)), keyEquivalent: "")
        uygulama.addItem(.separator())
        uygulama.addItem(withTitle: "Giriş Bilgilerini Göster", action: #selector(girisBilgileriniGoster(_:)), keyEquivalent: "i")
        uygulama.addItem(withTitle: "Veri Klasörünü Göster", action: #selector(veriKlasorunuAc(_:)), keyEquivalent: "")
        uygulama.addItem(.separator())
        uygulama.addItem(withTitle: "\(uygulamaAdi) Uygulamasını Gizle", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        let digerleri = uygulama.addItem(withTitle: "Diğerlerini Gizle",
                                         action: #selector(NSApplication.hideOtherApplications(_:)), keyEquivalent: "h")
        digerleri.keyEquivalentModifierMask = [.command, .option]
        uygulama.addItem(.separator())
        uygulama.addItem(withTitle: "\(uygulamaAdi) Uygulamasından Çık", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        ana.addItem(alt(uygulama, baslik: uygulamaAdi))

        let duzen = NSMenu(title: "Düzen")
        duzen.addItem(withTitle: "Geri Al", action: Selector(("undo:")), keyEquivalent: "z")
        let yinele = duzen.addItem(withTitle: "Yinele", action: Selector(("redo:")), keyEquivalent: "z")
        yinele.keyEquivalentModifierMask = [.command, .shift]
        duzen.addItem(.separator())
        duzen.addItem(withTitle: "Kes", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        duzen.addItem(withTitle: "Kopyala", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        duzen.addItem(withTitle: "Yapıştır", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        duzen.addItem(withTitle: "Tümünü Seç", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        ana.addItem(alt(duzen, baslik: "Düzen"))

        let gorunum = NSMenu(title: "Görünüm")
        gorunum.addItem(withTitle: "Yenile", action: #selector(yenile(_:)), keyEquivalent: "r")
        gorunum.addItem(withTitle: "Geri", action: #selector(geri(_:)), keyEquivalent: "[")
        gorunum.addItem(withTitle: "İleri", action: #selector(ileri(_:)), keyEquivalent: "]")
        gorunum.addItem(.separator())
        gorunum.addItem(withTitle: "Yakınlaştır", action: #selector(buyut(_:)), keyEquivalent: "+")
        gorunum.addItem(withTitle: "Uzaklaştır", action: #selector(kucult(_:)), keyEquivalent: "-")
        gorunum.addItem(withTitle: "Gerçek Boyut", action: #selector(gercekBoyut(_:)), keyEquivalent: "0")
        gorunum.addItem(.separator())
        let tamEkran = gorunum.addItem(withTitle: "Tam Ekran", action: #selector(NSWindow.toggleFullScreen(_:)), keyEquivalent: "f")
        tamEkran.keyEquivalentModifierMask = [.command, .control]
        ana.addItem(alt(gorunum, baslik: "Görünüm"))

        let pencereMenu = NSMenu(title: "Pencere")
        pencereMenu.addItem(withTitle: "Küçült", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        pencereMenu.addItem(withTitle: "Kapat", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        ana.addItem(alt(pencereMenu, baslik: "Pencere"))
        NSApp.windowsMenu = pencereMenu

        NSApp.mainMenu = ana
    }

    private func alt(_ menu: NSMenu, baslik: String) -> NSMenuItem {
        let oge = NSMenuItem(title: baslik, action: nil, keyEquivalent: "")
        oge.submenu = menu
        return oge
    }

    // MARK: Gezinme

    private func yerelMi(_ url: URL?) -> Bool {
        guard let url else { return false }
        if url.scheme == "about" || url.scheme == "blob" || url.scheme == "data" { return true }
        return url.host == "127.0.0.1" && url.port == Int(sunucu.port)
    }

    func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        if navigationAction.shouldPerformDownload { decisionHandler(.download); return }
        // Dış bağlantılar (ör. indirme sayfası, YouTube) varsayılan tarayıcıda açılır.
        if let url = navigationAction.request.url, !yerelMi(url) {
            if navigationAction.targetFrame?.isMainFrame ?? true,
               ["http", "https", "mailto"].contains(url.scheme ?? "") {
                NSWorkspace.shared.open(url)
                decisionHandler(.cancel)
                return
            }
        }
        decisionHandler(.allow)
    }

    func webView(_ webView: WKWebView, decidePolicyFor navigationResponse: WKNavigationResponse,
                 decisionHandler: @escaping (WKNavigationResponsePolicy) -> Void) {
        let ek = (navigationResponse.response as? HTTPURLResponse)?
            .value(forHTTPHeaderField: "Content-Disposition")?.lowercased().hasPrefix("attachment") ?? false
        decisionHandler(ek || !navigationResponse.canShowMIMEType ? .download : .allow)
    }

    func webView(_ webView: WKWebView, navigationAction: WKNavigationAction, didBecome download: WKDownload) {
        download.delegate = self
    }

    func webView(_ webView: WKWebView, navigationResponse: WKNavigationResponse, didBecome download: WKDownload) {
        download.delegate = self
    }

    func download(_ download: WKDownload, decideDestinationUsing response: URLResponse,
                  suggestedFilename: String, completionHandler: @escaping (URL?) -> Void) {
        let panel = NSSavePanel()
        panel.nameFieldStringValue = suggestedFilename
        panel.directoryURL = FileManager.default.urls(for: .downloadsDirectory, in: .userDomainMask).first
        panel.beginSheetModal(for: pencere) { yanit in
            completionHandler(yanit == .OK ? panel.url : nil)
        }
    }

    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                 for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        // target="_blank" bağlantıları: yerel sayfa aynı pencerede, dış sayfa tarayıcıda açılır.
        if let url = navigationAction.request.url {
            if yerelMi(url) { webView.load(navigationAction.request) } else { NSWorkspace.shared.open(url) }
        }
        return nil
    }

    func webView(_ webView: WKWebView, runOpenPanelWith parameters: WKOpenPanelParameters,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping ([URL]?) -> Void) {
        let panel = NSOpenPanel()
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = parameters.allowsMultipleSelection
        panel.beginSheetModal(for: pencere) { yanit in completionHandler(yanit == .OK ? panel.urls : nil) }
    }

    func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping () -> Void) {
        let a = NSAlert()
        a.messageText = message
        a.addButton(withTitle: "Tamam")
        a.beginSheetModal(for: pencere) { _ in completionHandler() }
    }

    func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
        let a = NSAlert()
        a.messageText = message
        a.addButton(withTitle: "Tamam")
        a.addButton(withTitle: "Vazgeç")
        a.beginSheetModal(for: pencere) { yanit in completionHandler(yanit == .alertFirstButtonReturn) }
    }

    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) { webView.reload() }

    // MARK: Hatalar

    private func sunucuKapandi(_ kod: Int32) {
        guard !kapaniyor else { return }
        hataGoster("Yerel sunucu beklenmedik şekilde kapandı (kod \(kod)). Ayrıntılar: \(sunucu.gunlukDosyasi.path)")
    }

    private func uyar(_ mesaj: String, ayrinti: String) {
        let a = NSAlert()
        a.messageText = mesaj
        a.informativeText = ayrinti
        a.addButton(withTitle: "Tamam")
        a.runModal()
    }

    private func hataGoster(_ mesaj: String) {
        let a = NSAlert()
        a.alertStyle = .critical
        a.messageText = "\(uygulamaAdi) açılamadı"
        a.informativeText = mesaj
        a.addButton(withTitle: "Kapat")
        a.addButton(withTitle: "Günlüğü Göster")
        if a.runModal() == .alertSecondButtonReturn {
            NSWorkspace.shared.activateFileViewerSelecting([sunucu.gunlukDosyasi])
        }
        NSApp.terminate(nil)
    }
}

// Uygulama Cmd+Q dışında kapatılırsa (ör. SIGTERM) da sunucu düzgünce kapansın.
private let temsilci = UygulamaTemsilcisi()
signal(SIGTERM, SIG_IGN)
private let sonlandirmaSinyali = DispatchSource.makeSignalSource(signal: SIGTERM, queue: .main)
sonlandirmaSinyali.setEventHandler { NSApp.terminate(nil) }
sonlandirmaSinyali.resume()
let uygulama = NSApplication.shared
uygulama.setActivationPolicy(.regular)
uygulama.delegate = temsilci
uygulama.run()
