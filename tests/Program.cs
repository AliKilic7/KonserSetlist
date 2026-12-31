using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Diagnostics;
using KonserSetlist.Business;
using KonserSetlist.DataAccess;
using KonserSetlist.Entities;
using KonserSetlist.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var checks = new (string Name, Func<Task> Run)[]
{
    ("tek oy işlemi birden fazla seçimi kaydeder ve bileti kilitler", VoteSavesAndLocks),
    ("süresi geçen konser için oy reddedilir", ExpiredConcertRejectsVote),
    ("sanatçı kapattığında oy reddedilir ve bilet kullanılmadan kalır", ClosedVotingRejectsWithoutConsumingTicket),
    ("planlı oylama başlangıç dahil bitiş hariç aralıkta oy kabul eder", VotingWindowUsesInclusiveStartAndExclusiveEnd),
    ("oylama saatinden önce veya sonra oy reddedilir, bilet tüketilmez", ScheduledVotingRejectsOutsideWindowWithoutConsumingTicket),
    ("geçersiz bilet için oy reddedilir", InvalidTicketRejectsVote),
    ("başka gruba ait şarkı için oy reddedilir", ForeignSongRejectsVote),
    ("boş seçim ve şarkı limiti üstü oy reddedilir", EmptyAndOverLimitVotesAreRejected),
    ("eşzamanlı aynı bilet isteklerinden yalnız biri kazanır", ConcurrentRequestsHaveSingleWinner),
    ("SQLite kilit yarışında yeniden denenebilir mesaj döner ve oy yazılmaz", DatabaseLockReturnsRetryMessage),
    ("dinamik setlist oy sırasına dizer ve konser limitini uygular", DynamicSetlistRanksAndLimitsSongs),
    ("setlist eşit oyları geçmiş oylarla dizer, isteğe bağlı sınırı genişletir ve elenen şarkıyı dışarıda tutar", SetlistTiesAndArtistSongChoicesWork),
    ("kesinleştirilmiş setlist ve oy sırası değişmez, repertuvar korumaya alınır", FinalizedSetlistIsImmutable),
    ("sanatçı kesinleşmiş setlistte çalınan şarkıları işaretleyip geri alabilir", ArtistCanTrackPlayedSongs),
    ("boş setlist kesinleştirme işlemi oylamayı açık bırakır", EmptySetlistFinalizationRollsBack),
    ("konser setlist limiti 1 ile 50 arasında tutulur", ConcertSetlistLimitIsBounded),
    ("sanatçı kendi hesabına yeni konser planlayabilir", ArtistCanCreateConcert),
    ("sanatçı paneli servisi GenericRepository ile yalnızca kendi konser ve şarkılarını yönetir", ArtistPanelServiceUsesRepositoryAndOwnership),
    ("repertuvara orijinal ve cover şarkı eklenir, eksik cover bilgisi reddedilir", RepertoireAddsOriginalAndCoverSongs),
    ("sanatçı mevcut konserin oylama saatlerini düzenleyip kaldırabilir", ArtistCanUpdateVotingWindow),
    ("konser planlama geçersiz alanları ve başka sanatçıyı reddeder", ConcertCreationValidatesInputs),
    ("seyirci seçimi yalnızca 1 ile konser limiti arasındaysa gönderilebilir", VotingSelectionIsBounded),
    ("UI kaynakları DevExpress'e, standart WinForms görsel kontrollerine veya eski layout panellerine dönmez", UiUsesOwnControls),
    ("giriş ekranları yeniden boyutlandırıldığında iki sütunlu kompozisyonu ortalar", AuthScreensUseResponsiveCenteredLayouts),
    ("seyirci girişi açık konser seçtirir ve bilet eşleşmesini doğrular", AudienceLoginRequiresMatchingConcert),
    ("yerel oy kanalı bileti seçili konsere göre doğrular ve oyu bir kez kaydeder", LocalVoteChannelValidatesAndVotes),
    ("API oy kanalı konseri doğrulama isteğine ekler, oturum belirtecini kullanır ve süresi dolan oturumu bildirir", ApiVoteChannelUsesVoteToken),
    ("API'ye ulaşılamazsa oy kanalı yerel veritabanına geçer, API reddederse geçmez", VoteChannelFallsBackOnlyWhenApiUnreachable),
    ("backend bilet doğrulaması seçili konseri ve oylama saatini kontrol eder", BackendTicketValidationChecksConcertAndWindow),
    ("UI editörleri net odak çerçevesi ve tutarlı SVG ikonları kullanır", UiThemeAndSvgIconsAreConsistent),
    ("açık ve antrasit-kırmızı koyu tema seçimi saklanır", ThemeSupportsLightAndDarkModes),
    ("Gemini anahtarı masaüstü istemcisinde tutulmaz", AiKeyStaysOnServer),
    ("sanatçı hesaplarını self-service kayıt yerine yönetici oluşturur", ArtistSignupIsRemoved),
    ("admin paneli geçici grup parolasını rastgele üretip ilk değişimi zorunlu kılar", AdminProvisioningUsesOneTimePassword),
    ("backend admin rotalarını kimlik doğrular ve istekleri hız / boyut sınırlar", BackendAppliesRequestProtection),
    ("sanatçı paneli bilet aktarım ve iptal geçmişini seri numarası saklamadan gösterir", ArtistPanelShowsTicketAudit),
    ("sanatçı paneli mevcut konserin oylama planını düzenleyip geri alabilir", ArtistPanelSupportsVotingWindowEdits),
    ("uygulama yüksek DPI ayarıyla ve ortak temayla başlar", UiStartupUsesModernRendering),
    ("ikinci uygulama açılışı mevcut pencereye döner ve PDF bakım komutu çalışır", ApplicationEnforcesSingleInstance),
    ("zip paketi .NET kurulu olmayan bilgisayarda çalışır ve gizli dosya taşımaz", ZipPackageIsSelfContainedAndClean),
    ("yarı saydam kartlar yüksek DPI ekranlarda köşe ölçüsünü ve çizgi kalınlığını ölçekler", GlassCardsScaleWithDpi),
    ("setlist AI açıklama alanı kullanılmadığında grid için yer bırakır", AiSetlistOutputStartsCollapsed),
    ("sanatçı paneli ana pencerenin içerik alanına sığacak minimum ölçü kullanır", ArtistPanelFitsMainWindow),
    ("video bölümü kaldırıldı; asistan ana sayfada, grup başvurusu Hesabım sayfasında", VideoFeatureIsRemovedAndToolsAreMoved),
    ("eski veritabanındaki video kayıtları silinmeden kalır ve kayıt silmeyi engellemez", OldVideoRowsSurviveRemoval),
    ("oturum açıkken üst çubuk ve ana sayfa giriş yazısı göstermez", SignedInShellHidesSignInLabels),
    ("seyirci oylama ekranında konser adı ve detayları ayrı okunaklı hiyerarşide gösterilir", AudienceVoteScreenHasClearHierarchy),
    ("arayüzde okunmayan renkler ve tekrarlanan gezinme butonları kalmaz", UiAvoidsUnreadableColorsAndDuplicateButtons),
    ("demo seed her gruba 3 konser ve konser başına 100 bilet verir, tekrar çalışınca çoğaltmaz", DemoSeedIsCompleteAndIdempotent),
    ("demo bilet seed'i gerçek konserlere sahte bilet eklemez", DemoSeedLeavesRealConcertsWithoutTickets),
    ("süresi geçen oylanmamış demo konser yeni seri numaralarıyla yenilenir", ExpiredDemoConcertRenewsWithoutVoteHistory),
    ("uygulama açılış yedeği şifrelenir, eski açık yedekleri dönüştürür ve saklama sınırını uygular", DatabaseBackupIsConsistentAndRotates),
    ("dışa aktarılan yedek parola ile şifrelenir, yanlış parola reddedilir ve güvenli geri yüklenir", DatabaseBackupCanBeExportedSafely),
    ("şifreli yedek yalnız admin panelinde bulunur ve doğrulanmış dışa aktarmayı kullanır", BackupExportIsAvailableFromAdmin),
    ("admin panelinde ek admin ve insan kararına bağlı AI inceleme akışları vardır", AdminCanAddAdminsAndReviewAiFlags),
    ("admin paneli grup başvurusu kararlarını sunar", AdminCanReviewCommunityQueues),
    ("seyirciye AI benzer şarkı önerisi sunulur", AudienceGetsSimilarSongSuggestions),
    ("veritabanı dizini ortam değişkeniyle yalıtılmış test ve taşınabilir kurulum destekler", DatabaseDirectoryCanBeConfigured),
    ("uygulama gerçek başlangıç akışında şema kurup sonraki açılışta yedek alır", ApplicationStartupBacksUpBeforeReopen),
    ("depodan bilinen eski demo grup şifresi açılışta rastgele şifreyle değiştirilir", LegacyDemoPasswordIsRotated),
    ("demo grup şifreleri kaynak kodda yazılı değildir ve PDF uygulama klasörüne kopyalanmaz", DemoPasswordsStayOutOfSourceAndAppFolder),
    ("demo bilet seri numaraları rastgele ve birbirinden tahmin edilemez", DemoTicketSerialsAreUnpredictable),
    ("eski sıralı demo seri numaraları oy geçmişine dokunmadan yenilenir", LegacySequentialDemoSerialsAreRotated),
    ("seyirci bilet girişi art arda hatalardan sonra artan bekleme uygular", TicketEntryThrottleBacksOff),
    ("admin ve üye girişi beş hatada 15 dakika kilitlenir, eşzamanlı denemeler kilidi aşamaz", AccountLoginLocksAfterFailures),
    ("şema sürüm 13 admin ve üye hesaplarına giriş kilidi alanlarını ekler", SchemaVersionThirteenAddsAccountLockout),
    ("backend devre dışı üyenin oturumunu reddeder ve bilinmeyen hesapta sahte parola kontrolü yapar", BackendRejectsDisabledMembersAndHidesAccounts),
    ("CSV bilet aktarımı seri numaralarını büyütüp seçili konsere bağlar", TicketCsvImportsToSelectedConcert),
    ("bilet seri numarası 6–40 karakter sınırını korur", TicketSerialLengthIsBounded),
    ("CSV önizlemesi kayıt eklemeden bilet sayısını ve örnekleri gösterir", TicketCsvPreviewDoesNotWrite),
    ("CSV bilet aktarımı tekrarlı veya mevcut seri varsa hiçbir satırı eklemez", TicketCsvRejectsDuplicatesAtomically),
    ("arşivlenmiş seri numarası yeni konser biletinde tekrar kullanılamaz", TicketCsvRejectsArchivedSerial),
    ("CSV bilet aktarımı başka sanatçı konserini ve geçmiş konseri reddeder", TicketCsvChecksConcertOwnershipAndDate),
    ("CSV bilet aktarımı geniş listeleri SQLite parametre sınırına takılmadan işler", TicketCsvImportsLargeListInChunks),
    ("CSV boyut ve satır sınırları yükü erken reddeder", TicketCsvEnforcesSizeAndRowLimits),
    ("eşzamanlı CSV aktarımlarından yalnızca biri aynı serileri kaydeder", ConcurrentTicketCsvImportsHaveSingleWinner),
    ("bilet iptal CSV önizlemesi yazmadan eşleşmeleri gösterir", TicketCancellationPreviewDoesNotWrite),
    ("bilet iptal CSV biletleri silmeden geçersiz kılar ve oy geçmişini korur", TicketCancellationPreservesVoteHistory),
    ("bilet iptal CSV yanlış konser ve yinelenen seri numaralarını reddeder", TicketCancellationRejectsInvalidFiles),
    ("konser bilet özeti geçersiz biletleri dışarıda tutup kullanılan ve bekleyenleri sayar", ConcertTicketSummaryCountsActiveUsage),
    ("grup parolası özetlenir ve PDF kopyası kullanıcı hesabı kapsamında korunur", ArtistPasswordIsHashedAndUserScoped),
    ("beş yanlış grup şifresi 15 dakikalık kilit oluşturur ve süresi bitince açılır", ArtistLoginLocksAndResets),
    ("ilk başarılı girişte başlangıç şifresi değişmeden sanatçı paneli açılmaz", FirstLoginRequiresPasswordChange),
    ("yeni oluşturulan grup varsayılan şifresiyle ekstra ilk giriş penceresi olmadan girebilir", NewGroupCanSignInWithDefaultPassword),
    ("eşzamanlı yanlış grup girişleri de kalıcı kilit sınırını aşamaz", ConcurrentArtistLoginFailuresStillLock),
    ("eski veritabanına grup giriş kilidi alanları eklenir", ArtistLoginLockoutSchemaMigrates),
    ("şema sürüm 1 mevcut konser verilerini koruyarak tercih ve oylama ayarlarını ekler", SchemaVersionOneAddsSetlistPreferences),
    ("şema yükseltmesi sürüm numarasını kaydeder ve tekrar çalıştırılabilir", SchemaMigrationVersionIsTrackedAndIdempotent),
    ("şema sürüm 3 var olan oyları koruyarak kesinleşmiş setlist tablosunu ekler", SchemaVersionThreeAddsFinalizedSetlists),
    ("şema sürüm 4 mevcut konserleri koruyarak planlı oylama saatlerini ekler", SchemaVersionFourAddsVotingWindow),
    ("şema sürüm 5 bilet aktarım geçmişini mevcut veriyi koruyarak ekler", SchemaVersionFiveAddsTicketAudit),
    ("şema sürüm 6 kesinleşmiş setlistlere çalındı bilgisini oy geçmişini koruyarak ekler", SchemaVersionSixAddsStageProgress),
    ("şema sürüm 7 eski verileri koruyarak uygulamanın güncel sürümüne yükselir", SchemaVersionSevenUpgradesToCurrent),
    ("bilinmeyen ileri şema sürümü veritabanına dokunmadan reddedilir", FutureSchemaVersionIsRejectedWithoutMutation),
    ("eski makine kapsamlı parola kopyası açılışta kullanıcı kapsamına taşınır", LegacyPasswordCopyMigratesToUserScope),
    ("SQLite aynı bilete aynı şarkının ikinci oyunu engeller", DatabaseRejectsDuplicateVote),
    ("SQLite geçersiz bilet veya şarkıya oy yazılmasını engeller", DatabaseRejectsOrphanVote),
    ("eski veritabanı oyları koruyarak yabancı anahtarlara yükseltilir", LegacyVotesMigrateWithoutLosingRows),
    ("eski yinelenen oylar silinmeden yükseltilir", LegacyDuplicateVotesArePreserved),
    ("sahipsiz eski oylar kaybolmadan açıklayıcı yükseltme hatası verir", LegacyOrphanVotesArePreserved),
    ("geçmiş konser biletleri oy geçmişini koruyarak arşivlenir", ExpiredTicketsAreArchivedWithoutLosingVotes),
    ("bilet aramada yeni seri önce gelir ve eski seri yine açıklanabilir", CurrentSerialWinsOverArchivedSerial),
    ("Gemini anahtarı URL yerine başlıkta taşınır ve yanıt parçaları birleştirilir", GeminiKeyStaysOutOfUrlAndResponsePartsAreCombined),
    ("AI sahne sırası kimlikleri doğrular ve seçili şarkıların tamamını bir kez döndürür", AiSetlistOrderIsValidated),
    ("Gemini anahtarı yokken ağ isteği gönderilmez", GeminiMissingKeyDoesNotCallApi),
    ("Gemini kullanım sınırı anlaşılır hata mesajı verir", GeminiRateLimitIsExplained),
    ("Gemini engellenen yanıtı neden bilgisiyle açıklar", GeminiBlockedResponseIsExplained),
    ("boş setlist AI servisine gönderilmez", EmptySetlistDoesNotCallAi),
    ("repertuvar düzenlemesi şarkı adını ve süresini günceller", SongDetailsCanBeUpdated),
    ("oy almış şarkının adı ve süresi değiştirilemez", VotedSongCannotBeEdited),
    ("setlist toplam süresi doğru hesaplanır", SetlistRuntimeIsCalculated),
    ("oy geçmişi olan şarkı silinmez", VotedSongCannotBeDeleted),
    ("oyu olmayan şarkı silinebilir", UnvotedSongCanBeDeleted),
    ("başka grubun repertuvarındaki şarkı silinemez", OtherArtistSongCannotBeDeleted),
    ("başka grubun repertuvarındaki şarkı düzenlenemez", OtherArtistSongCannotBeEdited),
    ("438 şarkının her birinde süre ve kaynak bağlantısı vardır", SongDurationCatalogIsComplete),
    ("telefon oylama QR adresi yalnız sayfa ve konser numarası taşır, geçersiz adresleri reddeder", VoteQrAddressCarriesOnlyConcert),
    ("yerel ağ oylaması dış isteklere yalnız seyirci sayfasını ve oy uçlarını açar", LanVotingExposesOnlyAudienceEndpoints),
    ("masaüstü 5147 portundaki sunucunun kendi API'si olduğunu oturumluk anahtarla doğrular", LocalApiIdentityIsVerified),
    ("güvenlik günlüğü olayları maskeli yazar, 24 saat özetini verir ve 30 günden eskileri siler", SecurityLogMasksAndRotates),
    ("parolalar 600.000 turla özetlenir, eski özet başarılı girişte yükseltilir", PasswordHashesUseCurrentWorkFactor),
    ("API her yanıtta güvenlik başlıklarını ekler ve sunucu adını gizler", ApiResponsesCarrySecurityHeaders),
    ("yeni konser adı, mekânı, tarihi ve grup türü sınırlarla doğrulanır", ConcertInputIsValidated),
    ("pasifleştirilen yöneticinin açık oturumu sonraki istekte geçersiz olur", DisabledAdminLosesSessionImmediately),
    ("telefon oylama sayfası seri numarasını saklamaz ve mevcut tek kullanımlık oy belirtecini kullanır", MobileVotePageUsesOneTimeToken),
    ("moderasyon ajanı kuyrukları araçlarla okur, uydurma kimliği reddeder ve yalnız öneri biriktirir", ModerationAgentOnlyProposes),
    ("setlist ajanı limit aşan ve sanatçının çıkardığı şarkıyı reddeder, geçerli taslağı döndürür", SetlistAgentValidatesDraft),
    ("ajan adım sınırında durur ve model hatasını rapor eder", AgentStopsAtStepLimitAndReportsErrors),
    ("Gemini ajan modeli araç çağrısını thoughtSignature ile geri gönderir, anahtar URL'de olmaz", GeminiAgentEchoesThoughtSignature),
    ("Gemini ajan modeli anahtar yokken ağ isteği göndermez", GeminiAgentMissingKeyDoesNotCallApi),
    ("moderasyon veri kaynağı yalnız bekleyen kayıtları verir ve e-posta taşımaz", ModerationDataSourceHidesPersonalData),
    ("ajan önerileri admin ve sanatçı ekranında onaysız uygulanmaz", AgentProposalsNeedHumanConfirmation),
    ("benzer şarkı önerisi aynı albüm ve birlikte seçilen şarkıları öne alır, seçilenleri önermez", SongSuggestionsRankBySimilarity),
    ("konser tablosunda tek sanatçı ilişkisi vardır ve fazladan SanatciId1 sütunlu eski veritabanı çalışır", ConcertHasSingleArtistRelation),
    ("şifre yazılan her ekranda şifreyi göster butonu vardır", PasswordFieldsCanBeRevealed),
    ("grup adı Türkçe büyük/küçük harf farkıyla ikinci kez açılamaz", GroupNamesCompareWithTurkishCasing),
    ("AI sahne sırası JSON biçiminde istenir ve bölünmüş yanıt bozulmadan birleşir", AiSetlistOrderRequestsJson),
    ("yeni grubun ilk konserinde setlist sütunları oluşur ve kısa başvuru notu uyarı verir", FirstConcertGridAndShortNoteAreHandled),
    ("başka hesapla girilince önceki admin oturumu kapanır", SwitchingAccountEndsAdminSession),
    ("üye girişi üst çubukta görünür ve bağlı grubun paneli tek girişle açılır", MemberSessionOpensOwnGroup),
    ("tablo Türkçe sıralar, süzer ve değerleri biçimler", KontrolDenetimleri.TabloSiralarSuzerVeBicimler),
    ("tabloda kutuyla seçim ve işaretli sütun fare ve klavyeyle çalışır", KontrolDenetimleri.TabloSecimiVeIsaretleriCalisir),
    ("tablo uzun listede klavye ve tekerlekle kayar", KontrolDenetimleri.TabloUzunListedeKayar),
    ("metin, sayı, tarih ve işaret alanları değerleri doğrular", KontrolDenetimleri.AlanlarDegerleriDogrular),
    ("takvim ve açılır listeden seçim yapılır", KontrolDenetimleri.TakvimVeListedenSecilir),
    ("sekmeler ve kaydırılan alan küçük pencerede de çalışır", KontrolDenetimleri.SekmelerVeKaydirmaCalisir),
    ("setlist PDF ve Excel dosyaları Türkçe karakterleri korur", KontrolDenetimleri.SetlistPdfVeExcelTurkceYazar),
    ("QR kodu ve bütün simgeler çizilir", KontrolDenetimleri.QrVeSimgelerUretilir)
};

var selectedChecks = args.Length == 0
    ? checks
    : checks.Where(check => args.Any(filter => check.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))).ToArray();
if (selectedChecks.Length == 0)
{
    Console.Error.WriteLine($"Bu süzgeçle eşleşen regresyon kontrolü yok: {string.Join(", ", args)}");
    return 2;
}

var failed = 0;
foreach (var check in selectedChecks)
{
    try
    {
        await check.Run();
        Console.WriteLine($"PASS  {check.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.Error.WriteLine($"FAIL  {check.Name}\n      {ex}");
    }
}

Console.WriteLine($"{selectedChecks.Length - failed}/{selectedChecks.Length} regresyon kontrolü geçti.");
return failed == 0 ? 0 : 1;

static async Task VoteSavesAndLocks()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId]);
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync(x => x.BiletId == fixture.TicketId) == 2, "İki oy kaydedilmeliydi.");
    Assert(await db.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(), "Bilet kullanılmış olmalıydı.");
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
}

static async Task ExpiredConcertRejectsVote()
{
    await using var fixture = await Fixture.CreateAsync(concertDate: DateTime.Today.AddDays(-1));
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync() == 0, "Tarihi geçmiş konsere oy yazılmamalıydı.");
}

static async Task ClosedVotingRejectsWithoutConsumingTicket()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var setup = fixture.NewContext())
    {
        var concert = await setup.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.OylamaAcikMi = false;
        await setup.SaveChangesAsync();
    }

    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    await using (var verify = fixture.NewContext())
    {
        Assert(!await verify.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(), "Kapalı oylama bileti tüketmemeliydi.");
        Assert(!await verify.Oylar.AnyAsync(x => x.BiletId == fixture.TicketId), "Kapalı oylamada oy kaydı oluşmamalıydı.");
        var concert = await verify.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.OylamaAcikMi = true;
        await verify.SaveChangesAsync();
    }
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]);
}

static Task VotingWindowUsesInclusiveStartAndExclusiveEnd()
{
    var now = new DateTime(2026, 12, 15, 18, 0, 0, DateTimeKind.Utc);
    var concert = new Konser
    {
        KonserAdi = "Zaman penceresi testi", Mekan = "Test", KonserTarihi = DateTime.Today,
        OylamaBaslangicUtc = now, OylamaBitisUtc = now.AddHours(1)
    };
    Assert(OylamaZamanPenceresi.MesajGetir(concert, now) is null, "Başlangıç anında oy kabul edilmeliydi.");
    Assert(OylamaZamanPenceresi.DurumOzetGetir(concert, now).Contains("Oylama açık"), "Sanatçı paneli açık oylama durumunu göstermeliydi.");
    Assert(OylamaZamanPenceresi.DurumOzetGetir(concert, now.AddMinutes(-1)).Contains("açılacak"), "Başlangıçtan önce panel açılış zamanını göstermeliydi.");
    Assert(OylamaZamanPenceresi.MesajGetir(concert, now.AddHours(1))?.Contains("sona erdi") == true,
        "Bitiş anında oy reddedilmeliydi.");
    Assert(OylamaZamanPenceresi.DurumOzetGetir(concert, now.AddHours(1)).Contains("sona erdi"), "Bitiş sonrasında panel oylamanın kapandığını göstermeliydi.");
    concert.OylamaBaslangicUtc = null;
    concert.OylamaBitisUtc = null;
    Assert(OylamaZamanPenceresi.MesajGetir(concert, now) is null, "Plan tanımlanmamış eski konserler açık kalmalıydı.");
    return Task.CompletedTask;
}

static async Task ScheduledVotingRejectsOutsideWindowWithoutConsumingTicket()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var setup = fixture.NewContext())
    {
        var concert = await setup.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.OylamaBaslangicUtc = DateTime.UtcNow.AddMinutes(5);
        concert.OylamaBitisUtc = DateTime.UtcNow.AddHours(1);
        await setup.SaveChangesAsync();
    }

    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    await using (var verify = fixture.NewContext())
    {
        Assert(!await verify.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(),
            "Başlangıçtan önce bilet tüketilmemeliydi.");
        Assert(!await verify.Oylar.AnyAsync(x => x.BiletId == fixture.TicketId), "Başlangıçtan önce oy kaydı oluşmamalıydı.");
        var concert = await verify.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.OylamaBaslangicUtc = DateTime.UtcNow.AddHours(-2);
        concert.OylamaBitisUtc = DateTime.UtcNow.AddSeconds(-1);
        await verify.SaveChangesAsync();
    }

    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    await using var final = fixture.NewContext();
    Assert(!await final.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(),
        "Bitişten sonra bilet tüketilmemeliydi.");
    Assert(!await final.Oylar.AnyAsync(x => x.BiletId == fixture.TicketId), "Bitişten sonra oy kaydı oluşmamalıydı.");
}

static async Task InvalidTicketRejectsVote()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var ticket = await db.Biletler.SingleAsync(x => x.Id == fixture.TicketId);
        ticket.GecersizMi = true;
        await db.SaveChangesAsync();
    }
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    await using var verify = fixture.NewContext();
    Assert(await verify.Oylar.CountAsync() == 0, "Geçersiz bilet için oy yazılmamalıydı.");
}

static async Task EmptyAndOverLimitVotesAreRejected()
{
    await using var fixture = await Fixture.CreateAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, []));
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId, fixture.SongThreeId]));
    await using var verify = fixture.NewContext();
    Assert(await verify.Oylar.CountAsync() == 0, "Geçersiz seçimlerde oy yazılmamalıydı.");
    Assert(!await verify.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(), "Geçersiz seçim bileti kilitlememeliydi.");
}

static async Task ForeignSongRejectsVote()
{
    await using var fixture = await Fixture.CreateAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => VoteAsync(fixture, fixture.TicketId, [fixture.ForeignSongId]));
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync() == 0, "Başka sanatçının şarkısına oy yazılmamalıydı.");
}

static async Task ConcurrentRequestsHaveSingleWinner()
{
    await using var fixture = await Fixture.CreateAsync();
    async Task<Exception?> Attempt(int songId)
    {
        try
        {
            await VoteAsync(fixture, fixture.TicketId, [songId]);
            return null;
        }
        catch (Exception ex) { return ex; }
    }

    var results = await Task.WhenAll(Attempt(fixture.SongOneId), Attempt(fixture.SongTwoId));
    Assert(results.Count(x => x is null) == 1, "Aynı bilete gelen isteklerden yalnız biri başarılı olmalıydı.");
    var rejected = results.Single(x => x is not null)!;
    Assert(rejected is InvalidOperationException, $"Kaybeden yarış isteği kullanıcı hatasına çevrilmeliydi; ham {rejected.GetType().Name} döndü.");
    Assert(rejected.Message.Contains("Bu biletle daha önce oy kullanılmış", StringComparison.Ordinal) ||
           rejected.Message.Contains("Veritabanı kısa süreliğine meşgul", StringComparison.Ordinal), "Kaybeden istek için açıklayıcı bir mesaj bekleniyordu.");
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync() == 1, "Yalnız kazanan isteğin oyu saklanmalıydı.");
    Assert(await db.Biletler.Where(x => x.Id == fixture.TicketId).Select(x => x.OyKullanildiMi).SingleAsync(), "Kazanan istek bileti kilitlemeliydi.");
}

static async Task DatabaseLockReturnsRetryMessage()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var lockDb = fixture.NewContext();
    await using var writeLock = await lockDb.Database.BeginTransactionAsync();
    await lockDb.Database.ExecuteSqlInterpolatedAsync($"UPDATE Biletler SET SeriNo = SeriNo WHERE Id = {fixture.TicketId}");

    var failure = await CaptureExceptionAsync(() => VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]));
    Assert(failure is InvalidOperationException, $"SQLite kilidi kullanıcı hatasına çevrilmeliydi; {failure?.GetType().Name ?? "başarı"} döndü.");
    Assert(failure!.Message.Contains("Veritabanı kısa süreliğine meşgul", StringComparison.Ordinal), "Kullanıcıya tekrar deneyebileceği söylenmeliydi.");
    Assert(await lockDb.Oylar.CountAsync() == 0, "Kilit nedeniyle başarısız oy yazılmamalıydı.");
}

static async Task DynamicSetlistRanksAndLimitsSongs()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongTwoId]);
    await using var db = fixture.NewContext();
    var concert = await db.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
    var setlist = new SetlistYoneticisi(db).DinamikSetlistGetir(concert);
    Assert(setlist.Count == 2, "İki şarkılık konser limiti uygulanmalıydı.");
    Assert(setlist[0].Id == fixture.SongTwoId, "En çok oy alan şarkı ilk sırada olmalıydı.");
}

static async Task SetlistTiesAndArtistSongChoicesWork()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var concert = await db.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.MaxSetlistSarkiSayisi = 1;
        db.Konserler.Add(new Konser
        {
            KonserAdi = "Önceki konser", Mekan = "Test", KonserTarihi = concert.KonserTarihi.AddDays(-30), SanatciId = fixture.ArtistId
        });
        await db.SaveChangesAsync();
        var pastConcert = await db.Konserler.SingleAsync(x => x.KonserAdi == "Önceki konser");

        var tickets = Enumerable.Range(0, 6).Select(i => new Bilet { SeriNo = $"VOTE-{i:00000}", KonserId = fixture.ConcertId }).ToList();
        var pastTickets = Enumerable.Range(0, 4).Select(i => new Bilet { SeriNo = $"PAST-{i:00000}", KonserId = pastConcert.Id }).ToList();
        db.Biletler.AddRange(tickets);
        db.Biletler.AddRange(pastTickets);
        await db.SaveChangesAsync();

        db.Oylar.AddRange(
            new Oy { BiletId = tickets[0].Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId },
            new Oy { BiletId = tickets[1].Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId },
            new Oy { BiletId = tickets[2].Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongTwoId },
            new Oy { BiletId = tickets[3].Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongTwoId },
            new Oy { BiletId = tickets[4].Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongThreeId },
            new Oy { BiletId = pastTickets[0].Id, KonserId = pastConcert.Id, SarkiId = fixture.SongOneId },
            new Oy { BiletId = pastTickets[1].Id, KonserId = pastConcert.Id, SarkiId = fixture.SongTwoId },
            new Oy { BiletId = pastTickets[2].Id, KonserId = pastConcert.Id, SarkiId = fixture.SongTwoId },
            new Oy { BiletId = pastTickets[3].Id, KonserId = pastConcert.Id, SarkiId = fixture.SongTwoId });
        await db.SaveChangesAsync();

        var manager = new SetlistYoneticisi(db);
        var exactLimit = manager.DinamikSetlistGetir(concert);
        Assert(exactLimit.Count == 1 && exactLimit[0].Id == fixture.SongTwoId, "Eşit güncel oyda geçmişte daha çok oy alan şarkı limit içinde seçilmeliydi.");
        concert.EsitOylarinTamaminiDahilEt = true;
        var expanded = manager.DinamikSetlistGetir(concert);
        Assert(expanded.Select(x => x.Id).SequenceEqual([fixture.SongTwoId, fixture.SongOneId]), "Açık seçenekte cutoff değerindeki tüm 2 oylu şarkılar geçmiş oy sırasıyla eklenmeliydi; 1 oylu şarkı dışarıda kalmalıydı.");

        manager.SarkiTercihiniKaydet(fixture.ConcertId, fixture.SongTwoId, dahil: false);
        var afterExclusion = manager.DinamikSetlistGetir(concert);
        Assert(afterExclusion.Count == 1 && afterExclusion[0].Id == fixture.SongOneId, "Sanatçının elediği şarkı setlistten çıkarılmalı ve sonraki uygun şarkı yerini almalıydı.");
        var candidates = manager.SetlistAdaylariniGetir(concert);
        Assert(candidates.Single(x => x.Sarki.Id == fixture.SongTwoId).Dahil == false, "Sanatçının eleme tercihi tekrar yüklenince de korunmalıydı.");
    }
}

static async Task FinalizedSetlistIsImmutable()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId]);
    int[] before;
    await using (var db = fixture.NewContext())
    {
        var concert = await db.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        before = new SetlistYoneticisi(db).DinamikSetlistGetir(concert).Select(x => x.Id).ToArray();
    }

    await using (var db = fixture.NewContext())
        Assert(await new SetlistKesinlestirmeServisi(db).KesinlestirAsync(fixture.ArtistId, fixture.ConcertId) == before.Length,
            "Kesinleştirme, oy sırasındaki tüm setlist şarkılarını saklamalıydı.");

    await using (var db = fixture.NewContext())
    {
        var concert = await db.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        concert.MaxSetlistSarkiSayisi = 1;
        concert.EsitOylarinTamaminiDahilEt = false;
        await db.SaveChangesAsync();
        Assert(!concert.OylamaAcikMi, "Setlist kesinleşince oylama kapanmalıydı.");
        var after = new SetlistYoneticisi(db).DinamikSetlistGetir(concert).Select(x => x.Id).ToArray();
        Assert(after.SequenceEqual(before), "Limit değişse bile kesinleşmiş setlist sırası ve içeriği değişmemeliydi.");

        var frozen = await db.KesinlesmisSetlistSarkilari.Where(x => x.KonserId == fixture.ConcertId).OrderBy(x => x.Sira).ToListAsync();
        Assert(frozen.Select(x => x.SarkiId).SequenceEqual(before) && frozen.Select(x => x.Sira).SequenceEqual(Enumerable.Range(1, before.Length)),
            "Setlist sıra ve şarkı oy anlık görüntüsüyle saklanmalıydı.");
        await AssertThrowsAsync<InvalidOperationException>(() => new SetlistKesinlestirmeServisi(db).KesinlestirAsync(fixture.ArtistId, fixture.ConcertId));
        await AssertThrowsAsync<InvalidOperationException>(() => new RepertuvarYonetimServisi(db).SarkiBilgisiGuncelleAsync(fixture.ArtistId, fixture.SongOneId, "Ad değişikliği", 200));
        await AssertThrowsAsync<InvalidOperationException>(() => new RepertuvarYonetimServisi(db).SarkiSilAsync(fixture.ArtistId, fixture.SongOneId));

        var lateTicket = new Bilet { SeriNo = "TEST-0002", KonserId = fixture.ConcertId };
        db.Biletler.Add(lateTicket);
        await db.SaveChangesAsync();
        await AssertThrowsAsync<InvalidOperationException>(() => new OyKullanmaServisi(db).OyVerAsync(lateTicket.Id, [fixture.SongThreeId]));
        Assert(!await db.Biletler.Where(x => x.Id == lateTicket.Id).Select(x => x.OyKullanildiMi).SingleAsync(),
            "Setlist kesinleştikten sonra yeni bilet oy hakkı tüketmemeliydi.");
    }
}

static async Task ArtistCanTrackPlayedSongs()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId]);
    await using (var db = fixture.NewContext())
        await new SetlistKesinlestirmeServisi(db).KesinlestirAsync(fixture.ArtistId, fixture.ConcertId);

    int[] frozenOrder;
    int voteCount;
    await using (var db = fixture.NewContext())
    {
        frozenOrder = await db.KesinlesmisSetlistSarkilari.Where(song => song.KonserId == fixture.ConcertId)
            .OrderBy(song => song.Sira).Select(song => song.SarkiId).ToArrayAsync();
        voteCount = await db.Oylar.CountAsync(vote => vote.KonserId == fixture.ConcertId);
    }

    SetlistSahneDurumu stageStatus;
    await using (var db = fixture.NewContext())
        stageStatus = await new SetlistSahneYonetimiServisi(db).CalinmaDurumunuAyarlaAsync(
            fixture.ArtistId, fixture.ConcertId, fixture.SongTwoId, true);

    Assert(stageStatus.CalinanSarkiSayisi == 1 && stageStatus.ToplamSarkiSayisi == frozenOrder.Length,
        "Çalındı işaretlenince sahne ilerlemesi toplam kesin şarkı sayısıyla gösterilmeliydi.");
    await using (var db = fixture.NewContext())
    {
        var setlist = await db.KesinlesmisSetlistSarkilari.Where(song => song.KonserId == fixture.ConcertId)
            .OrderBy(song => song.Sira).ToListAsync();
        Assert(setlist.Select(song => song.SarkiId).SequenceEqual(frozenOrder), "Sahne durumu setlist sırasını değiştirmemeliydi.");
        Assert(await db.Oylar.CountAsync(vote => vote.KonserId == fixture.ConcertId) == voteCount,
            "Sahne ilerlemesi oy geçmişine dokunmamalıydı.");
    }

    await using (var db = fixture.NewContext())
        stageStatus = await new SetlistSahneYonetimiServisi(db).CalinmaDurumunuAyarlaAsync(
            fixture.ArtistId, fixture.ConcertId, fixture.SongTwoId, false);
    Assert(stageStatus.CalinanSarkiSayisi == 0 && stageStatus.SiradakiSarkiAdi is not null,
        "Hatalı işaret geri alınabilmeli ve sıradaki çalınmamış şarkı görünmeliydi.");

    await using (var db = fixture.NewContext())
        await AssertThrowsAsync<InvalidOperationException>(() => new SetlistSahneYonetimiServisi(db)
            .CalinmaDurumunuAyarlaAsync(fixture.ArtistId + 100, fixture.ConcertId, fixture.SongOneId, true));

    await using var unfinalizedFixture = await Fixture.CreateAsync();
    await using var unfinalizedDb = unfinalizedFixture.NewContext();
    await AssertThrowsAsync<InvalidOperationException>(() => new SetlistSahneYonetimiServisi(unfinalizedDb)
        .CalinmaDurumunuAyarlaAsync(unfinalizedFixture.ArtistId, unfinalizedFixture.ConcertId, unfinalizedFixture.SongOneId, true));
}

static async Task EmptySetlistFinalizationRollsBack()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.KonserSarkiTercihleri.AddRange(new[] { fixture.SongOneId, fixture.SongTwoId, fixture.SongThreeId }
        .Select(songId => new KonserSarkiTercihi { KonserId = fixture.ConcertId, SarkiId = songId, SetlisttenCikar = true }));
    await db.SaveChangesAsync();

    await AssertThrowsAsync<InvalidOperationException>(() => new SetlistKesinlestirmeServisi(db).KesinlestirAsync(fixture.ArtistId, fixture.ConcertId));
    Assert(await db.Konserler.Where(x => x.Id == fixture.ConcertId).Select(x => x.OylamaAcikMi).SingleAsync(),
        "Boş setlist hatasında işlem geri alınmalı ve oylama açık kalmalıydı.");
    Assert(!await db.KesinlesmisSetlistSarkilari.AnyAsync(x => x.KonserId == fixture.ConcertId), "Başarısız kesinleştirmede kısmi snapshot kalmamalıydı.");
}

static Task ConcertSetlistLimitIsBounded()
{
    var concert = new Konser { KonserAdi = "Sınır testi", Mekan = "Test", KonserTarihi = DateTime.Today };
    concert.MaxSetlistSarkiSayisi = 1;
    Assert(concert.MaxSetlistSarkiSayisi == 1, "Alt sınır 1 kabul edilmeliydi.");
    concert.MaxSetlistSarkiSayisi = 50;
    Assert(concert.MaxSetlistSarkiSayisi == 50, "Üst sınır 50 kabul edilmeliydi.");
    AssertThrows<ArgumentOutOfRangeException>(() => concert.MaxSetlistSarkiSayisi = 0);
    AssertThrows<ArgumentOutOfRangeException>(() => concert.MaxSetlistSarkiSayisi = 51);
    return Task.CompletedTask;
}

static async Task ArtistPanelServiceUsesRepositoryAndOwnership()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var service = new SanatciPaneliServisi(db);
        Assert(service.SanatciAdiGetir(fixture.ArtistId) == "Test grup", "Sanatçı adı servis üzerinden okunmalıydı.");
        Assert(service.KonserleriGetir(fixture.ArtistId).Select(x => x.Id).SequenceEqual([fixture.ConcertId]),
            "Yalnızca oturum açan sanatçının konserleri listelenmeliydi.");
        Assert(service.KonserBul(fixture.ForeignArtistId, fixture.ConcertId) is null, "Başka sanatçının konseri bulunmamalıydı.");
        Assert(service.RepertuvarGetir(fixture.ArtistId).All(x => x.SanatciId == fixture.ArtistId) &&
               service.RepertuvarGetir(fixture.ArtistId).All(x => x.Id != fixture.ForeignSongId),
            "Repertuvar başka grubun şarkısını içermemeliydi.");
        Assert(service.SarkiBul(fixture.ArtistId, fixture.ForeignSongId) is null, "Başka grubun şarkısı düzenleme için bulunmamalıydı.");

        service.SetlistLimitiniKaydet(fixture.ArtistId, fixture.ConcertId, 7);
        service.EsitOyTercihiniKaydet(fixture.ArtistId, fixture.ConcertId, true);
        service.OylamaAcikliginiAyarla(fixture.ArtistId, fixture.ConcertId, false);
        Assert(!service.SetlistKesinlestiMi(fixture.ConcertId) && service.KesinSetlistGetir(fixture.ConcertId).Count == 0,
            "Kesinleşmemiş konserde sahne listesi boş olmalıydı.");
        Assert(service.BiletIslemGecmisiGetir(fixture.ArtistId, fixture.ConcertId).Count == 0, "Yeni konserde bilet işlem geçmişi boş olmalıydı.");
        AssertThrows<InvalidOperationException>(() => service.SetlistLimitiniKaydet(fixture.ForeignArtistId, fixture.ConcertId, 5));
        AssertThrows<ArgumentOutOfRangeException>(() => service.SetlistLimitiniKaydet(fixture.ArtistId, fixture.ConcertId, 51));
        await AssertThrowsAsync<InvalidOperationException>(() => service.KonserGetirAsync(fixture.ForeignArtistId, fixture.ConcertId));
    }

    await using var verify = fixture.NewContext();
    var saved = await verify.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
    Assert(saved.MaxSetlistSarkiSayisi == 7 && saved.EsitOylarinTamaminiDahilEt && !saved.OylamaAcikMi,
        "Limit, eşit oy tercihi ve oylama durumu veritabanına kaydedilmeliydi.");
    IRepository<Konser> repository = new GenericRepository<Konser>(verify);
    Assert(repository.GetById(fixture.ConcertId)?.KonserAdi == saved.KonserAdi, "GenericRepository kimlikle kayıt bulmalıydı.");
}

static async Task RepertoireAddsOriginalAndCoverSongs()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var service = new RepertuvarYonetimServisi(db);
        var original = service.SarkiEkle(fixture.ArtistId, "  Yeni şarkı ", 245);
        var cover = service.SarkiEkle(fixture.ArtistId, "Cover şarkı", 200, "Eski grup", "Akustik düzenleme");
        Assert(original is OrijinalSarki && cover is CoverSarki, "Cover bilgisi verilince CoverSarki, verilmeyince OrijinalSarki oluşmalıydı.");
        Assert(original.Ad == "Yeni şarkı" && original.Tur == "Rock", "Şarkı adı kırpılmalı ve sanatçının türünü almalıydı.");
        AssertThrows<InvalidOperationException>(() => service.SarkiEkle(fixture.ArtistId, "Eksik cover", 180, "Eski grup", " "));
        AssertThrows<InvalidOperationException>(() => service.SarkiEkle(fixture.ArtistId, " ", 180));
        AssertThrows<InvalidOperationException>(() => service.SarkiEkle(fixture.ArtistId, "Süresiz", 0));
        AssertThrows<InvalidOperationException>(() => service.SarkiEkle(999_999, "Sahipsiz", 180));
    }

    await using var verify = fixture.NewContext();
    var songs = await verify.Sarkilar.AsNoTracking().Where(x => x.SanatciId == fixture.ArtistId).ToListAsync();
    Assert(songs.OfType<CoverSarki>().Any(x => x.Ad == "Cover şarkı" && x.OrijinalSanatci == "Eski grup"),
        "Cover şarkı türüyle birlikte kaydedilmeliydi.");
    Assert(songs.Count(x => x.Ad is "Eksik cover" or "Süresiz") == 0, "Hatalı kayıtlar veritabanına yazılmamalıydı.");
}

static async Task ArtistCanCreateConcert()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var votingStart = DateTime.UtcNow.AddDays(20);
        var votingEnd = votingStart.AddHours(6);
        var concert = await new KonserYonetimServisi(db).KonserOlusturAsync(
            fixture.ArtistId, "  Yaz konseri  ", "  İstanbul Park  ", DateTime.Today.AddDays(90),
            oylamaBaslangicUtc: votingStart, oylamaBitisUtc: votingEnd);
        Assert(concert.Id > 0, "Yeni konser veritabanında kimlik almalıydı.");
        Assert(concert.KonserAdi == "Yaz konseri" && concert.Mekan == "İstanbul Park", "Ad ve mekan boşluklardan arındırılmalıydı.");
        Assert(concert.MaxSetlistSarkiSayisi == 15, "Yeni konser varsayılan 15 şarkı limitiyle başlamalıydı.");
        Assert(concert.OylamaBaslangicUtc == votingStart && concert.OylamaBitisUtc == votingEnd,
            "Planlı başlangıç ve bitiş UTC olarak saklanmalıydı.");
    }

    await using var verify = fixture.NewContext();
    var saved = await verify.Konserler.SingleAsync(x => x.KonserAdi == "Yaz konseri");
    Assert(saved.SanatciId == fixture.ArtistId && saved.KonserTarihi.Date == DateTime.Today.AddDays(90),
        "Konser doğru sanatçıya ve seçilen tarihe kaydedilmeliydi.");
    Assert(saved.OylamaBaslangicUtc.HasValue && saved.OylamaBitisUtc.HasValue, "Planlanan oylama aralığı veritabanında korunmalıydı.");
}

static async Task ArtistCanUpdateVotingWindow()
{
    await using var fixture = await Fixture.CreateAsync();
    var start = DateTime.UtcNow.AddDays(2);
    var end = start.AddHours(3);
    await using (var db = fixture.NewContext())
    {
        var service = new KonserYonetimServisi(db);
        await service.OylamaZamanlariniGuncelleAsync(fixture.ArtistId, fixture.ConcertId, start, end);
        await AssertThrowsAsync<InvalidOperationException>(() =>
            service.OylamaZamanlariniGuncelleAsync(fixture.ArtistId + 999, fixture.ConcertId, start, end));
    }

    await using (var verify = fixture.NewContext())
    {
        var concert = await verify.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
        Assert(concert.OylamaBaslangicUtc == start && concert.OylamaBitisUtc == end,
            "Mevcut konserin oylama saatleri güncellenmeliydi.");
        await new KonserYonetimServisi(verify).OylamaZamanlariniGuncelleAsync(fixture.ArtistId, fixture.ConcertId, null, null);
        concert = await verify.Konserler.AsNoTracking().SingleAsync(x => x.Id == fixture.ConcertId);
        Assert(concert.OylamaBaslangicUtc is null && concert.OylamaBitisUtc is null, "İki alan boş bırakıldığında plan kaldırılabilmeliydi.");
    }

    var localStart = DateTime.Now.AddDays(3);
    var localEnd = localStart.AddHours(2);
    await using (var localTimes = fixture.NewContext())
    {
        await new KonserYonetimServisi(localTimes).OylamaZamanlariniGuncelleAsync(
            fixture.ArtistId, fixture.ConcertId, localStart, localEnd);
        var saved = await localTimes.Konserler.AsNoTracking().SingleAsync(x => x.Id == fixture.ConcertId);
        Assert(saved.OylamaBaslangicUtc?.Ticks == localStart.ToUniversalTime().Ticks &&
               saved.OylamaBitisUtc?.Ticks == localEnd.ToUniversalTime().Ticks,
            "Yerel saatler veritabanına UTC olarak dönüştürülmeliydi.");
    }

    await using (var finalized = fixture.NewContext())
    {
        finalized.KesinlesmisSetlistSarkilari.Add(new KonserSetlistSarki
        {
            KonserId = fixture.ConcertId,
            SarkiId = fixture.SongOneId,
            Sira = 1,
            OySayisi = 0
        });
        await finalized.SaveChangesAsync();
        await AssertThrowsAsync<InvalidOperationException>(() => new KonserYonetimServisi(finalized)
            .OylamaZamanlariniGuncelleAsync(fixture.ArtistId, fixture.ConcertId, start, end));
    }
}

static async Task ConcertCreationValidatesInputs()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var service = new KonserYonetimServisi(db);
    var future = DateTime.Today.AddDays(10);
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(fixture.ArtistId, " ", "Salon", future));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(fixture.ArtistId, "Konser", " ", future));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(fixture.ArtistId, "Konser", "Salon", DateTime.Today.AddDays(-1)));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(fixture.ArtistId, "Konser", "Salon", future, 0));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(fixture.ArtistId, "Konser", "Salon", future, 51));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(
        fixture.ArtistId, "Konser", "Salon", future, oylamaBaslangicUtc: DateTime.UtcNow));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(
        fixture.ArtistId, "Konser", "Salon", future, oylamaBaslangicUtc: future.AddHours(2), oylamaBitisUtc: future.AddHours(1)));
    await AssertThrowsAsync<InvalidOperationException>(() => service.KonserOlusturAsync(0, "Konser", "Salon", future));
    Assert(await db.Konserler.CountAsync() == 1, "Geçersiz konser girişleri hiçbir kayıt oluşturmamalıydı.");
}

static Task VotingSelectionIsBounded()
{
    Assert(!OylamaSecimDurumu.GonderilebilirMi(0, 15), "Boş seçim gönderilememeliydi.");
    Assert(OylamaSecimDurumu.GonderilebilirMi(1, 15), "Tek şarkı seçimi gönderilebilmeliydi.");
    Assert(OylamaSecimDurumu.GonderilebilirMi(15, 15), "Limit kadar seçim gönderilebilmeliydi.");
    Assert(!OylamaSecimDurumu.GonderilebilirMi(16, 15), "Limit üstü seçim gönderilememeliydi.");
    Assert(!OylamaSecimDurumu.GonderilebilirMi(1, 0), "Geçersiz konser limiti gönderime açık olmamalıydı.");
    return Task.CompletedTask;
}

static Task UiUsesOwnControls()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    // UI/Kontroller kendi kontrollerimizi WinForms üzerine kurar; kural ekran kodu içindir.
    var controls = Path.Combine(uiDirectory, "Kontroller") + Path.DirectorySeparatorChar;
    var allSources = Directory.GetFiles(uiDirectory, "*.cs", SearchOption.AllDirectories);
    var sources = allSources.Where(path => !path.StartsWith(controls, StringComparison.OrdinalIgnoreCase)).ToArray();
    var combinedSource = string.Join(Environment.NewLine, sources.Select(File.ReadAllText));
    foreach (var path in allSources.Append(Path.Combine(FindProjectRoot(), "Program.cs")).Append(Path.Combine(FindProjectRoot(), "CalBakalim.csproj")))
        Assert(!File.ReadAllText(path).Contains("DevExpress", StringComparison.OrdinalIgnoreCase), $"{Path.GetFileName(path)} DevExpress'e bağlı kalmamalıydı.");
    Assert(File.ReadAllText(Path.Combine(FindProjectRoot(), "CalBakalim.csproj")).Contains("Include=\"PDFsharp\" Version=\"[6.2.4]\"", StringComparison.Ordinal),
        "PDFsharp MIT lisanslı 6.2.4 sürümünde sabit kalmalıydı (6.5 ve sonrası AGPL/ücretli).");
    var icons = Directory.GetFiles(Path.Combine(controls, "Simgeler"), "*.svg").Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal);
    foreach (Match icon in Regex.Matches(combinedSource, "\"([\\w/%-]+\\.svg)\"", RegexOptions.CultureInvariant))
        Assert(icons.Contains(icon.Groups[1].Value), $"Ekranda kullanılan simge dosyası yok: {icon.Groups[1].Value}");
    var standardControlCreation = new Regex(
        @"\bnew\s+(?:Button|TextBox|DataGridView|Panel|ComboBox|Form)\b",
        RegexOptions.CultureInvariant);

    Assert(!standardControlCreation.IsMatch(combinedSource), "UI kaynaklarında standart WinForms görsel kontrolü oluşturulmamalıydı.");
    Assert(!combinedSource.Contains("TableLayoutPanel", StringComparison.Ordinal) &&
           !combinedSource.Contains("FlowLayoutPanel", StringComparison.Ordinal),
        "UI layout'ları projenin kendi panelleriyle kurulmalıydı.");
    Assert(sources.Where(path => !path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
            .Select(File.ReadAllText)
            .Where(source => Regex.IsMatch(source, @"\bpartial\s+class\s+Frm", RegexOptions.CultureInvariant))
            .All(source => Regex.IsMatch(source, @"partial\s+class\s+Frm\w*\s*:\s*KonserForm\b", RegexOptions.CultureInvariant)),
        "Her ekran KonserForm tabanlı olmalıydı.");
    return Task.CompletedTask;
}

static Task AuthScreensUseResponsiveCenteredLayouts()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var layout = File.ReadAllText(Path.Combine(uiDirectory, "SayfaDuzeni.cs"));
    var main = File.ReadAllText(Path.Combine(uiDirectory, "FrmGiris.Designer.cs"));
    Assert(main.Contains("pageWidth - padding * 2", StringComparison.Ordinal) &&
           main.Contains("homePage.Resize +=", StringComparison.Ordinal) &&
           main.Contains("DeviceDpi / 96f", StringComparison.Ordinal),
        "Ana sayfa kullanılabilir alana ve DPI ölçeğine göre yeniden yerleşmeliydi.");
    Assert(layout.Contains("public static void KimlikDuzeni(", StringComparison.Ordinal) &&
           layout.Contains("host.Resize +=", StringComparison.Ordinal) &&
           layout.Contains("control.DeviceDpi / 96f", StringComparison.Ordinal),
        "Ortak giriş düzeni yeniden boyutlandırmada ve DPI değişiminde ortalanmalıydı.");
    foreach (var file in new[] { "FrmSeyirciGiris.Designer.cs", "FrmSanatciGiris.Designer.cs", "FrmUyeGirisi.cs", "FrmAdminGiris.cs" })
        Assert(File.ReadAllText(Path.Combine(uiDirectory, file)).Contains("SayfaDuzeni.KimlikDuzeni(", StringComparison.Ordinal) &&
               File.ReadAllText(Path.Combine(uiDirectory, file)).Contains("SayfaDuzeni.GorunumYazisi", StringComparison.Ordinal),
            $"{file} ortak giriş düzenini ve aynı büyük başlık yazısını kullanmalıydı.");
    return Task.CompletedTask;
}

static Task ArtistSignupIsRemoved()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var login = File.ReadAllText(Path.Combine(uiDirectory, "FrmSanatciGiris.cs"));
    var designer = File.ReadAllText(Path.Combine(uiDirectory, "FrmSanatciGiris.Designer.cs"));
    Assert(!login.Contains("YeniGrupOlusturAsync", StringComparison.Ordinal) &&
           !designer.Contains("Yeni grup oluştur", StringComparison.Ordinal) &&
           designer.Contains("yönetici tarafından oluşturulur", StringComparison.OrdinalIgnoreCase),
        "Sanatçı girişinden herkese açık grup kayıt akışı kaldırılmalı ve admin provision bilgisi gösterilmeli.");
    return Task.CompletedTask;
}

static Task AudienceLoginRequiresMatchingConcert()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var designer = File.ReadAllText(Path.Combine(uiDirectory, "FrmSeyirciGiris.Designer.cs"));
    var form = File.ReadAllText(Path.Combine(uiDirectory, "FrmSeyirciGiris.cs"));
    Assert(designer.Contains("konserSec = new LookUpEdit", StringComparison.Ordinal) &&
           designer.Contains("Oylaması açık konseri seçin", StringComparison.Ordinal),
        "Seyirci bilet girişi öncesinde oylaması açık konseri seçebilmeliydi.");
    var localChannel = File.ReadAllText(Path.Combine(FindProjectRoot(), "Business", "YerelOyKanali.cs"));
    Assert(form.Contains("OylamaZamanPenceresi.MesajGetir(concert, now) is null", StringComparison.Ordinal) &&
           form.Contains("kanal.BiletDogrulaAsync(selectedConcertId", StringComparison.Ordinal) &&
           localChannel.Contains("ticket.KonserId != konserId", StringComparison.Ordinal),
        "Konser seçicisi yalnızca açık oylamaları göstermeli ve seri numarasının seçili konsere ait olduğunu doğrulamalıydı.");
    Assert(!form.Contains("BiletBulmaServisi", StringComparison.Ordinal),
        "Seyirci girişi bileti doğrudan veritabanından değil IOyKanali üzerinden doğrulamalıydı.");
    return Task.CompletedTask;
}

static async Task LocalVoteChannelValidatesAndVotes()
{
    await using var fixture = await Fixture.CreateAsync();
    var channel = new YerelOyKanali(fixture.Options);
    await AssertThrowsAsync<BiletDogrulanamadiException>(() => channel.BiletDogrulaAsync(fixture.ConcertId + 999, "TEST-0001"));
    await AssertThrowsAsync<BiletDogrulanamadiException>(() => channel.BiletDogrulaAsync(fixture.ConcertId, "YOK-000000"));
    var session = await channel.BiletDogrulaAsync(fixture.ConcertId, " test-0001 ");
    Assert(session.KonserId == fixture.ConcertId && session.SeriNo == "TEST-0001" && !session.YedekKanalKullanildi,
        "Yerel kanal seri numarasını normalleştirip seçili konser için oturum açmalıydı.");
    Assert(session.Sarkilar.Select(song => song.Id).Order().SequenceEqual(new[] { fixture.SongOneId, fixture.SongTwoId, fixture.SongThreeId }.Order()),
        "Oturum yalnızca konserin sanatçısına ait şarkıları içermeliydi.");
    Assert(session.SecimLimiti == 2, "Seçim limiti konserin setlist limitini izlemeliydi.");
    await channel.OyGonderAsync(session, [fixture.SongOneId]);
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync(x => x.BiletId == fixture.TicketId) == 1, "Yerel kanal oyu kaydetmeliydi.");
    await AssertThrowsAsync<BiletDogrulanamadiException>(() => channel.BiletDogrulaAsync(fixture.ConcertId, "TEST-0001"));
    await AssertThrowsAsync<InvalidOperationException>(() => channel.OyGonderAsync(session, [fixture.SongTwoId]));
}

static async Task ApiVoteChannelUsesVoteToken()
{
    var requests = new List<(string Path, string Body)>();
    using var http = new HttpClient(new StubHandler(request =>
    {
        var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        requests.Add((request.RequestUri!.AbsolutePath, body));
        if (request.RequestUri.AbsolutePath == "/api/tickets/validate")
            return JsonResponse(HttpStatusCode.OK,
                "{\"voteToken\":\"TOKEN-1\",\"expiresInSeconds\":600,\"concertId\":7,\"konserAdi\":\"API konseri\",\"artist\":\"API grup\",\"maxSetlistSarkiSayisi\":12," +
                "\"songs\":[{\"id\":2,\"ad\":\"B şarkı\",\"tur\":\"Rock\",\"sureSaniye\":125,\"coverMi\":true},{\"id\":1,\"ad\":\"A şarkı\",\"tur\":\"Pop\",\"sureSaniye\":60,\"coverMi\":false}]}");
        return new HttpResponseMessage(HttpStatusCode.Unauthorized);
    }));
    var channel = new ApiOyKanali(http, new Uri("http://127.0.0.1:5147/"));
    var session = await channel.BiletDogrulaAsync(7, "abc-123456");
    Assert(requests[0].Path == "/api/tickets/validate" && requests[0].Body.Contains("\"concertId\":7", StringComparison.Ordinal) &&
           requests[0].Body.Contains("\"serial\":\"ABC-123456\"", StringComparison.Ordinal),
        "Doğrulama isteği normalleştirilmiş seri numarasını ve seçili konseri göndermeliydi.");
    Assert(session.KanalAdi == "API" && session.Anahtar == "TOKEN-1" && session.KonserAdi == "API konseri" && session.SanatciAdi == "API grup" &&
           session.SecimLimiti == 8 && session.Sarkilar[0].Ad == "A şarkı" && session.Sarkilar[1].CoverMi && session.Sarkilar[1].SureFormatli == "2:05",
        "API yanıtı oy oturumuna eksiksiz aktarılmalıydı.");
    await AssertThrowsAsync<OyOturumuDolduException>(() => channel.OyGonderAsync(session, [1, 1, 2]));
    Assert(requests[1].Path == "/api/votes" && requests[1].Body.Contains("\"voteToken\":\"TOKEN-1\"", StringComparison.Ordinal) &&
           requests[1].Body.Contains("\"songIds\":[1,2]", StringComparison.Ordinal) && !requests[1].Body.Contains("ABC-123456", StringComparison.Ordinal),
        "Oy isteği seri numarası yerine tek kullanımlık belirteci ve tekilleştirilmiş şarkıları göndermeliydi.");
}

static async Task VoteChannelFallsBackOnlyWhenApiUnreachable()
{
    await using var fixture = await Fixture.CreateAsync();
    var local = new YerelOyKanali(fixture.Options);
    using var offline = new HttpClient(new StubHandler(_ => throw new HttpRequestException("bağlantı reddedildi")));
    var fallback = new YedekliOyKanali(new ApiOyKanali(offline, new Uri("http://127.0.0.1:5147/")), local);
    var session = await fallback.BiletDogrulaAsync(fixture.ConcertId, "TEST-0001");
    Assert(session.YedekKanalKullanildi && session.KanalAdi == local.KanalAdi, "API kapalıyken yerel veritabanı oturumu açılmalıydı.");
    await fallback.OyGonderAsync(session, [fixture.SongTwoId]);
    await using (var db = fixture.NewContext())
        Assert(await db.Oylar.CountAsync(x => x.BiletId == fixture.TicketId) == 1, "Yedek kanal oyu yerel veritabanına yazmalıydı.");

    await using var second = await Fixture.CreateAsync();
    using var rejecting = new HttpClient(new StubHandler(_ =>
        JsonResponse(HttpStatusCode.NotFound, "{\"message\":\"Bilet bulunamadı veya kullanılamıyor.\"}")));
    var strict = new YedekliOyKanali(new ApiOyKanali(rejecting, new Uri("http://127.0.0.1:5147/")), new YerelOyKanali(second.Options));
    var error = await CaptureExceptionAsync(() => strict.BiletDogrulaAsync(second.ConcertId, "TEST-0001"));
    Assert(error is BiletDogrulanamadiException && error.Message == "Bilet bulunamadı veya kullanılamıyor.",
        "API bileti reddettiğinde yerel veritabanına geçilmemeli, API mesajı gösterilmeliydi.");
}

static Task BackendTicketValidationChecksConcertAndWindow()
{
    var source = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    var start = source.IndexOf("app.MapPost(\"/api/tickets/validate\"", StringComparison.Ordinal);
    var end = start >= 0 ? source.IndexOf("RequireRateLimiting(\"ticket\")", start, StringComparison.Ordinal) : -1;
    var endpoint = start >= 0 && end > start ? source[start..end] : "";
    Assert(endpoint.Contains("ticket.KonserId != requestedConcertId", StringComparison.Ordinal) &&
           endpoint.Contains("OylamaZamanPenceresi.MesajGetir(ticket.Konser, DateTime.UtcNow) is not null", StringComparison.Ordinal) &&
           endpoint.Contains("concertId = concert.Id", StringComparison.Ordinal) &&
           endpoint.Contains("coverMi = song is CoverSarki", StringComparison.Ordinal),
        "Bilet doğrulama ucu seçili konseri ve oylama saatini kontrol etmeli, konser kimliğini ve kayıt türünü döndürmeliydi.");
    Assert(source.Contains("internal sealed record TicketRequest(string Serial, int? ConcertId = null);", StringComparison.Ordinal),
        "Konser kimliği eski istemcilerle uyumlu olmak için isteğe bağlı kalmalıydı.");
    return Task.CompletedTask;
}

static Task AdminProvisioningUsesOneTimePassword()
{
    var source = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    Assert(source.Contains("RandomNumberGenerator.GetBytes", StringComparison.Ordinal) &&
           source.Contains("ilkGirisSifreDegisimiZorunlu: true", StringComparison.Ordinal) &&
           source.Contains("kurtarilabilirKopyaSakla: false", StringComparison.Ordinal),
        "Backend ilk grup parolasını kriptografik rastgele üretmeli, ilk değişimi zorunlu tutmalı ve çözülebilir kopya tutmamalı.");
    var adminPanel = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmAdminPaneli.cs"));
    Assert(adminPanel.Contains("BackendApiClient.GrupOlusturAsync", StringComparison.Ordinal) &&
           adminPanel.Contains("BackendApiClient.YoneticiOzetiAlAsync", StringComparison.Ordinal),
        "Admin grup oluşturma ve AI işlemlerini istemciden Backend API'ye yönlendirmeli.");
    return Task.CompletedTask;
}

static Task BackendAppliesRequestProtection()
{
    var source = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    var voteStart = source.IndexOf("app.MapPost(\"/api/votes\"", StringComparison.Ordinal);
    var voteEnd = source.IndexOf("app.Run();", voteStart, StringComparison.Ordinal);
    var voteEndpoint = voteStart >= 0 && voteEnd > voteStart ? source[voteStart..voteEnd] : "";
    Assert(source.Contains("RequireRateLimiting(\"login\")", StringComparison.Ordinal) &&
           source.Contains("RequireRateLimiting(\"ticket\")", StringComparison.Ordinal) &&
           source.Contains("options.Limits.MaxRequestBodySize = 2 * 1024 * 1024;", StringComparison.Ordinal) &&
           source.Contains("TicketVoteSession", StringComparison.Ordinal) && voteEndpoint.Contains("request.VoteToken", StringComparison.Ordinal) && !voteEndpoint.Contains("request.Serial", StringComparison.Ordinal) &&
           source.Contains("adminSessions.TryGetValue(token", StringComparison.Ordinal) &&
           source.Contains("KONSERSETLIST_ADMIN_PASSWORD", StringComparison.Ordinal) &&
           source.Contains("MustChangePassword", StringComparison.Ordinal) &&
           source.Contains("UseForwardedHeaders", StringComparison.Ordinal) &&
           source.Contains("/logout", StringComparison.Ordinal),
        "Backend hız / boyut sınırlarını, admin bearer oturumunu, ilk şifre değişimini ve güvenilir proxy çıkışını uygulamalı.");
    return Task.CompletedTask;
}

static Task UiThemeAndSvgIconsAreConsistent()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var theme = File.ReadAllText(Path.Combine(uiDirectory, "UiTheme.cs"));
    var artist = File.ReadAllText(Path.Combine(uiDirectory, "FrmSanatciPaneli.Designer.cs"));
    var main = File.ReadAllText(Path.Combine(uiDirectory, "FrmGiris.Designer.cs"));
    Assert(theme.Contains("BorderStyles.Simple", StringComparison.Ordinal) &&
           theme.Contains("editor.Properties.Appearance.BorderColor = Hairline", StringComparison.Ordinal) &&
           theme.Contains("AppearanceFocused.BorderColor = Primary", StringComparison.Ordinal) &&
           File.ReadAllText(Path.Combine(uiDirectory, "Kontroller", "SekmeControl.cs")).Contains("new(\"Segoe UI\", 10F, FontStyle.Bold)", StringComparison.Ordinal),
        "Editör çerçeveleri ve sekme başlıkları ortak temaya uymalıydı.");
    Assert(artist.Contains("CreateMetricCard(\"OY KULLANAN BİLET\"", StringComparison.Ordinal) &&
           artist.Contains("new Font(\"Segoe UI\", 18F, FontStyle.Bold)", StringComparison.Ordinal) &&
           artist.Contains("var ticketCard = new GlassCardPanel", StringComparison.Ordinal),
        "KPI kartları belirgin olmalı, CSV aktarımı cam kart içinde kalmalıydı.");
    Assert(main.Contains("UiTheme.SetSvgIcon(backBtn", StringComparison.Ordinal) &&
           !main.Contains("UiTheme.SetSvgIcon(seyirciBtn", StringComparison.Ordinal) &&
           !main.Contains("UiTheme.SetSvgIcon(sanatciBtn", StringComparison.Ordinal) &&
           main.Contains("Text = \"Biletinle oy ver\"", StringComparison.Ordinal) &&
           main.Contains("Text = \"Sanatçı girişi\"", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(optimize", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(pdf", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(excel", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(ekle", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(cover", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(biletCsvSablon", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(biletCsvAktar", StringComparison.Ordinal) &&
           artist.Contains("UiTheme.SetSvgIcon(biletIptalCsv", StringComparison.Ordinal),
        "İstenen giriş ve sanatçı eylemleri için SVG ikonları atanmalıydı.");
    return Task.CompletedTask;
}

static Task ThemeSupportsLightAndDarkModes()
{
    var root = FindProjectRoot();
    var theme = File.ReadAllText(Path.Combine(root, "UI", "UiTheme.cs"));
    var profile = File.ReadAllText(Path.Combine(root, "UI", "FrmUyeProfili.cs"));
    var shell = File.ReadAllText(Path.Combine(root, "UI", "FrmGiris.cs"));
    Assert(theme.Contains("ToggleMode()", StringComparison.Ordinal) && theme.Contains("ui-theme.txt", StringComparison.Ordinal) &&
           theme.Contains("Color.FromArgb(44, 47, 51)", StringComparison.Ordinal) && theme.Contains("Color.FromArgb(215, 38, 30)", StringComparison.Ordinal) &&
           shell.Contains("UiTheme.ToggleMode()", StringComparison.Ordinal) && profile.Contains("UiTheme.SetMode(", StringComparison.Ordinal) &&
           theme.Contains("ModeChanged", StringComparison.Ordinal),
        "Kullanıcı açık ve antrasit-kırmızı koyu tema arasında geçebilmeli ve seçimi saklanmalı.");
    return Task.CompletedTask;
}

static Task AiKeyStaysOnServer()
{
    var root = FindProjectRoot();
    var desktopEntry = File.ReadAllText(Path.Combine(root, "Program.cs"));
    var desktopAiClient = File.ReadAllText(Path.Combine(root, "UI", "BackendApiClient.cs"));
    var backend = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs"));
    Assert(!desktopEntry.Contains("GEMINI_API_KEY", StringComparison.Ordinal) && !desktopAiClient.Contains("GEMINI_API_KEY", StringComparison.Ordinal) &&
           backend.Contains("GEMINI_API_KEY", StringComparison.Ordinal) && backend.Contains("MapGroup(\"/api/artist\")", StringComparison.Ordinal) && backend.Contains("ai/setlist-order", StringComparison.Ordinal),
        "Masaüstü AI anahtarını okumamalı; AI isteği anahtarı backend sunucusunda kullanmalı.");
    return Task.CompletedTask;
}

static Task AdminCanReviewCommunityQueues()
{
    var root = FindProjectRoot();
    var adminUi = File.ReadAllText(Path.Combine(root, "UI", "FrmAdminAiInceleme.cs"));
    var client = File.ReadAllText(Path.Combine(root, "UI", "BackendApiClient.cs"));
    var backend = File.ReadAllText(Path.Combine(root, "Backend", "CommunityApi.cs"));
    Assert(adminUi.Contains("Sanatçı / grup başvuruları", StringComparison.Ordinal) &&
           client.Contains("api/admin/community/group-requests", StringComparison.Ordinal) &&
           backend.Contains("group-requests/{id:int}/decision", StringComparison.Ordinal),
        "Admin insan kararıyla sanatçı / grup başvurularını inceleyebilmeli.");
    return Task.CompletedTask;
}

static Task ArtistPanelSupportsVotingWindowEdits()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var designer = File.ReadAllText(Path.Combine(uiDirectory, "FrmSanatciPaneli.Designer.cs"));
    var form = File.ReadAllText(Path.Combine(uiDirectory, "FrmSanatciPaneli.cs"));
    Assert(designer.Contains("oylamaSaatleriKaydet = MakeButton(\"Saatleri kaydet\"", StringComparison.Ordinal) &&
           designer.Contains("oylamaSaatleriVazgec = MakeButton(\"Vazgeç\"", StringComparison.Ordinal) &&
           designer.Contains("oylamaBaslangicDuzenle", StringComparison.Ordinal) &&
           designer.Contains("oylamaBitisDuzenle", StringComparison.Ordinal) &&
           designer.Contains("oylamaDurumLabel", StringComparison.Ordinal),
        "Seçili konser başlangıç ve bitiş saatlerini düzenleme, kaydetme ve geri alma alanlarını göstermeliydi.");
    Assert(form.Contains("OylamaZamanlariniGuncelleAsync", StringComparison.Ordinal) &&
           form.Contains("private void OylamaSaatleriVazgec()", StringComparison.Ordinal) &&
           form.Contains("!_scheduleDirty", StringComparison.Ordinal) &&
           form.Contains("oylamaDurumLabel.Text = votingStatus", StringComparison.Ordinal),
        "Saat kaydetme/geri alma eylemleri bağlı olmalı ve bekleyen değişiklik yenilemede kaybolmamalıydı.");
    return Task.CompletedTask;
}

static Task ArtistPanelShowsTicketAudit()
{
    var root = FindProjectRoot();
    var designer = File.ReadAllText(Path.Combine(root, "UI", "FrmSanatciPaneli.Designer.cs"));
    var form = File.ReadAllText(Path.Combine(root, "UI", "FrmSanatciPaneli.cs"));
    var entity = File.ReadAllText(Path.Combine(root, "Entities", "BiletIslemKaydi.cs"));
    var service = File.ReadAllText(Path.Combine(root, "Business", "SanatciPaneliServisi.cs"));
    Assert(designer.Contains("Bilet işlem geçmişi", StringComparison.Ordinal) &&
           designer.Contains("biletIslemGrid = new GridControl", StringComparison.Ordinal),
        "Sanatçı paneli ayrı bir işlem geçmişi göstermeliydi.");
    Assert(form.Contains("BiletIslemGecmisiGetir(_sanatciId, concertId)", StringComparison.Ordinal) &&
           service.Contains("BiletIslemGecmisiSiniri = 100", StringComparison.Ordinal) &&
           service.Contains("Take(BiletIslemGecmisiSiniri)", StringComparison.Ordinal) &&
           service.Contains("record.SanatciId == sanatciId && record.KonserId == konserId", StringComparison.Ordinal),
        "Geçmiş yalnızca oturum açmış sanatçı ve seçili konser için son 100 kaydı göstermeliydi.");
    Assert(!entity.Contains("SeriNo", StringComparison.Ordinal) &&
           entity.Contains("EslesenBiletSayisi", StringComparison.Ordinal) &&
           entity.Contains("DegisenBiletSayisi", StringComparison.Ordinal),
        "Denetim kaydı seri numarası listesi yerine yalnızca işlem sayılarını saklamalıydı.");
    return Task.CompletedTask;
}

static Task UiStartupUsesModernRendering()
{
    var program = File.ReadAllText(Path.Combine(FindProjectRoot(), "Program.cs"));
    var project = File.ReadAllText(Path.Combine(FindProjectRoot(), "CalBakalim.csproj"));
    var theme = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "UiTheme.cs"));
    Assert(program.Contains("ApplicationConfiguration.Initialize()", StringComparison.Ordinal),
        "Proje dosyasındaki DPI ayarı başlangıçta uygulanmalıydı.");
    Assert(project.Contains("<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>", StringComparison.Ordinal),
        "Farklı ölçekli ekranlarda net görüntü için PerMonitorV2 DPI modu etkin olmalıydı.");
    Assert(theme.Contains("new(\"Segoe UI\", 10F", StringComparison.Ordinal) &&
           theme.Contains("view.RowHeight = 40", StringComparison.Ordinal) &&
           theme.Contains("view.ColumnPanelRowHeight = 44", StringComparison.Ordinal),
        "Ortak tema okunabilir yazı tipini ve grid satır ölçülerini uygulamalıydı.");
    return Task.CompletedTask;
}

static Task ApplicationEnforcesSingleInstance()
{
    var program = File.ReadAllText(Path.Combine(FindProjectRoot(), "Program.cs"));
    var mutex = program.IndexOf("new Mutex(false, InstanceMutexName)", StringComparison.Ordinal);
    var gate = program.IndexOf("instanceMutex.WaitOne(0)", StringComparison.Ordinal);
    var startup = program.IndexOf("SqliteVeritabaniYedeklemeServisi.YedekOlustur", StringComparison.Ordinal);
    var run = program.IndexOf("Application.Run(new FrmGiris(options))", StringComparison.Ordinal);
    Assert(mutex >= 0 && gate > mutex && startup > gate && run > startup,
        "Tek örnek kilidi veritabanı başlangıcından önce alınmalı ve ana ekran açılana kadar tutulmalıydı.");
    Assert(program.Contains("VarOlanPencereyeDon()", StringComparison.Ordinal) &&
           program.Contains("RefreshTicketPdfArgument", StringComparison.Ordinal) &&
           program.Contains("args.Contains(RefreshTicketPdfArgument", StringComparison.Ordinal),
        "İkinci açılış mevcut pencereyi öne almalı; PDF bakım komutu uygulama kilidine takılmamalıydı.");
    return Task.CompletedTask;
}

static Task ZipPackageIsSelfContainedAndClean()
{
    var root = FindProjectRoot();
    var profile = File.ReadAllText(Path.Combine(root, "Properties", "PublishProfiles", "CalBakalim-zip-win-x64.pubxml"));
    Assert(profile.Contains("<RuntimeIdentifier>win-x64</RuntimeIdentifier>", StringComparison.Ordinal) &&
           profile.Contains("<SelfContained>true</SelfContained>", StringComparison.Ordinal),
        "Zip yayın profili .NET çalışma zamanını pakete koymalıydı (win-x64, self-contained).");
    var project = File.ReadAllText(Path.Combine(root, "CalBakalim.csproj"));
    Assert(project.Contains("RuntimeIdentifier=$(RuntimeIdentifier);SelfContained=$(SelfContained)", StringComparison.Ordinal),
        "Paketteki yerel API de aynı çalışma zamanı ayarıyla yayımlanmalıydı.");
    var program = File.ReadAllText(Path.Combine(root, "Program.cs"));
    Assert(program.Contains("new ProcessStartInfo(packagedExe ?? \"dotnet\")", StringComparison.Ordinal) &&
           program.Contains("\"hostfxr.dll\"", StringComparison.Ordinal),
        "Paketli API, bilgisayarda dotnet olmasa da kendi exe'siyle başlamalı; normal derlemede dotnet yolu korunmalıydı.");
    var script = File.ReadAllText(Path.Combine(root, "tools", "paketle.ps1"));
    foreach (var secret in new[] { "'appsettings.json'", "'*.db'", "'Biletler-ve-Sifreler.pdf'", "'.env'" })
        Assert(script.Contains(secret, StringComparison.Ordinal), $"Paketleme betiği {secret} dosyalarını zip'ten ayıklamalıydı.");
    return Task.CompletedTask;
}

static Task GlassCardsScaleWithDpi()
{
    var glassCard = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "GlassCardPanel.cs"));
    Assert(glassCard.Contains("DpiChangedAfterParent", StringComparison.Ordinal) &&
           glassCard.Contains("LogicalCornerRadius * DeviceDpi", StringComparison.Ordinal) &&
           glassCard.Contains("Math.Max(1f, scale)", StringComparison.Ordinal),
        "Glass kart köşesi ve kenarlığı ekran DPI değerine göre yeniden çizilmeliydi.");
    return Task.CompletedTask;
}

static Task AiSetlistOutputStartsCollapsed()
{
    var designer = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSanatciPaneli.Designer.cs"));
    var form = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSanatciPaneli.cs"));
    Assert(Regex.IsMatch(designer, @"output\s*=\s*new MemoEdit[^;]*;\s*output\.Properties\.ReadOnly\s*=\s*true;\s*output\.Properties\.ScrollBars\s*=\s*ScrollBars\.Vertical;\s*output\.Visible\s*=\s*false;", RegexOptions.CultureInvariant) &&
           form.Contains("output.Visible = true", StringComparison.Ordinal),
        "AI açıklaması yalnızca hazır olduğunda görünmeli; ilk açılışta setlist gridini sıkıştırmamalıydı.");
    return Task.CompletedTask;
}

static Task ArtistPanelFitsMainWindow()
{
    var designer = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSanatciPaneli.Designer.cs"));
    var mainDesigner = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmGiris.Designer.cs"));
    static Size ReadMinimumSize(string source)
    {
        var match = Regex.Match(source, @"^\s*MinimumSize\s*=\s*new Size\((\d+),\s*(\d+)\);", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        if (!match.Success) throw new InvalidOperationException("Form minimum boyutu bulunamadı.");
        return new Size(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
    }
    var panelMinimum = ReadMinimumSize(designer);
    var mainMinimum = ReadMinimumSize(mainDesigner);
    // Pencere kenarlığı (~16px), başlık çubuğu (~40px) ve 56px navigasyon şeridi ana pencere minimumundan düşülür.
    Assert(mainDesigner.Contains("Height = 56", StringComparison.Ordinal) &&
           panelMinimum.Width <= mainMinimum.Width - 16 &&
           panelMinimum.Height <= mainMinimum.Height - 40 - 56,
        "Dock edilen sanatçı ekranının minimum ölçüsü ana pencerenin minimum içerik alanına sığmalıydı.");
    return Task.CompletedTask;
}

static Task UiAvoidsUnreadableColorsAndDuplicateButtons()
{
    var ui = Path.Combine(FindProjectRoot(), "UI");
    string Read(string name) => File.ReadAllText(Path.Combine(ui, name));
    var theme = Read("UiTheme.cs");
    Assert(theme.Contains("!plainLabel.Appearance.Options.UseForeColor", StringComparison.Ordinal) &&
           theme.Contains("fixedLabel.Appearance.TextOptions.WordWrap", StringComparison.Ordinal),
        "Renk verilmemiş etiketler tema metin rengini almalı ve sabit boyutlu etiketler kırpılmadan sarmalıydı.");
    Assert(!Read("FrmSeyirciGiris.Designer.cs").Contains("preserve-foreground", StringComparison.Ordinal),
        "Açık temada beyaz zemin üstünde beyaz başlık kalmamalıydı.");
    Assert(!Read("FrmSeyirciOylama.cs").Contains(": Color.White;", StringComparison.Ordinal) &&
           !Read("FrmSeyirciOylama.Designer.cs").Contains("Color.FromArgb(34, 37, 42)", StringComparison.Ordinal),
        "Oylama ekranındaki seçim bilgisi temaya uygun okunur renkler kullanmalıydı.");
    Assert(!Read("FrmAdminPaneli.cs").Contains("Appearance.OddRow.BackColor", StringComparison.Ordinal),
        "Admin tablosu açık temada koyu satır zemini kullanmamalıydı.");
    Assert(!Read("FrmGiris.Designer.cs").Contains("watchVideosBtn", StringComparison.Ordinal) &&
           !Read("FrmUyeProfili.cs").Contains("Text = \"Geri\"", StringComparison.Ordinal) &&
           !Read("FrmAdminAiInceleme.cs").Contains("Text = \"Geri\"", StringComparison.Ordinal),
        "Üst gezinme çubuğundaki geri butonu sayfa içinde tekrarlanmamalıydı.");
    Assert(Read("FrmUyeProfili.cs").Contains("new GrupBasvuruDialog()", StringComparison.Ordinal),
        "Grup başvurusu akışı üyelere bir butonla açılmalıydı.");
    return Task.CompletedTask;
}

static Task VideoFeatureIsRemovedAndToolsAreMoved()
{
    var root = FindProjectRoot();
    var sources = new[] { "UI", "Backend", "Business", "Entities", "Interfaces" }
        .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
        .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    var left = sources.Where(path => File.ReadAllText(path).Contains("video", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).ToArray();
    Assert(left.Length == 0, $"Video kodu veya metni kalmamalıydı: {string.Join(", ", left)}");
    string Read(params string[] parts) => File.ReadAllText(Path.Combine([root, .. parts]));
    var shell = Read("UI", "FrmGiris.cs");
    Assert(Read("UI", "FrmGiris.Designer.cs").Contains("\"Konser asistanına sor\"", StringComparison.Ordinal) && shell.Contains("new KonserAsistaniDialog(session)", StringComparison.Ordinal) &&
           shell.Contains("new FrmUyeGirisi(asistanIcin: true)", StringComparison.Ordinal),
        "Konser asistanı ana sayfadan açılmalı, oturum yoksa önce üye girişini göstermeliydi.");
    Assert(Read("UI", "FrmUyeProfili.cs").Contains("CommunityApiClient.GroupRequestAsync(", StringComparison.Ordinal) && Read("Backend", "CommunityApi.cs").Contains("/api/community/ai/chat", StringComparison.Ordinal),
        "Grup başvurusu Hesabım sayfasında, asistan ucu sunucuda kalmalıydı.");
    return Task.CompletedTask;
}

static async Task OldVideoRowsSurviveRemoval()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    Assert(!await TableExistsAsync(db, "KullaniciVideolari") && await TableExistsAsync(db, "GrupBasvurulari"), "Yeni veritabanında video tablosu oluşmamalı, başvuru tablosu oluşmalıydı.");
    var member = new ToplulukHesabi { Eposta = "eski.uye@example.com", EpostaNorm = "ESKI.UYE@EXAMPLE.COM", SifreHash = "x" };
    var concert = new Konser { SanatciId = fixture.ArtistId, KonserAdi = "Eski konser", Mekan = "Sahne", KonserTarihi = DateTime.Today.AddDays(5), MaxSetlistSarkiSayisi = 2 };
    db.AddRange(member, concert);
    await db.SaveChangesAsync();
    // 1.3.2 ve öncesinin oluşturduğu tablolar.
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE KullaniciVideolari (
            Id INTEGER NOT NULL CONSTRAINT PK_KullaniciVideolari PRIMARY KEY AUTOINCREMENT, BiletId INTEGER NULL, KonserId INTEGER NULL, YukleyenKullaniciId INTEGER NULL, Baslik TEXT NOT NULL,
            CONSTRAINT FK_KullaniciVideolari_Biletler_BiletId FOREIGN KEY (BiletId) REFERENCES Biletler (Id) ON DELETE RESTRICT,
            CONSTRAINT FK_KullaniciVideolari_Konserler_KonserId FOREIGN KEY (KonserId) REFERENCES Konserler (Id) ON DELETE SET NULL,
            CONSTRAINT FK_KullaniciVideolari_ToplulukHesaplari_YukleyenKullaniciId FOREIGN KEY (YukleyenKullaniciId) REFERENCES ToplulukHesaplari (Id) ON DELETE SET NULL);
        CREATE TABLE VideoYorumlari (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, VideoId INTEGER NOT NULL, KullaniciId INTEGER NOT NULL, Icerik TEXT NOT NULL,
            FOREIGN KEY (VideoId) REFERENCES KullaniciVideolari(Id) ON DELETE CASCADE, FOREIGN KEY (KullaniciId) REFERENCES ToplulukHesaplari(Id) ON DELETE CASCADE);
        """);
    await db.Database.ExecuteSqlAsync($"INSERT INTO KullaniciVideolari (KonserId, YukleyenKullaniciId, Baslik) VALUES ({concert.Id}, {member.Id}, 'Eski kayıt')");
    await db.Database.ExecuteSqlAsync($"INSERT INTO VideoYorumlari (VideoId, KullaniciId, Icerik) VALUES (1, {member.Id}, 'Eski yorum')");
    foreach (var version in new[] { 13, 9, 0 })
    {
        await db.Database.ExecuteSqlRawAsync($"PRAGMA user_version = {version}");
        db.EnsureSchemaUpdates();
        Assert(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM KullaniciVideolari WHERE Baslik = 'Eski kayıt' AND KonserId IS NOT NULL").SingleAsync() == 1 &&
               await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM VideoYorumlari").SingleAsync() == 1, $"Sürüm {version} açılışında eski video ve yorum kaydı korunmalıydı.");
    }
    db.Konserler.Remove(concert);
    await db.SaveChangesAsync();
    Assert(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM KullaniciVideolari WHERE KonserId IS NULL").SingleAsync() == 1, "Eski video kaydı konser silmeyi engellememeli ve silinmemeliydi.");
}

static Task SignedInShellHidesSignInLabels()
{
    var shell = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmGiris.cs"));
    var update = shell[shell.IndexOf("private void GirisButonunuGuncelle(", StringComparison.Ordinal)..];
    update = update[..update.IndexOf("private async void GrupPaneliniAc(", StringComparison.Ordinal)];
    Assert(update.Contains("_memberSession is not null || _adminSession is { GecerliMi: true } || AcikSanatciPaneli() is not null", StringComparison.Ordinal) &&
           update.Contains("girisYapildi ? \"Hesap değiştir\" : \"Giriş\"", StringComparison.Ordinal) && update.Contains("girisYapildi ? \"Sanatçı hesabına geç\" : \"Sanatçı girişi\"", StringComparison.Ordinal),
        "Üye, admin veya sanatçı oturumu açıkken giriş yazısı görünmemeliydi.");
    Assert(!File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmGiris.Designer.cs")).Contains("· Giriş", StringComparison.Ordinal), "Pencere başlığı da giriş yazmamalıydı.");
    var show = shell[shell.IndexOf("private void ShowCurrentPage(", StringComparison.Ordinal)..];
    Assert(show[..show.IndexOf("private sealed class", StringComparison.Ordinal)].Contains("GirisButonunuGuncelle();", StringComparison.Ordinal), "Düğmeler her sayfa değişiminde güncellenmeliydi.");
    return Task.CompletedTask;
}

static Task AudienceVoteScreenHasClearHierarchy()
{
    var designer = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSeyirciOylama.Designer.cs"));
    var form = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSeyirciOylama.cs"));
    Assert(designer.Contains("SayfaDuzeni.BaslikBandi(", StringComparison.Ordinal) &&
           designer.Contains("out konserBaslik", StringComparison.Ordinal) &&
           designer.Contains("konserDetay = detail!", StringComparison.Ordinal) &&
           form.Contains("konserBaslik.Text = _oturum.KonserAdi", StringComparison.Ordinal) &&
           form.Contains("konserDetay.Text =", StringComparison.Ordinal),
        "Konser adı, sanatçı/mekan ve seçim limiti ayrı başlık katmanlarında görünmeliydi.");
    return Task.CompletedTask;
}

static Task VoteQrAddressCarriesOnlyConcert()
{
    var url = KonserSetlist.UI.OylamaQrBaglantisi.AdresOlustur(new Uri("http://192.168.1.25:5147/"), 3);
    Assert(url.AbsoluteUri == "http://192.168.1.25:5147/oy/?konser=3", $"QR adresi beklenen biçimde değil: {url.AbsoluteUri}");
    var configured = KonserSetlist.UI.OylamaQrBaglantisi.AdresOlustur(new Uri("https://konser.example.com/cal/?seri=GIZLI#x"), 12);
    Assert(configured.AbsoluteUri == "https://konser.example.com/cal/oy/?konser=12",
        $"Ayarlı kök adresteki sorgu ve parça QR'a taşınmamalıydı: {configured.AbsoluteUri}");
    AssertThrows<ArgumentOutOfRangeException>(() => KonserSetlist.UI.OylamaQrBaglantisi.AdresOlustur(new Uri("http://192.168.1.25:5147/"), 0));
    AssertThrows<ArgumentException>(() => KonserSetlist.UI.OylamaQrBaglantisi.AdresOlustur(new Uri("ftp://192.168.1.25/"), 3));
    AssertThrows<ArgumentException>(() => KonserSetlist.UI.OylamaQrBaglantisi.AdresOlustur(new Uri("http://kullanici:parola@192.168.1.25:5147/"), 3));
    Assert(KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Parse("192.168.43.10")) &&
           KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Parse("10.0.0.4")) &&
           KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Parse("172.20.1.1")) &&
           !KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Parse("172.32.1.1")) &&
           !KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Parse("8.8.8.8")) &&
           !KonserSetlist.UI.OylamaQrBaglantisi.OzelAgAdresiMi(IPAddress.Loopback),
        "Yalnız özel yerel ağ IPv4 adresleri QR için seçilmeliydi.");
    return Task.CompletedTask;
}

static Task DisabledAdminLosesSessionImmediately()
{
    var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    var basla = backend.IndexOf("int? AktifYoneticiId(HttpContext context)", StringComparison.Ordinal);
    var bitis = backend.IndexOf("var admin = app.MapGroup(\"/api/admin\")", basla, StringComparison.Ordinal);
    var yardimci = basla >= 0 && bitis > basla ? backend[basla..bitis] : "";
    Assert(yardimci.Contains("x.Id == session.AdminId && x.EtkinMi", StringComparison.Ordinal),
        "Yönetici oturumu her istekte hesabın hâlâ etkin olduğunu denetlemeliydi.");
    Assert(backend.Contains("AktifYoneticiId(context.HttpContext) is null ? Results.Unauthorized()", StringComparison.Ordinal) &&
           backend.Contains("CommunityApi.Map(app, dbOptions, aiHttpClient, AktifYoneticiId, ", StringComparison.Ordinal),
        "Hem /api/admin hem /api/admin/community uçları aynı etkin hesap denetimini kullanmalıydı.");
    return Task.CompletedTask;
}

static async Task ConcertInputIsValidated()
{
    var bugun = new DateTime(2026, 12, 19);
    Assert(KonserYonetimServisi.KonserBilgisiHatasi("Yaz Konseri", "Harbiye", bugun, 15, bugun) is null &&
           KonserYonetimServisi.KonserBilgisiHatasi("Yaz Konseri", "Harbiye", bugun.AddYears(5), 15, bugun) is null,
        "Bugün ve 5 yıl sonrasına kadar olan geçerli konser kabul edilmeliydi.");
    Assert(KonserYonetimServisi.KonserBilgisiHatasi(new string('a', 121), "Harbiye", bugun, 15, bugun) is not null &&
           KonserYonetimServisi.KonserBilgisiHatasi("Yaz", new string('m', 121), bugun, 15, bugun) is not null &&
           KonserYonetimServisi.KonserBilgisiHatasi(" ", "Harbiye", bugun, 15, bugun) is not null &&
           KonserYonetimServisi.KonserBilgisiHatasi("Yaz", "Harbiye", bugun.AddDays(-1), 15, bugun) is not null &&
           KonserYonetimServisi.KonserBilgisiHatasi("Yaz", "Harbiye", bugun.AddYears(5).AddDays(1), 15, bugun) is not null &&
           KonserYonetimServisi.KonserBilgisiHatasi("Yaz", "Harbiye", bugun, 51, bugun) is not null,
        "Çok uzun ad/mekân, boş ad, geçmiş veya çok ileri tarih ve geçersiz limit reddedilmeliydi.");
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var servis = new KonserYonetimServisi(db);
    var hata = await CaptureExceptionAsync(() =>
        servis.KonserOlusturAsync(fixture.ArtistId, new string('a', 200), "Harbiye", DateTime.Today.AddDays(3)));
    Assert(hata is InvalidOperationException && hata.Message.Contains("120", StringComparison.Ordinal), "Masaüstü servisi de uzun konser adını reddetmeliydi.");
    var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    Assert(backend.Contains("KonserYonetimServisi.KonserBilgisiHatasi(request.Name, request.Venue, request.Date, request.MaxSongs, DateTime.Today)", StringComparison.Ordinal) &&
           backend.Contains("KonserYonetimServisi.EnFazlaTurUzunlugu", StringComparison.Ordinal),
        "API yönetici konser ve grup uçları aynı kuralları kullanmalıydı.");
}

static Task ApiResponsesCarrySecurityHeaders()
{
    var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    var baslik = backend.IndexOf("context.Response.OnStarting(", StringComparison.Ordinal);
    Assert(backend.Contains("options.AddServerHeader = false;", StringComparison.Ordinal), "Server başlığı kapatılmalıydı.");
    Assert(baslik > 0 && baslik < backend.IndexOf("app.MapGet(\"/health\"", StringComparison.Ordinal) &&
           backend.Contains("headers.XContentTypeOptions = \"nosniff\";", StringComparison.Ordinal) &&
           backend.Contains("headers[\"X-Frame-Options\"] = \"DENY\";", StringComparison.Ordinal) &&
           backend.Contains("headers.ContentSecurityPolicy = \"default-src 'none'; frame-ancestors 'none'", StringComparison.Ordinal) &&
           backend.Contains("if (!headers.ContainsKey(\"Content-Security-Policy\"))", StringComparison.Ordinal),
        "JSON ve hata yanıtları da nosniff, çerçeve engeli ve kısıtlı CSP taşımalı; statik sayfa CSP'si ezilmemeliydi.");
    return Task.CompletedTask;
}

static async Task PasswordHashesUseCurrentWorkFactor()
{
    var yeni = SifreOzeti.Uret("Test-Parola-123");
    Assert(yeni.StartsWith("pbkdf2-sha256$600000$", StringComparison.Ordinal) && SifreOzeti.Dogrula("Test-Parola-123", yeni) &&
           !SifreOzeti.YenidenOzetlenmeli(yeni) && AdminHesabiGuvenligi.SifreHashle("Test-Parola-123").StartsWith("pbkdf2-sha256$600000$", StringComparison.Ordinal),
        "Yeni parola özetleri 600.000 turla üretilmeliydi.");
    var salt = RandomNumberGenerator.GetBytes(16);
    var eskiHash = Rfc2898DeriveBytes.Pbkdf2(System.Text.Encoding.UTF8.GetBytes("Eski-Parola-123"), salt, 120_000, HashAlgorithmName.SHA256, 32);
    var eski = $"pbkdf2-sha256$120000${Convert.ToBase64String(salt)}${Convert.ToBase64String(eskiHash)}";
    Assert(SifreOzeti.Dogrula("Eski-Parola-123", eski) && SifreOzeti.YenidenOzetlenmeli(eski) && !SifreOzeti.Dogrula("yanlis", eski),
        "Eski özet doğrulanmalı ve yükseltme gerektiği bilinmeliydi.");
    Assert(!SifreOzeti.Dogrula("x", "pbkdf2-sha256$50000$AAAA$AAAA") && !SifreOzeti.Dogrula("x", "pbkdf2-sha256$99999999$AAAA$AAAA"),
        "Makul aralık dışındaki tur sayıları reddedilmeliydi.");

    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
        await db.Sanatcilar.Where(x => x.Id == fixture.ArtistId).ExecuteUpdateAsync(u => u.SetProperty(x => x.SifreHash, eski));
    await using (var db = fixture.NewContext())
    {
        var sonuc = await new SanatciGirisServisi(db).GirisDogrulaAsync(fixture.ArtistId, "Eski-Parola-123");
        Assert(sonuc.Basarili, "Eski özetli hesap doğru parolayla girebilmeliydi.");
    }
    await using (var db = fixture.NewContext())
    {
        var kayitli = await db.Sanatcilar.AsNoTracking().Where(x => x.Id == fixture.ArtistId).Select(x => x.SifreHash).SingleAsync();
        Assert(kayitli.StartsWith("pbkdf2-sha256$600000$", StringComparison.Ordinal) && SifreOzeti.Dogrula("Eski-Parola-123", kayitli),
            "Başarılı girişten sonra özet 600.000 tura yükseltilmeliydi.");
    }
    var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    var community = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "CommunityApi.cs"));
    Assert(backend.Contains("AdminHesabiGuvenligi.YenidenOzetlenmeli(account.SifreHash)", StringComparison.Ordinal) &&
           community.Contains("AdminHesabiGuvenligi.YenidenOzetlenmeli(member.SifreHash)", StringComparison.Ordinal),
        "Yönetici ve üye girişleri de eski özeti yükseltmeliydi.");
}

static Task SecurityLogMasksAndRotates()
{
    var klasor = Path.Combine(Path.GetTempPath(), "konser-guvenlik-" + Guid.NewGuid().ToString("N"));
    try
    {
        var simdi = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        var gunluk = new GuvenlikGunlugu(klasor, () => simdi);
        Directory.CreateDirectory(gunluk.Klasor);
        var eski = Path.Combine(gunluk.Klasor, "guvenlik-20261101.log");
        File.WriteAllText(eski, "{}\n");
        gunluk.Yaz(GuvenlikGunlugu.BasarisizGiris, "admin:ornek@alan.com", "127.0.0.1", "/api/admin/login");
        gunluk.Yaz(GuvenlikGunlugu.BasarisizGiris, "uye:GizliParola123", "127.0.0.1", "/api/members/login");
        gunluk.Yaz(GuvenlikGunlugu.KilitliHesap, "admin:ornek@alan.com", "127.0.0.1", "/api/admin/login");
        gunluk.Yaz(GuvenlikGunlugu.BasariliGiris, "sanatci#7", "127.0.0.1", "/api/artists/login");
        var metin = File.ReadAllText(Path.Combine(gunluk.Klasor, "guvenlik-20261219.log"));
        Assert(metin.Contains("admin:o***@alan.com", StringComparison.Ordinal) && !metin.Contains("ornek@", StringComparison.Ordinal) &&
               !metin.Contains("GizliParola123", StringComparison.Ordinal) && metin.Contains("uye:G***", StringComparison.Ordinal) &&
               metin.Contains("sanatci#7", StringComparison.Ordinal),
            "Günlükte e-posta maskelenmeli, kutuya yazılmış olası parola hiç görünmemeliydi.");
        Assert(!File.Exists(eski), "30 günden eski güvenlik günlüğü silinmeliydi.");
        var ozet = gunluk.Ozet(TimeSpan.FromHours(24));
        Assert(ozet.BasarisizGiris == 2 && ozet.KilitliHesapDenemesi == 1 && ozet.UyariGerekli && ozet.SonOlaylar.All(x => x.Olay != GuvenlikGunlugu.BasariliGiris),
            "Özet son 24 saatin başarısız ve kilitli denemelerini saymalı ve uyarı vermeliydi.");
        Assert(GuvenlikGunlugu.HesabiMaskele("admin:") == "admin:(boş)" && GuvenlikGunlugu.HesabiMaskele(null) is null,
            "Boş hesap değeri güvenle yazılmalıydı.");
        var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
        Assert(backend.IndexOf("guvenlikGunlugu.Yaz(GuvenlikGunlugu.HizSiniri", StringComparison.Ordinal) is > 0 and var yazim &&
               yazim < backend.IndexOf("app.UseRateLimiter();", StringComparison.Ordinal) &&
               backend.Contains("admin.MapGet(\"/security-summary\"", StringComparison.Ordinal),
            "API güvenlik olaylarını hız sınırından önce yakalamalı ve özeti yalnız yönetici ucunda vermeliydi.");
    }
    finally
    {
        if (Directory.Exists(klasor)) Directory.Delete(klasor, recursive: true);
    }
    return Task.CompletedTask;
}

static Task LocalApiIdentityIsVerified()
{
    var anahtar = YerelApiKimligi.AnahtarUret();
    var baskaAnahtar = YerelApiKimligi.AnahtarUret();
    var meydan = YerelApiKimligi.MeydanOkumaUret();
    Assert(anahtar.Length == 64 && anahtar != baskaAnahtar, "Her oturum için 256 bitlik farklı anahtar üretilmeliydi.");
    var kanit = YerelApiKimligi.KanitHesapla(anahtar, meydan);
    Assert(YerelApiKimligi.KanitGecerli(anahtar, meydan, kanit) && YerelApiKimligi.KanitGecerli(anahtar, meydan, kanit.ToLowerInvariant()),
        "Doğru anahtarla üretilen kanıt kabul edilmeliydi.");
    Assert(!YerelApiKimligi.KanitGecerli(baskaAnahtar, meydan, kanit) && !YerelApiKimligi.KanitGecerli(anahtar, YerelApiKimligi.MeydanOkumaUret(), kanit) &&
           !YerelApiKimligi.KanitGecerli(anahtar, meydan, null) && !YerelApiKimligi.KanitGecerli(anahtar, meydan, ""),
        "Anahtarı bilmeyen sunucunun kanıtı ya da eski bir kanıt reddedilmeliydi.");
    Assert(YerelApiKimligi.MeydanOkumaGecerli(meydan) && !YerelApiKimligi.MeydanOkumaGecerli("kisa") &&
           !YerelApiKimligi.MeydanOkumaGecerli("ZZZZZZZZZZZZZZZZZZZZ") && !YerelApiKimligi.MeydanOkumaGecerli(new string('A', 129)),
        "Meydan okuma yalnız makul uzunlukta onaltılık metin olmalıydı.");

    var root = FindProjectRoot();
    var desktop = File.ReadAllText(Path.Combine(root, "Program.cs"));
    var backend = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs"));
    Assert(desktop.Contains("KimligiDogrula(uri, kimlikAnahtari)", StringComparison.Ordinal) &&
           desktop.Contains("start.Environment[YerelApiKimligi.AnahtarOrtamDegiskeni] = kimlikAnahtari;", StringComparison.Ordinal) &&
           desktop.Contains("if (acikAyar is not null) return new YerelApiYonetici(null);", StringComparison.Ordinal) &&
           desktop.Contains("YerelApiGuveni.Engelle();", StringComparison.Ordinal),
        "Masaüstü, portta bulduğu sunucuyu anahtarla doğrulamadan kullanmamalıydı.");
    Assert(!desktop.Contains("if (Erisilebilir(uri)) return new YerelApiYonetici(null);", StringComparison.Ordinal),
        "Portta yanıt veren her sunucuya doğrudan güvenilmemeliydi.");
    foreach (var istemci in new[] { "BackendApiClient.cs", "CommunityApiClient.cs" })
        Assert(File.ReadAllText(Path.Combine(root, "UI", istemci)).Contains("return YerelApiGuveni.Denetle(", StringComparison.Ordinal),
            $"{istemci} doğrulanmamış yerel sunucuya istek göndermemeliydi.");
    Assert(backend.Contains("app.MapGet(YerelApiKimligi.KimlikYolu", StringComparison.Ordinal) &&
           backend.Contains("!IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote)", StringComparison.Ordinal),
        "Kimlik ucu yalnız bu bilgisayardan gelen isteklere yanıt vermeliydi.");
    return Task.CompletedTask;
}

static Task LanVotingExposesOnlyAudienceEndpoints()
{
    var root = FindProjectRoot();
    var backend = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs"));
    var desktop = File.ReadAllText(Path.Combine(root, "Program.cs"));
    var allowStart = backend.IndexOf("static bool SeyirciAgYoluIzinli", StringComparison.Ordinal);
    var allowEnd = backend.IndexOf("static bool BiletGecerli", allowStart, StringComparison.Ordinal);
    var allowList = allowStart >= 0 && allowEnd > allowStart ? backend[allowStart..allowEnd] : "";
    Assert(backend.Contains("KONSERSETLIST_SEYIRCI_AGI", StringComparison.Ordinal) &&
           backend.Contains("!IPAddress.IsLoopback(remote) && !SeyirciAgYoluIzinli(context.Request)", StringComparison.Ordinal),
        "Yerel ağ modunda bilgisayar dışından gelen istekler süzülmeliydi.");
    Assert(allowList.Contains("/api/tickets/validate", StringComparison.Ordinal) && allowList.Contains("/api/votes", StringComparison.Ordinal) &&
           !allowList.Contains("/api/admin", StringComparison.Ordinal) && !allowList.Contains("/api/artist", StringComparison.Ordinal) &&
           !allowList.Contains("/api/community", StringComparison.Ordinal) && !allowList.Contains("/api/tickets/ai", StringComparison.Ordinal),
        "Yerel ağa yalnız seyirci oylama uçları açılmalıydı; admin, sanatçı, topluluk ve AI uçları kapalı kalmalıydı.");
    Assert(backend.Contains("request.ConcertId is int requestedConcertId && ticket.KonserId != requestedConcertId", StringComparison.Ordinal),
        "QR'daki konser ile bilet konseri uyuşmazsa doğrulama reddedilmeliydi.");
    Assert(desktop.Contains("start.Environment[\"KONSERSETLIST_SEYIRCI_AGI\"] = \"1\"", StringComparison.Ordinal) &&
           desktop.Contains("start.ArgumentList.Add($\"http://{ip}:{OylamaQrBaglantisi.SeyirciAgPortu}\");", StringComparison.Ordinal),
        "Seyirci ağı sunucusu yalnız süzgeç bayrağıyla ve yerel ağ adresine bağlanarak açılmalıydı.");
    var mainApiStart = desktop.IndexOf("public static YerelApiYonetici? BaslatGerekirse()", StringComparison.Ordinal);
    var mainApiEnd = desktop.IndexOf("internal static ProcessStartInfo? SurecBilgisiOlustur()", mainApiStart, StringComparison.Ordinal);
    var mainApi = mainApiStart >= 0 && mainApiEnd > mainApiStart ? desktop[mainApiStart..mainApiEnd] : "";
    Assert(mainApi.Contains("start.ArgumentList.Add(ApiAddress);", StringComparison.Ordinal) &&
           !mainApi.Contains("0.0.0.0", StringComparison.Ordinal) && !mainApi.Contains("KONSERSETLIST_SEYIRCI_AGI", StringComparison.Ordinal) &&
           !desktop.Contains("0.0.0.0", StringComparison.Ordinal),
        "Ana API her açılışta yalnız 127.0.0.1 adresine bağlanmalı; ağa açılma varsayılan olmamalıydı.");
    var panel = File.ReadAllText(Path.Combine(root, "UI", "FrmSanatciPaneli.cs"));
    var qrStart = panel.IndexOf("private void OylamaQrGoster()", StringComparison.Ordinal);
    var qr = qrStart >= 0 ? panel[qrStart..] : "";
    var onay = qr.IndexOf("MessageBoxButtons.YesNo", StringComparison.Ordinal);
    var ac = qr.IndexOf("SeyirciAgSunucusu.Ac(kokAdres)", StringComparison.Ordinal);
    Assert(onay >= 0 && ac > onay, "Telefonla oylama ağa ancak sanatçı uyarıyı onayladıktan sonra açılmalıydı.");
    return Task.CompletedTask;
}

static Task MobileVotePageUsesOneTimeToken()
{
    var web = Path.Combine(FindProjectRoot(), "Backend", "wwwroot", "oy");
    var html = File.ReadAllText(Path.Combine(web, "index.html"));
    var script = File.ReadAllText(Path.Combine(web, "oy.js"));
    var csproj = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "KonserSetlist.Api.csproj"));
    Assert(!html.Contains("<script>", StringComparison.Ordinal) && !html.Contains("style=", StringComparison.Ordinal) &&
           !html.Contains("http://", StringComparison.Ordinal) && !html.Contains("https://", StringComparison.Ordinal),
        "Sayfa CSP ile uyumlu olmalı: satır içi betik/stil ve dış kaynak kullanmamalıydı.");
    Assert(!script.Contains("localStorage", StringComparison.Ordinal) && !script.Contains("sessionStorage", StringComparison.Ordinal) &&
           !script.Contains("document.cookie", StringComparison.Ordinal) && !script.Contains("innerHTML", StringComparison.Ordinal),
        "Seri numarası tarayıcıda saklanmamalı ve sunucu metni HTML olarak yazılmamalıydı.");
    Assert(script.Contains("\"/api/tickets/validate\"", StringComparison.Ordinal) &&
           script.Contains("\"/api/votes\", { voteToken: belirtec, songIds: secim }", StringComparison.Ordinal) &&
           script.Contains("oyBelirteci = null;", StringComparison.Ordinal),
        "Oy, seri numarası yerine tek kullanımlık belirteçle ve bir kez gönderilmeliydi.");
    Assert(csproj.Contains("wwwroot\\**", StringComparison.Ordinal) && csproj.Contains("CopyToOutputDirectory=\"PreserveNewest\"", StringComparison.Ordinal),
        "Masaüstüyle paketlenen API klasörüne oylama sayfası kopyalanmalıydı.");
    return Task.CompletedTask;
}

static string FindProjectRoot()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "CalBakalim.csproj"))) return directory.FullName;
    throw new DirectoryNotFoundException("Regresyon kontrolleri proje kökünü bulamadı.");
}

static Task DemoSeedIsCompleteAndIdempotent()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "seed.db")}")
            .Options;
        using (var db = new KonserDbContext(options))
        {
            db.Database.EnsureCreated();
            db.EnsureSchemaUpdates();
            KonserDbContext.Seed(db);
        }

        using (var db = new KonserDbContext(options))
        {
            var artistIds = db.Sanatcilar.Select(x => x.Id).ToArray();
            Assert(artistIds.Length == 10, $"10 sanatçı bekleniyordu, {artistIds.Length} bulundu.");
            Assert(db.Sanatcilar.All(x => x.IlkGirisSifreDegisimiZorunlu), "Varsayılan şifreli sanatçı hesapları ilk girişte değişim istemeliydi.");
            Assert(artistIds.All(id => db.Konserler.Count(x => x.SanatciId == id) >= 3), "Her sanatçı için en az üç demo konser bulunmalıydı.");
            var concertIds = db.Konserler.Select(x => x.Id).ToArray();
            Assert(concertIds.Length == 31, $"31 konser bekleniyordu, {concertIds.Length} bulundu.");
            Assert(concertIds.All(id => db.Biletler.Count(x => x.KonserId == id) == 100), "Her demo konserde tam 100 bilet bulunmalıydı.");
            var rollingDemoDates = db.Konserler.Where(concert => concert.KonserAdi.Contains(" Demo Konseri "))
                .Select(concert => concert.KonserTarihi).ToArray();
            Assert(rollingDemoDates.Length == 30 && rollingDemoDates.All(date => date.Date > DateTime.Today && date.DayOfWeek == DayOfWeek.Saturday),
                "Her sanatçının üç zaman aşımına uğramayan demo konseri gelecekteki Cumartesiye planlanmalıydı.");
            Assert(db.Sarkilar.Count() == 438, $"Seed katalogunda 438 tekrarsız şarkı bekleniyordu, {db.Sarkilar.Count()} bulundu.");
            using var durationStream = typeof(OyKullanmaServisi).Assembly
                .GetManifestResourceStream("KonserSetlist.DataAccess.SarkiSureleri.json");
            Assert(durationStream is not null, "Gömülü şarkı süreleri kaynağı bulunamadı.");
            using var durationDocument = JsonDocument.Parse(durationStream!);
            var expectedDurations = durationDocument.RootElement.EnumerateArray().ToDictionary(
                item => (Artist: item.GetProperty("artist").GetString()!, Title: item.GetProperty("title").GetString()!),
                item => item.GetProperty("duration").GetInt32());
            var seededSongs = db.Sarkilar.Include(song => song.Sanatci).ToArray();
            Assert(seededSongs.All(song => expectedDurations.TryGetValue((song.Sanatci!.Ad, song.Ad), out var duration) && duration == song.SureSaniye),
                "Seed edilen her katalog şarkısının süresi kaynak dosyadaki sanatçı/şarkı kaydıyla eşleşmeliydi.");
            Assert(db.Sarkilar.OfType<CoverSarki>().Count() == 5, "Cover ve orijinal türlerinden beş kayıt cover olarak eşlenmeliydi.");
            var before = (Artists: db.Sanatcilar.Count(), Concerts: db.Konserler.Count(), Tickets: db.Biletler.Count(), Songs: db.Sarkilar.Count());
            KonserDbContext.Seed(db);
            var after = (Artists: db.Sanatcilar.Count(), Concerts: db.Konserler.Count(), Tickets: db.Biletler.Count(), Songs: db.Sarkilar.Count());
            Assert(before == after, "Seed'in ikinci çalışması kayıt çoğaltmamalıydı.");
        }
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static Task DemoSeedLeavesRealConcertsWithoutTickets()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "real-concert-seed.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        KonserDbContext.Seed(db);

        var artistId = db.Sanatcilar.OrderBy(artist => artist.Id).Select(artist => artist.Id).First();
        var realConcert = new Konser
        {
            KonserAdi = "Gerçek Etkinlik",
            Mekan = "Etkinlik Salonu",
            KonserTarihi = DateTime.Today.AddDays(60),
            SanatciId = artistId
        };
        db.Konserler.Add(realConcert);
        db.SaveChanges();

        // Startup calls Seed, which invokes the same ticket seeder used by the new-group flow.
        KonserDbContext.Seed(db);

        Assert(db.Biletler.Count(ticket => ticket.KonserId == realConcert.Id) == 0,
            "Bilet sağlayıcı CSV'si beklenen gerçek konsere seed kaynaklı bilet eklenmemeliydi.");
        Assert(db.Biletler.Count(ticket => ticket.KonserId != realConcert.Id) == 3 * 10 * 100 + 100,
            "Mevcut 30 demo konser ve eski Çilekeş demo konserinin biletleri korunmalıydı.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static async Task ExpiredDemoConcertRenewsWithoutVoteHistory()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "demo-renewal.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        KonserDbContext.Seed(db);

        var renewableConcert = db.Konserler.Single(concert => concert.KonserAdi == "Çilekeş Demo Konseri 1");
        renewableConcert.KonserTarihi = DateTime.Today.AddDays(-1);
        db.SaveChanges();
        var oldSerials = db.Biletler.Where(ticket => ticket.KonserId == renewableConcert.Id)
            .Select(ticket => ticket.SeriNo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert(oldSerials.Count == 100, "Süre sonunda yenilenecek demo biletleri mevcut olmalıydı.");

        var protectedConcert = db.Konserler.Single(concert => concert.KonserAdi == "Çilekeş Demo Konseri 2");
        protectedConcert.KonserTarihi = DateTime.Today.AddDays(-1);
        var protectedTicket = db.Biletler.First(ticket => ticket.KonserId == protectedConcert.Id);
        protectedTicket.OyKullanildiMi = true;
        db.Oylar.Add(new Oy { BiletId = protectedTicket.Id, KonserId = protectedConcert.Id, SarkiId = db.Sarkilar.First(song => song.SanatciId == protectedConcert.SanatciId).Id });
        db.SaveChanges();

        KonserDbContext.Seed(db);

        var renewedConcert = db.Konserler.Single(concert => concert.Id == renewableConcert.Id);
        Assert(renewedConcert.KonserTarihi.Date > DateTime.Today && renewedConcert.KonserTarihi.DayOfWeek == DayOfWeek.Saturday,
            "Oy geçmişi olmayan demo konser ileri tarihli Cumartesiye taşınmalıydı.");
        var renewedTickets = db.Biletler.Where(ticket => ticket.KonserId == renewableConcert.Id).ToList();
        var activeTickets = renewedTickets.Where(ticket => !ticket.GecersizMi).ToList();
        Assert(renewedTickets.Count == 200 && activeTickets.Count == 100,
            "Eski biletler arşivlenmeli ve 100 yeni aktif demo bileti eklenmeliydi.");
        Assert(activeTickets.All(ticket => !oldSerials.Contains(ticket.SeriNo)) &&
               renewedTickets.Count(ticket => ticket.GecersizMi && oldSerials.Contains(ticket.OncekiSeriNo)) == 100,
            "Yenilenen demo seri numaraları eski numaralardan farklı olmalı ve eski numaralar arşivde kalmalıydı.");
        Assert(db.Konserler.Single(concert => concert.Id == protectedConcert.Id).KonserTarihi.Date < DateTime.Today &&
               db.Biletler.Count(ticket => ticket.KonserId == protectedConcert.Id && !ticket.GecersizMi) == 100,
            "Oy geçmişi bulunan demo konser tarih/oy ilişkisi korunmalı, otomatik yenilenmemeliydi.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
}

static Task DatabaseBackupIsConsistentAndRotates()
{
    var directory = Path.Combine(AppContext.BaseDirectory, "backup-checks", Guid.NewGuid().ToString("N"));
    var backupDirectory = directory;
    Directory.CreateDirectory(directory);
    try
    {
        var databasePath = Path.Combine(directory, "konser-setlist.db");
        using (var source = new SqliteConnection($"Data Source={databasePath}"))
        {
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = "CREATE TABLE SnapshotProbe (Value TEXT NOT NULL); INSERT INTO SnapshotProbe VALUES ('önce');";
            command.ExecuteNonQuery();
        }

        var legacyPlaintextBackup = Path.Combine(directory, "konser-setlist-legacy.db");
        File.Copy(databasePath, legacyPlaintextBackup);

        string? first;
        try { first = SqliteVeritabaniYedeklemeServisi.YedekOlustur(databasePath, backupDirectory, 2); }
        catch (Exception ex) { throw new InvalidOperationException("İlk SQLite yedeği oluşturulamadı.", ex); }
        Assert(first is not null && File.Exists(first) && first.EndsWith(".db.enc", StringComparison.Ordinal), "İlk yedek şifreli dosya olarak oluşturulmalıydı.");
        Assert(!File.ReadAllBytes(first!).AsSpan().StartsWith("SQLite format 3"u8), "Yerel yedek dosyası düz SQLite verisi içermemeliydi.");
        Assert(File.Exists(Path.Combine(backupDirectory, "konser-setlist-backup-key.dpapi")), "Yerel yedek anahtarı DPAPI ile korunarak saklanmalıydı.");
        Assert(!File.Exists(legacyPlaintextBackup) && File.Exists(legacyPlaintextBackup + ".enc"), "Eski düz yedek yalnızca şifreli kopyası doğrulandıktan sonra kaldırılmalıydı.");
        var restoredLocalPath = Path.Combine(directory, "local-restored.db");
        SqliteVeritabaniYedeklemeServisi.YedegiGeriYukle(first!, restoredLocalPath, "");
        Assert(ReadSnapshotProbe(restoredLocalPath) == "önce", "Yerel yedek, aynı Windows kullanıcısında geri yüklenebilmeliydi.");

        string second;
        string third;
        using (var source = new SqliteConnection($"Data Source={databasePath}"))
        {
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = "UPDATE SnapshotProbe SET Value = 'ikinci'";
            command.ExecuteNonQuery();
        }
        second = SqliteVeritabaniYedeklemeServisi.YedekOlustur(databasePath, backupDirectory, 2)!;
        using (var source = new SqliteConnection($"Data Source={databasePath}"))
        {
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = "UPDATE SnapshotProbe SET Value = 'üçüncü'";
            command.ExecuteNonQuery();
        }
        third = SqliteVeritabaniYedeklemeServisi.YedekOlustur(databasePath, backupDirectory, 2)!;

        Assert(File.Exists(second) && File.Exists(third), "Döndürme en son iki doğrulanmış yedeği saklamalıydı.");
        Assert(!File.Exists(first), "En eski yedek saklama sınırı aşılınca silinmeliydi.");
        Assert(Directory.GetFiles(backupDirectory, "konser-setlist-*.db.enc").Length == 2, "Yedek klasöründe en fazla iki şifreli yedek kalmalıydı.");
        Assert(SqliteVeritabaniYedeklemeServisi.YedekOlustur(Path.Combine(directory, "missing.db"), backupDirectory) is null,
            "İlk açılışta henüz oluşmamış veritabanı için yedek gerekmemeliydi.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static Task DatabaseBackupCanBeExportedSafely()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var databasePath = Path.Combine(directory, "konser-setlist.db");
        var backupPath = Path.Combine(directory, "external", "konser-setlist-export.ksbackup");
        const string password = "GeceninYedegi-2030!";
        using (var source = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
        {
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = "CREATE TABLE ExportProbe (Value TEXT NOT NULL); INSERT INTO ExportProbe VALUES ('ilk durum');";
            command.ExecuteNonQuery();
        }

        Assert(SqliteVeritabaniYedeklemeServisi.YedegiDisariAktar(databasePath, backupPath, password) == Path.GetFullPath(backupPath),
            "Yedek seçilen tam yola aktarılmalıydı.");
        Assert(!File.ReadAllBytes(backupPath).AsSpan().StartsWith("SQLite format 3"u8), "Dışa aktarılan yedek düz SQLite verisi içermemeliydi.");
        var restoredPath = Path.Combine(directory, "restored.db");
        AssertThrows<CryptographicException>(() => SqliteVeritabaniYedeklemeServisi.YedegiGeriYukle(backupPath, restoredPath, "yanlis-parola-999"));
        Assert(!File.Exists(restoredPath), "Yanlış parola hedefte veritabanı bırakmamalıydı.");
        SqliteVeritabaniYedeklemeServisi.YedegiGeriYukle(backupPath, restoredPath, password);
        Assert(ReadBackupProbe(restoredPath) == "ilk durum", "Doğru parola ile şifreli yedek geri yüklenmeliydi.");

        using (var source = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
        {
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = "UPDATE ExportProbe SET Value = 'güncel durum'";
            command.ExecuteNonQuery();
        }
        SqliteVeritabaniYedeklemeServisi.YedegiDisariAktar(databasePath, backupPath, password);
        var refreshedPath = Path.Combine(directory, "refreshed.db");
        SqliteVeritabaniYedeklemeServisi.YedegiGeriYukle(backupPath, refreshedPath, password);
        Assert(ReadBackupProbe(refreshedPath) == "güncel durum", "Var olan yedek yeni tutarlı kopyayla değiştirilebilmeliydi.");
        AssertThrows<InvalidOperationException>(() => SqliteVeritabaniYedeklemeServisi.YedegiDisariAktar(databasePath, databasePath, password));
        Assert(ReadBackupProbe(databasePath) == "güncel durum", "Açık uygulama veritabanının üzerine yedek yazılmamalıydı.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static string ReadBackupProbe(string databasePath)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT Value FROM ExportProbe";
    return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
}

static string ReadSnapshotProbe(string databasePath)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT Value FROM SnapshotProbe";
    return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
}

static Task BackupExportIsAvailableFromAdmin()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var homeDesigner = File.ReadAllText(Path.Combine(uiDirectory, "FrmGiris.Designer.cs"));
    var adminPanel = File.ReadAllText(Path.Combine(uiDirectory, "FrmAdminPaneli.cs"));
    Assert(!homeDesigner.Contains("Şifreli yedek", StringComparison.Ordinal) &&
           adminPanel.Contains("\"Şifreli yedek\"", StringComparison.Ordinal) &&
           adminPanel.Contains("YedegiDisariAktar", StringComparison.Ordinal) &&
           adminPanel.Contains("bilet seri numaraları ve hesap bilgileri", StringComparison.Ordinal) &&
           adminPanel.Contains("YedekSifreDialog", StringComparison.Ordinal),
        "Şifreli yedek yalnız admin panelinden, mevcut uyarı/parola akışıyla dışa aktarılmalıydı.");
    return Task.CompletedTask;
}

static Task AdminCanAddAdminsAndReviewAiFlags()
{
    var uiDirectory = Path.Combine(FindProjectRoot(), "UI");
    var panel = File.ReadAllText(Path.Combine(uiDirectory, "FrmAdminPaneli.cs"));
    var accountUi = File.ReadAllText(Path.Combine(uiDirectory, "FrmAdminHesapYonetimi.cs"));
    var review = File.ReadAllText(Path.Combine(uiDirectory, "FrmAdminAiInceleme.cs"));
    var client = File.ReadAllText(Path.Combine(uiDirectory, "BackendApiClient.cs"));
    var api = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs"));
    Assert(panel.Contains("Hesaplar ve başvurular", StringComparison.Ordinal) && panel.Contains("FrmAdminHesapYonetimi", StringComparison.Ordinal) && panel.Contains("FrmAdminAiInceleme", StringComparison.Ordinal), "Hesap yönetimi ve AI inceleme sayfası admin panelinden açılmalıydı.");
    Assert(accountUi.Contains("AdminHesabiOlusturAsync", StringComparison.Ordinal) && accountUi.Contains("AdminlariGetirAsync", StringComparison.Ordinal) &&
           accountUi.Contains("ToplulukUyeleriniGetirAsync", StringComparison.Ordinal) && accountUi.Contains("ToplulukUyesiniSanatciyaAtaAsync", StringComparison.Ordinal) &&
           accountUi.Contains("GrupBasvurusuKarariVerAsync", StringComparison.Ordinal), "Adminler, kayıtlı e-postalar, sanatçı ataması ve başvurular genel hesap yönetiminden yönetilebilmeli.");
    Assert(review.Contains("DecideGroupRequestAsync", StringComparison.Ordinal) && review.Contains("insan admin", StringComparison.Ordinal) && review.Contains("AnalyzeVotesAsync", StringComparison.Ordinal), "AI bulguları insan inceleme/kararı ve oy örüntüsü sayfasında bulunmalıydı.");
    Assert(client.Contains("AdminHesabiOlusturAsync", StringComparison.Ordinal) && api.Contains("admin.MapPost(\"/admins\"", StringComparison.Ordinal) &&
           api.Contains("admin.MapGet(\"/community/members\"", StringComparison.Ordinal) && api.Contains("admin.MapPut(\"/community/members/{id:int}/artist\"", StringComparison.Ordinal) &&
           api.Contains("member.EpostaNorm != artist.EpostaNorm", StringComparison.Ordinal), "Admin yönetimi ve e-posta eşleşmeli sanatçı ataması backend tarafından doğrulanmalıydı.");
    return Task.CompletedTask;
}

static Task AudienceGetsSimilarSongSuggestions()
{
    var root = FindProjectRoot();
    var audience = File.ReadAllText(Path.Combine(root, "UI", "FrmSeyirciOylama.cs"));
    var api = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs"));
    Assert(audience.Contains("_songAi!.Click += async (_, _) => await BenzerSarkiOnerAsync();", StringComparison.Ordinal) && api.Contains("/api/tickets/ai/song-suggestions", StringComparison.Ordinal),
        "Seyirci benzer şarkı önerisi görünür ve bağlı olmalıydı.");
    return Task.CompletedTask;
}

static Task DatabaseDirectoryCanBeConfigured()
{
    var configured = KonserSetlistKonumlari.VeritabaniDiziniBul("  C:\\TestData\\Concerts  ", "C:\\Users\\Example\\AppData\\Local");
    Assert(configured == Path.GetFullPath("C:\\TestData\\Concerts"), "Ayarlanan veri dizini baş/son boşlukları temizlenip tam yola çevrilmeliydi.");
    var defaultPath = KonserSetlistKonumlari.VeritabaniDiziniBul("  ", "C:\\Users\\Example\\AppData\\Local");
    Assert(defaultPath == Path.GetFullPath("C:\\Users\\Example\\AppData\\Local\\KonserSetlist"), "Dizin ayarı yoksa kullanıcı profilindeki varsayılan yol seçilmeliydi.");
    return Task.CompletedTask;
}

static async Task ApplicationStartupBacksUpBeforeReopen()
{
    var directory = Path.Combine(AppContext.BaseDirectory, "startup-checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var assemblyPath = typeof(KonserDbContext).Assembly.Location;
        await RunStartupAsync(assemblyPath, directory);
        var databasePath = Path.Combine(directory, "konser-setlist.db");
        Assert(File.Exists(databasePath), "Uygulamanın ilk başlangıcı SQLite dosyasını oluşturmalıydı.");
        await RunStartupAsync(assemblyPath, directory);

        var backups = Directory.GetFiles(directory, "konser-setlist-*.db.enc");
        Assert(backups.Length == 1, "İkinci açılışta başlangıçtan önce bir yedek bulunmalıydı.");
        var options = new DbContextOptionsBuilder<KonserDbContext>().UseSqlite($"Data Source={databasePath}").Options;
        await using var db = new KonserDbContext(options);
        Assert(await db.Sanatcilar.CountAsync() == 10, "Gerçek açılış akışı seed sanatçılarını oluşturmalıydı.");
        Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Gerçek açılış şema sürümünü yazmalıydı.");

        Assert(File.ReadAllBytes(backups.Single()).AsSpan().StartsWith("KSLDB001"u8), "Uygulama başlangıcında yedek şifreli formatta oluşturulmalıydı.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
}

static async Task RunStartupAsync(string assemblyPath, string dataDirectory)
{
    var start = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        CreateNoWindow = true,
        WorkingDirectory = Path.GetDirectoryName(assemblyPath)!
    };
    start.ArgumentList.Add(assemblyPath);
    start.ArgumentList.Add("--refresh-ticket-pdf");
    start.Environment[KonserSetlistKonumlari.VeriDiziniOrtamDegiskeni] = dataDirectory;
    using var process = Process.Start(start) ?? throw new InvalidOperationException("Uygulama başlangıç süreci açılamadı.");
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    try { await process.WaitForExitAsync(timeout.Token); }
    catch (OperationCanceledException)
    {
        process.Kill(entireProcessTree: true);
        throw new TimeoutException("Uygulama yalıtılmış veritabanıyla 90 saniyede başlamadı.");
    }
    var standardError = await process.StandardError.ReadToEndAsync();
    var standardOutput = await process.StandardOutput.ReadToEndAsync();
    Assert(process.ExitCode == 0,
        $"Uygulama açılış denemesi başarısız kod döndürdü ({process.ExitCode}).\n{standardError}\n{standardOutput}");
}

static async Task TicketCsvImportsToSelectedConcert()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var imported = await new BiletCsvAktarimServisi(db).CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "\uFEFFSeriNo\r\n real-2027-000001 \r\nREAL-2027-000002\r\n");
    Assert(imported == 2, "İki yetkili seri numarası aktarılmalıydı.");
    var tickets = await db.Biletler.AsNoTracking().Where(x => x.SeriNo.StartsWith("REAL-"))
        .OrderBy(x => x.SeriNo).ToListAsync();
    Assert(tickets.Count == 2 && tickets.All(x => x.KonserId == fixture.ConcertId), "Seriler büyük harfe normalize edilip seçili konsere bağlanmalıydı.");
    var audit = await db.BiletIslemKayitlari.SingleAsync();
    Assert(audit.SanatciId == fixture.ArtistId && audit.KonserId == fixture.ConcertId && audit.IslemTuru == BiletIslemTuru.Aktarim &&
        audit.EslesenBiletSayisi == 2 && audit.DegisenBiletSayisi == 2,
        "Bilet yazımıyla aynı transaction içinde yalnızca özet aktarım kaydı oluşturulmalıydı.");
    Assert(BiletCsvAktarimServisi.CsvSablonu.StartsWith("SeriNo\r\n", StringComparison.Ordinal), "İndirilebilir şablon SeriNo başlığını içermeliydi.");
}

static async Task TicketSerialLengthIsBounded()
{
    AssertThrows<ArgumentException>(() => _ = new Bilet { SeriNo = new string('X', 5) });
    var validMinimum = new Bilet { SeriNo = new string('x', 6) };
    Assert(validMinimum.SeriNo.Length == 6 && validMinimum.SeriNo == new string('X', 6),
        "6 karakterlik seri kabul edilip büyük harfe çevrilmeliydi.");
    AssertThrows<ArgumentException>(() => _ = new Bilet { SeriNo = new string('X', 41) });
    var validBoundary = new Bilet { SeriNo = new string('x', 40) };
    Assert(validBoundary.SeriNo.Length == 40 && validBoundary.SeriNo == new string('X', 40),
        "40 karakterlik seri kabul edilip büyük harfe çevrilmeliydi.");

    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var importer = new BiletCsvAktarimServisi(db);
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, new string('X', 41)));
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, new string('X', 5)));
    Assert(await importer.CsvdenAktarAsync(fixture.ArtistId, fixture.ConcertId, "ABCDEF") == 1,
        "6 karakterlik seri CSV aktarımında kabul edilmeliydi.");
    Assert(await db.Biletler.CountAsync() == 2, "Geçersiz seri eklenmemeli, tek geçerli seri eklenmeliydi.");
}

static Task LegacyDemoPasswordIsRotated()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "default-password.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        // A password an older release published in its source code, first-login change still pending.
        const string publishedPassword = "Cem" + "123";
        var pending = new Sanatci { Ad = "Cem Köksal", Tur = "Rock" };
        pending.SifreBelirle(publishedPassword, ilkGirisSifreDegisimiZorunlu: true);
        // A seeded group that already chose its own password must be left alone.
        var changed = new Sanatci { Ad = "Sakin", Tur = "Rock" };
        changed.SifreBelirle("KendiSecimim-2027");
        db.Sanatcilar.AddRange(pending, changed);
        db.SaveChanges();

        KonserDbContext.Seed(db);
        Assert(!pending.SifreDogrula(publishedPassword), "Kaynak kodda yayımlanmış eski demo şifresi açılışta geçersiz kılınmalıydı.");
        Assert(pending.IlkGirisSifreDegisimiZorunlu, "Yeni rastgele şifre de ilk girişte değiştirilmeliydi.");
        var replacement = pending.SifreyiCoz();
        Assert(replacement is not null && GeneratedDemoPassword().IsMatch(replacement) && pending.SifreDogrula(replacement),
            "Yeni şifre rastgele üretilmeli ve PDF için kullanıcı kapsamında saklanmalıydı.");
        Assert(changed.SifreDogrula("KendiSecimim-2027") && !changed.IlkGirisSifreDegisimiZorunlu,
            "Şifresini değiştirmiş grubun şifresine dokunulmamalıydı.");

        KonserDbContext.Seed(db);
        Assert(pending.SifreyiCoz() == replacement, "Rastgele şifre her açılışta yeniden değişmemeliydi.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static Task DemoPasswordsStayOutOfSourceAndAppFolder()
{
    var root = FindProjectRoot();
    var seed = File.ReadAllText(Path.Combine(root, "DataAccess", "SanatciSifreSeed.cs"));
    Assert(!Regex.IsMatch(seed, "\"[A-Za-zÇçŞşÖöÜüĞğİı]+123\""),
        "Demo grup şifreleri kaynak kodda düz metin olarak bulunmamalıydı.");
    Assert(seed.Contains("RandomNumberGenerator", StringComparison.Ordinal), "Demo grup şifreleri rastgele üretilmeliydi.");
    var program = File.ReadAllText(Path.Combine(root, "Program.cs"));
    Assert(!program.Contains("File.Copy(sharedPdf", StringComparison.Ordinal) &&
           program.Contains("File.Delete(legacyCopy)", StringComparison.Ordinal),
        "Bilet/şifre PDF'i uygulama klasörüne kopyalanmamalı, eski kopya kaldırılmalıydı.");
    return Task.CompletedTask;
}

static Task DemoTicketSerialsAreUnpredictable()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "serials.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        KonserDbContext.Seed(db);
        var serials = db.Biletler.Where(ticket => !ticket.GecersizMi).Select(ticket => ticket.SeriNo).ToList();
        Assert(serials.Count == 3100, $"31 demo konser için 3100 aktif bilet bekleniyordu, {serials.Count} bulundu.");
        var pattern = new Regex("^GS\\d{3}-K\\d{5}-[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}$");
        Assert(serials.All(serial => pattern.IsMatch(serial)), "Her demo seri numarası rastgele 8 karakterlik sonek taşımalıydı.");
        Assert(serials.All(serial => !BiletSeriUretici.TahminEdilebilirDemoSeriMi(serial)), "Hiçbir aktif seri eski sıralı biçimde kalmamalıydı.");
        var suffixes = serials.Select(serial => serial[^9..]).ToList();
        Assert(suffixes.Distinct().Count() == suffixes.Count, "Rastgele sonekler biletler arasında tekrar etmemeliydi.");
        Assert(!db.Biletler.Any(ticket => ticket.SeriNo.StartsWith("CIL-2027-")), "Kaynak kodda sabit yazılı demo seri numarası üretilmemeliydi.");
        var generated = Enumerable.Range(0, 2000).Select(_ => BiletSeriUretici.DemoSeriUret(1, 1)).ToList();
        Assert(generated.Distinct().Count() == generated.Count && generated.All(serial => serial.Length <= 40),
            "Üretici 2000 denemede benzersiz ve 40 karakteri aşmayan seri vermeliydi.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static Task LegacySequentialDemoSerialsAreRotated()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "legacy-serials.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        KonserDbContext.Seed(db);

        var concert = db.Konserler.Single(item => item.KonserAdi == "Çilekeş Demo Konseri 1");
        var tickets = db.Biletler.Where(ticket => ticket.KonserId == concert.Id).OrderBy(ticket => ticket.Id).Take(2).ToList();
        var unusedLegacy = $"GS{concert.SanatciId:000}-K{concert.Id:00000}-B001";
        var usedLegacy = $"GS{concert.SanatciId:000}-K{concert.Id:00000}-B002";
        tickets[0].SeriNo = unusedLegacy;
        tickets[1].SeriNo = usedLegacy;
        tickets[1].OyKullanildiMi = true;
        db.Oylar.Add(new Oy { BiletId = tickets[1].Id, KonserId = concert.Id, SarkiId = db.Sarkilar.First(song => song.SanatciId == concert.SanatciId).Id });
        var realConcert = new Konser { KonserAdi = "Gerçek konser", Mekan = "Ankara", KonserTarihi = DateTime.Today.AddDays(20), SanatciId = concert.SanatciId };
        db.Konserler.Add(realConcert);
        db.SaveChanges();
        var realLegacy = $"GS{concert.SanatciId:000}-K{realConcert.Id:00000}-B001";
        db.Biletler.Add(new Bilet { SeriNo = realLegacy, KonserId = realConcert.Id });
        db.SaveChanges();

        KonserDbContext.Seed(db);

        var archived = db.Biletler.Single(ticket => ticket.Id == tickets[0].Id);
        Assert(archived.GecersizMi && archived.OncekiSeriNo == unusedLegacy && archived.SeriNo.StartsWith("ARSIV-", StringComparison.Ordinal),
            "Kullanılmamış sıralı demo bileti arşivlenip eski numarası açıklama için saklanmalıydı.");
        var used = db.Biletler.Single(ticket => ticket.Id == tickets[1].Id);
        Assert(!used.GecersizMi && used.SeriNo == usedLegacy && db.Oylar.Count(vote => vote.BiletId == used.Id) == 1,
            "Oy kullanılmış bilet ve oyu değişmeden kalmalıydı.");
        Assert(db.Biletler.Count(ticket => ticket.KonserId == concert.Id && !ticket.GecersizMi) == 100,
            "Arşivlenen bilet yerine rastgele seri numaralı yeni bilet eklenmeliydi.");
        Assert(db.Biletler.Any(ticket => ticket.SeriNo == realLegacy && !ticket.GecersizMi),
            "Demo olmayan konserin biletlerine dokunulmamalıydı.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static Task TicketEntryThrottleBacksOff()
{
    var now = new DateTime(2026, 12, 16, 20, 0, 0, DateTimeKind.Utc);
    var limiter = new GirisDenemeSiniri(() => now);
    for (var attempt = 1; attempt < GirisDenemeSiniri.UcretsizDeneme; attempt++)
    {
        limiter.HataKaydet();
        Assert(limiter.KalanBekleme == TimeSpan.Zero, "İlk dört hatalı girişte bekleme olmamalıydı.");
    }
    limiter.HataKaydet();
    Assert(limiter.KalanBekleme == TimeSpan.FromSeconds(30), "Beşinci hatada 30 saniye bekleme başlamalıydı.");
    now = now.AddSeconds(31);
    Assert(limiter.KalanBekleme == TimeSpan.Zero, "Bekleme bitince yeni deneme açılmalıydı.");
    limiter.HataKaydet();
    Assert(limiter.KalanBekleme == TimeSpan.FromSeconds(60), "Sonraki hata beklemeyi ikiye katlamalıydı.");
    for (var i = 0; i < 10; i++) limiter.HataKaydet();
    Assert(limiter.KalanBekleme == TimeSpan.FromMinutes(5), "Bekleme 5 dakikayı aşmamalıydı.");
    limiter.BasariKaydet();
    Assert(limiter.KalanBekleme == TimeSpan.Zero, "Başarılı giriş sayacı sıfırlamalıydı.");
    limiter.HataKaydet();
    Assert(limiter.KalanBekleme == TimeSpan.Zero, "Sıfırlamadan sonra ücretsiz denemeler yeniden başlamalıydı.");
    var form = File.ReadAllText(Path.Combine(FindProjectRoot(), "UI", "FrmSeyirciGiris.cs"));
    Assert(form.Contains("SeriDenemeSiniri.KalanBekleme", StringComparison.Ordinal) &&
           form.Contains("SeriDenemeSiniri.HataKaydet()", StringComparison.Ordinal),
        "Seyirci girişi bilet denemesi sınırını kullanmalıydı.");
    return Task.CompletedTask;
}

static async Task AccountLoginLocksAfterFailures()
{
    await using var fixture = await Fixture.CreateAsync();
    const string password = "Admin-Parolasi-2027";
    var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
    int adminId, memberId;
    await using (var setup = fixture.NewContext())
    {
        var admin = new AdminHesabi { Eposta = "admin@test.local", EpostaNorm = "ADMIN@TEST.LOCAL", SifreHash = AdminHesabiGuvenligi.SifreHashle(password) };
        var member = new ToplulukHesabi { Eposta = "UYE@TEST.LOCAL", EpostaNorm = "UYE@TEST.LOCAL", SifreHash = AdminHesabiGuvenligi.SifreHashle(password) };
        setup.AdminHesaplari.Add(admin);
        setup.ToplulukHesaplari.Add(member);
        await setup.SaveChangesAsync();
        (adminId, memberId) = (admin.Id, member.Id);
    }

    async Task<HesapGirisDurumu> AdminTry(string candidate, DateTime at)
    {
        await using var db = fixture.NewContext();
        var account = await db.AdminHesaplari.AsNoTracking().SingleAsync(x => x.Id == adminId);
        return await HesapGirisKilidi.DogrulaAsync(db.AdminHesaplari, account, () => AdminHesabiGuvenligi.SifreyiDogrula(candidate, account.SifreHash), at);
    }

    for (var attempt = 1; attempt <= HesapGirisKilidi.EnFazlaBasarisizGiris; attempt++)
        Assert(await AdminTry("yanlis-parola", now) == HesapGirisDurumu.HataliSifre, "Kilit oluşana kadar yanlış parola reddedilmeliydi.");
    Assert(await AdminTry(password, now.AddMinutes(1)) == HesapGirisDurumu.Kilitli, "Beş hatadan sonra doğru parola da kilit süresince reddedilmeliydi.");
    Assert(await AdminTry(password, now.AddMinutes(16)) == HesapGirisDurumu.Basarili, "Kilit süresi bitince doğru parola kabul edilmeliydi.");
    await using (var check = fixture.NewContext())
    {
        var admin = await check.AdminHesaplari.SingleAsync(x => x.Id == adminId);
        Assert(admin.BasarisizGirisSayisi == 0 && admin.GirisKilidiBitisUtc is null, "Başarılı giriş sayacı ve kilidi sıfırlamalıydı.");
    }

    // Parallel wrong attempts must still end in a lock (no lost counter updates).
    var attempts = Enumerable.Range(0, 12).Select(async _ =>
    {
        await using var db = fixture.NewContext();
        var member = await db.ToplulukHesaplari.AsNoTracking().SingleAsync(x => x.Id == memberId);
        try { return await HesapGirisKilidi.DogrulaAsync(db.ToplulukHesaplari, member, () => false, now); }
        catch (Microsoft.Data.Sqlite.SqliteException) { return HesapGirisDurumu.Kilitli; }
    });
    await Task.WhenAll(attempts);
    await using (var check = fixture.NewContext())
    {
        var member = await check.ToplulukHesaplari.SingleAsync(x => x.Id == memberId);
        Assert(member.GirisKilidiBitisUtc == now.Add(HesapGirisKilidi.GirisKilitSuresi), "Eşzamanlı yanlış üye girişleri hesabı kilitlemeliydi.");
    }
    await using (var lockedDb = fixture.NewContext())
    {
        var member = await lockedDb.ToplulukHesaplari.AsNoTracking().SingleAsync(x => x.Id == memberId);
        Assert(await HesapGirisKilidi.DogrulaAsync(lockedDb.ToplulukHesaplari, member, () => true, now.AddMinutes(5)) == HesapGirisDurumu.Kilitli,
            "Kilitli üye doğru parolayla da giremememeliydi.");
    }
}

static async Task SchemaVersionThirteenAddsAccountLockout()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.AdminHesaplari.Add(new AdminHesabi { Eposta = "eski@test.local", EpostaNorm = "ESKI@TEST.LOCAL", SifreHash = AdminHesabiGuvenligi.SifreHashle("Eski-Admin-Parola") });
    await db.SaveChangesAsync();
    foreach (var table in new[] { "AdminHesaplari", "ToplulukHesaplari" })
    {
        await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {table} DROP COLUMN GirisKilidiBitisUtc");
        await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {table} DROP COLUMN BasarisizGirisSayisi");
    }
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 12");
    db.EnsureSchemaUpdates();
    foreach (var table in new[] { "AdminHesaplari", "ToplulukHesaplari" })
    {
        var columns = await GetTableColumnsAsync(db, table);
        Assert(columns.Contains("BasarisizGirisSayisi") && columns.Contains("GirisKilidiBitisUtc"), $"{table} tablosuna giriş kilidi alanları eklenmeliydi.");
    }
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 12, 13'e yükseltilmeliydi.");
    await using var reopened = fixture.NewContext();
    Assert(await reopened.AdminHesaplari.AnyAsync(x => x.EpostaNorm == "ESKI@TEST.LOCAL" && x.BasarisizGirisSayisi == 0),
        "Mevcut admin hesabı korunmalı ve sayaç sıfırdan başlamalıydı.");
}

static Task BackendRejectsDisabledMembersAndHidesAccounts()
{
    var root = FindProjectRoot();
    var program = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs"));
    var community = File.ReadAllText(Path.Combine(root, "Backend", "CommunityApi.cs"));
    var memberAuthStart = community.IndexOf("private static async ValueTask<object?> MemberAuth", StringComparison.Ordinal);
    var memberAuth = memberAuthStart >= 0 ? community[memberAuthStart..community.IndexOf("private static int? GetMemberId", memberAuthStart, StringComparison.Ordinal)] : "";
    Assert(memberAuth.Contains("x.EtkinMi", StringComparison.Ordinal), "Üye oturum filtresi devre dışı hesabı reddetmeliydi.");
    Assert(program.Contains("HesapGirisKilidi.DogrulaAsync(db.AdminHesaplari", StringComparison.Ordinal) &&
           community.Contains("HesapGirisKilidi.DogrulaAsync(db.ToplulukHesaplari", StringComparison.Ordinal),
        "Admin ve üye girişi hesap kilidini kullanmalıydı.");
    Assert(program.Contains("AdminHesabiGuvenligi.SahteDogrulamaYap", StringComparison.Ordinal) &&
           community.Contains("AdminHesabiGuvenligi.SahteDogrulamaYap", StringComparison.Ordinal),
        "Bilinmeyen hesapta da aynı maliyette parola kontrolü yapılmalıydı.");
    AdminHesabiGuvenligi.SahteDogrulamaYap("deneme");
    return Task.CompletedTask;
}

static async Task TicketCsvPreviewDoesNotWrite()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var before = await db.Biletler.CountAsync();
    var preview = await new BiletCsvAktarimServisi(db).CsvdenOnizleAsync(
        fixture.ArtistId, fixture.ConcertId, "SeriNo\npreview-2027-000001\nPREVIEW-2027-000002\n");
    Assert(preview.BiletSayisi == 2, "Önizlemede iki bilet sayılmalıydı.");
    Assert(preview.OrnekSeriNolari.SequenceEqual(["PREVIEW-2027-000001", "PREVIEW-2027-000002"]), "Örnekler normalize edilmiş seri numaralarını göstermeliydi.");
    Assert(await db.Biletler.CountAsync() == before, "Önizleme veritabanını değiştirmemeliydi.");
}

static async Task TicketCsvRejectsDuplicatesAtomically()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var importer = new BiletCsvAktarimServisi(db);
    var before = await db.Biletler.CountAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "SeriNo\nNEW-2027-000001\nnew-2027-000001\n"));
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "SeriNo\nNEW-2027-000002\nTEST-0001\n"));
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "SeriNo\nSHORT\n"));
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "SeriNo\nNEW-2027-000003,OTHER\n"));
    Assert(await db.Biletler.CountAsync() == before, "Hatalı ya da tekrarlı dosyadan hiçbir bilet eklenmemeliydi.");
    Assert(await db.BiletIslemKayitlari.CountAsync() == 0, "Reddedilen aktarım başarılı işlem kaydı bırakmamalıydı.");
}

static async Task TicketCsvRejectsArchivedSerial()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Biletler.Add(new Bilet
    {
        SeriNo = "ARCHIVE-CURRENT-1",
        OncekiSeriNo = "PAST-2026-000001",
        GecersizMi = true,
        KonserId = fixture.ConcertId
    });
    await db.SaveChangesAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => new BiletCsvAktarimServisi(db).CsvdenAktarAsync(
        fixture.ArtistId, fixture.ConcertId, "PAST-2026-000001\n"));
    Assert(!await db.Biletler.AnyAsync(x => x.SeriNo == "PAST-2026-000001"), "Arşiv seri yeni aktif bilet olarak eklenmemeliydi.");
}

static async Task TicketCsvChecksConcertOwnershipAndDate()
{
    await using (var fixture = await Fixture.CreateAsync())
    {
        await using var db = fixture.NewContext();
        var otherConcert = new Konser { KonserAdi = "Diğer konser", Mekan = "Test", KonserTarihi = DateTime.Today.AddDays(5), SanatciId = fixture.ForeignArtistId };
        db.Konserler.Add(otherConcert);
        await db.SaveChangesAsync();
        await AssertThrowsAsync<InvalidOperationException>(() => new BiletCsvAktarimServisi(db).CsvdenAktarAsync(
            fixture.ArtistId, otherConcert.Id, "OTHER-2027-000001\n"));
        Assert(!await db.Biletler.AnyAsync(x => x.SeriNo == "OTHER-2027-000001"), "Yetkisiz konser bileti eklenmemeliydi.");
    }

    await using (var fixture = await Fixture.CreateAsync(DateTime.Today.AddDays(-1)))
    await using (var db = fixture.NewContext())
    {
        await AssertThrowsAsync<InvalidOperationException>(() => new BiletCsvAktarimServisi(db).CsvdenAktarAsync(
            fixture.ArtistId, fixture.ConcertId, "PAST-2027-000001\n"));
        Assert(!await db.Biletler.AnyAsync(x => x.SeriNo == "PAST-2027-000001"), "Geçmiş konsere bilet eklenmemeliydi.");
    }
}

static async Task TicketCsvImportsLargeListInChunks()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var csv = "SeriNo\n" + string.Join('\n', Enumerable.Range(1, 600).Select(x => $"BATCH-2027-{x:000000}"));
    var imported = await new BiletCsvAktarimServisi(db).CsvdenAktarAsync(fixture.ArtistId, fixture.ConcertId, csv);
    Assert(imported == 600, "600 biletlik CSV tam aktarılmalıydı.");
    Assert(await db.Biletler.CountAsync(x => x.KonserId == fixture.ConcertId) == 601, "Var olan bilet korunup 600 yeni bilet eklenmeliydi.");
}

static async Task TicketCancellationPreviewDoesNotWrite()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Biletler.Add(new Bilet { SeriNo = "CANCEL-PREVIEW-0001", KonserId = fixture.ConcertId });
    await db.SaveChangesAsync();

    var preview = await new BiletIptalCsvServisi(db).CsvdenOnizleAsync(
        fixture.ArtistId, fixture.ConcertId, "\uFEFFSeriNo\r\ncancel-preview-0001\r\n");
    Assert(preview.EslesenBiletSayisi == 1 && preview.YeniIptalEdilecekBiletSayisi == 1,
        "Önizleme seçili konsere ait bir aktif bileti iptal adayı göstermeliydi.");
    Assert(!await db.Biletler.Where(ticket => ticket.SeriNo == "CANCEL-PREVIEW-0001").Select(ticket => ticket.GecersizMi).SingleAsync(),
        "Önizleme bileti geçersiz kılmamalıydı.");
}

static async Task TicketCancellationPreservesVoteHistory()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var ticket = new Bilet { SeriNo = "CANCEL-KEEP-HISTORY-1", KonserId = fixture.ConcertId, OyKullanildiMi = true };
    db.Biletler.Add(ticket);
    await db.SaveChangesAsync();
    db.Oylar.Add(new Oy { BiletId = ticket.Id, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
    await db.SaveChangesAsync();

    var result = await new BiletIptalCsvServisi(db).CsvdenUygulaAsync(
        fixture.ArtistId, fixture.ConcertId, "CANCEL-KEEP-HISTORY-1\n");
    Assert(result.IptalEdilenBiletSayisi == 1 && result.ZatenGecersizBiletSayisi == 0,
        "Aktif bilet ilk kez iptal edildi olarak raporlanmalıydı.");
    Assert(await db.Biletler.CountAsync(ticket => ticket.SeriNo == "CANCEL-KEEP-HISTORY-1") == 1,
        "İptal edilen bilet kaydı silinmemeliydi.");
    Assert(await db.Biletler.Where(ticket => ticket.SeriNo == "CANCEL-KEEP-HISTORY-1").Select(ticket => ticket.GecersizMi).SingleAsync(),
        "İptal edilen bilet geçersiz olarak işaretlenmeliydi.");
    Assert(await db.Oylar.CountAsync(vote => vote.BiletId == ticket.Id) == 1,
        "İptal edilen biletin önceki oy geçmişi korunmalıydı.");
    var firstAudit = await db.BiletIslemKayitlari.SingleAsync();
    Assert(firstAudit.IslemTuru == BiletIslemTuru.Iptal && firstAudit.EslesenBiletSayisi == 1 && firstAudit.DegisenBiletSayisi == 1,
        "İptal olayı seri numarası toplamadan yalnızca işlem özetini kaydetmeliydi.");

    var repeated = await new BiletIptalCsvServisi(db).CsvdenUygulaAsync(
        fixture.ArtistId, fixture.ConcertId, "CANCEL-KEEP-HISTORY-1\n");
    Assert(repeated.IptalEdilenBiletSayisi == 0 && repeated.ZatenGecersizBiletSayisi == 1,
        "İkinci aktarım idempotent olmalı ve zaten iptal edilmiş bileti bildirmeliydi.");
    var auditHistory = await db.BiletIslemKayitlari.OrderBy(x => x.Id).ToListAsync();
    Assert(auditHistory.Count == 2 && auditHistory[1].EslesenBiletSayisi == 1 && auditHistory[1].DegisenBiletSayisi == 0,
        "Tekrarlanan sağlayıcı dosyası yeni iptal işlemi olmasa da denetim izinde görünmeliydi.");
}

static async Task TicketCancellationRejectsInvalidFiles()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Biletler.Add(new Bilet { SeriNo = "CANCEL-VALID-0001", KonserId = fixture.ConcertId });
    var foreignConcert = new Konser
    {
        KonserAdi = "Başka grubun konseri", Mekan = "Test", KonserTarihi = DateTime.Today.AddDays(3),
        SanatciId = fixture.ForeignArtistId
    };
    db.Konserler.Add(foreignConcert);
    db.Biletler.Add(new Bilet { SeriNo = "CANCEL-FOREIGN-0001", Konser = foreignConcert });
    await db.SaveChangesAsync();
    var service = new BiletIptalCsvServisi(db);

    await AssertThrowsAsync<InvalidOperationException>(() => service.CsvdenUygulaAsync(
        fixture.ArtistId, fixture.ConcertId, "CANCEL-VALID-0001\nCANCEL-MISSING-0001\n"));
    await AssertThrowsAsync<InvalidOperationException>(() => service.CsvdenUygulaAsync(
        fixture.ArtistId, fixture.ConcertId, "CANCEL-VALID-0001\ncancel-valid-0001\n"));
    await AssertThrowsAsync<InvalidOperationException>(() => service.CsvdenUygulaAsync(
        fixture.ArtistId, foreignConcert.Id, "CANCEL-FOREIGN-0001\n"));
    Assert(!await db.Biletler.Where(ticket => ticket.SeriNo == "CANCEL-VALID-0001").Select(ticket => ticket.GecersizMi).SingleAsync(),
        "Hatalı dosyada geçerli eşleşmeler kısmen iptal edilmemeliydi.");
    Assert(await db.BiletIslemKayitlari.CountAsync() == 0, "Reddedilen iptal dosyası başarılı işlem kaydı bırakmamalıydı.");
}

static async Task TicketCsvEnforcesSizeAndRowLimits()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var importer = new BiletCsvAktarimServisi(db);
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenOnizleAsync(
        fixture.ArtistId, fixture.ConcertId, new string('X', BiletCsvAktarimServisi.EnFazlaCsvBoyutuBayt + 1)));
    var tooManyRows = string.Join('\n', Enumerable.Range(1, BiletCsvAktarimServisi.EnFazlaBilet + 1).Select(x => $"LIMIT-2027-{x:000000}"));
    await AssertThrowsAsync<InvalidOperationException>(() => importer.CsvdenOnizleAsync(fixture.ArtistId, fixture.ConcertId, tooManyRows));
    Assert(await db.Biletler.CountAsync() == 1, "Sınırı geçen dosyalarda bilet eklenmemeliydi.");
}

static async Task ConcurrentTicketCsvImportsHaveSingleWinner()
{
    await using var fixture = await Fixture.CreateAsync();
    async Task<(bool Success, string? Error)> ImportAsync()
    {
        await using var db = fixture.NewContext();
        try
        {
            await new BiletCsvAktarimServisi(db).CsvdenAktarAsync(
                fixture.ArtistId, fixture.ConcertId, "RACE-2027-000001\nRACE-2027-000002\n");
            return (true, null);
        }
        catch (InvalidOperationException ex) { return (false, ex.Message); }
    }

    var results = await Task.WhenAll(ImportAsync(), ImportAsync());
    Assert(results.Count(x => x.Success) == 1, "Aynı seri kümesini yalnızca tek aktarım kaydetmeliydi.");
    Assert(results.Count(x => !x.Success && !string.IsNullOrWhiteSpace(x.Error)) == 1, "Kaybeden aktarım kullanıcıya okunabilir hata vermeliydi.");
    await using var verify = fixture.NewContext();
    Assert(await verify.Biletler.CountAsync(x => x.SeriNo.StartsWith("RACE-")) == 2, "Kazanan dosyanın tamamı kaydolmalı, diğeri hiç yazmamalıydı.");
    Assert(await verify.BiletIslemKayitlari.CountAsync() == 1, "Yalnızca başarılı yarışın işlem özeti saklanmalıydı.");
}

static async Task ConcertTicketSummaryCountsActiveUsage()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Biletler.AddRange(
        new Bilet { SeriNo = "USED-2027-000001", KonserId = fixture.ConcertId, OyKullanildiMi = true },
        new Bilet { SeriNo = "VOID-2027-000001", KonserId = fixture.ConcertId, GecersizMi = true });
    await db.SaveChangesAsync();
    var summary = new KonserBiletDurumuServisi(db).BuKonserIcinGetir(fixture.ConcertId);
    Assert(summary.AktifBiletSayisi == 2, "Geçerli bilet sayısı arşivlenmiş bileti dışarıda bırakmalıydı.");
    Assert(summary.OyKullananBiletSayisi == 1 && summary.BekleyenBiletSayisi == 1, "Kullanılan ve bekleyen biletler doğru sayılmalıydı.");
}

static Task ArtistPasswordIsHashedAndUserScoped()
{
    var artist = new Sanatci();
    const string password = "DemoPass123";
    artist.SifreBelirle(password);
    Assert(artist.SifreDogrula(password), "Doğru parola doğrulanmalıydı.");
    Assert(!artist.SifreDogrula("yanlis"), "Yanlış parola reddedilmeliydi.");
    Assert(!artist.SifreHash.Contains(password, StringComparison.Ordinal), "Parola hash alanında açık olarak bulunmamalıydı.");
    Assert(artist.SifreKasa.StartsWith("dpapi-user-v1:", StringComparison.Ordinal), "Şifre kopyası kullanıcı kapsamı sürüm etiketi taşımalıydı.");
    Assert(artist.SifreyiCoz() == password, "Aynı Windows kullanıcısı PDF için saklanan parolayı okuyabilmeliydi.");
    return Task.CompletedTask;
}

static async Task ArtistLoginLocksAndResets()
{
    await using var fixture = await Fixture.CreateAsync();
    const string password = "GrupTest123";
    var now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
    await using (var setup = fixture.NewContext())
    {
        var artist = await setup.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
        artist.SifreBelirle(password);
        await setup.SaveChangesAsync();
    }

    for (var attempt = 1; attempt <= Sanatci.EnFazlaBasarisizGiris; attempt++)
    {
        await using var db = fixture.NewContext();
        var result = await new SanatciGirisServisi(db).GirisDogrulaAsync(fixture.ArtistId, "wrong-password", now);
        Assert(!result.Basarili, "Yanlış şifreyle giriş açılmamalıydı.");
        Assert(result.Kilitli == (attempt == Sanatci.EnFazlaBasarisizGiris), "Yalnızca beşinci yanlış giriş kilit oluşturmalıydı.");
    }

    await using (var locked = fixture.NewContext())
    {
        var artist = await locked.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
        Assert(artist.GirisKilidiBitisUtc == now.Add(Sanatci.GirisKilitSuresi), "15 dakikalık kilit kalıcı olarak saklanmalıydı.");
        var correctButLocked = await new SanatciGirisServisi(locked).GirisDogrulaAsync(fixture.ArtistId, password, now.AddMinutes(1));
        Assert(!correctButLocked.Basarili && correctButLocked.Kilitli, "Kilit sürerken doğru parola erişim sağlamamalıydı.");
    }

    await using (var afterExpiry = fixture.NewContext())
    {
        var success = await new SanatciGirisServisi(afterExpiry).GirisDogrulaAsync(fixture.ArtistId, password, now.AddMinutes(16));
        Assert(success.Basarili && !success.Kilitli, "Kilit süresi dolunca doğru parola giriş sağlamalıydı.");
    }
    await using var verify = fixture.NewContext();
    var reset = await verify.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
    Assert(reset.BasarisizGirisSayisi == 0 && reset.GirisKilidiBitisUtc is null, "Başarılı giriş kilit durumunu temizlemeliydi.");
}

static async Task FirstLoginRequiresPasswordChange()
{
    await using var fixture = await Fixture.CreateAsync();
    const string startingPassword = "Default123";
    const string newPassword = "MyOwnBandPass123";
    await using (var setup = fixture.NewContext())
    {
        var artist = await setup.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
        artist.SifreBelirle(startingPassword, ilkGirisSifreDegisimiZorunlu: true);
        await setup.SaveChangesAsync();
    }

    await using (var loginDb = fixture.NewContext())
    {
        var login = await new SanatciGirisServisi(loginDb).GirisDogrulaAsync(fixture.ArtistId, startingPassword);
        Assert(login.Basarili && login.IlkGirisSifreDegisimiZorunlu, "Başlangıç şifresiyle doğrulama paneli açmak yerine şifre değiştirmeyi istemeliydi.");
    }

    await using (var passwordDb = fixture.NewContext())
    {
        var service = new SanatciSifreDegistirmeServisi(passwordDb);
        Assert(!(await service.SifreDegistirAsync(fixture.ArtistId, startingPassword, "short", "short")).Basarili, "Sekiz karakterden kısa şifre reddedilmeliydi.");
        Assert(!(await service.SifreDegistirAsync(fixture.ArtistId, startingPassword, newPassword, "different")).Basarili, "Tekrarı eşleşmeyen şifre reddedilmeliydi.");
        Assert((await service.SifreDegistirAsync(fixture.ArtistId, startingPassword, newPassword, newPassword)).Basarili, "Geçerli yeni şifre kaydedilmeliydi.");
    }

    await using var verify = fixture.NewContext();
    var updated = await verify.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
    Assert(updated.SifreDogrula(newPassword) && !updated.IlkGirisSifreDegisimiZorunlu, "Yeni şifre kullanılmalı ve ilk giriş zorunluluğu kalkmalıydı.");
}

static async Task NewGroupCanSignInWithDefaultPassword()
{
    await using var fixture = await Fixture.CreateAsync();
    int newGroupId;
    await using (var setup = fixture.NewContext())
    {
        var group = new Sanatci { Ad = "Yeni test grubu", Tur = "Alternatif Rock", YeniGrupMu = true };
        group.SifreBelirle("Grup123");
        setup.Sanatcilar.Add(group);
        await setup.SaveChangesAsync();
        newGroupId = group.Id;

        // Startup seeding must not mistake the generic password of a user-created
        // group for one of the published demo-account credentials.
        KonserDbContext.Seed(setup);
        Assert(!group.IlkGirisSifreDegisimiZorunlu, "Yeni grup açılış seed'i tarafından şifre değiştirmeye zorlanmamalıydı.");
    }

    await using var loginDb = fixture.NewContext();
    var login = await new SanatciGirisServisi(loginDb).GirisDogrulaAsync(newGroupId, "Grup123");
    Assert(login.Basarili && !login.IlkGirisSifreDegisimiZorunlu, "Yeni grup varsayılan şifresiyle doğrudan yönetim paneline girebilmeliydi.");
}

static async Task ArtistLoginLockoutSchemaMigrates()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 0");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Sanatcilar DROP COLUMN GirisKilidiBitisUtc");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Sanatcilar DROP COLUMN BasarisizGirisSayisi");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Sanatcilar DROP COLUMN IlkGirisSifreDegisimiZorunlu");
    db.EnsureSchemaUpdates();
    var columns = await GetTableColumnsAsync(db, "Sanatcilar");
    Assert(columns.Contains("BasarisizGirisSayisi") && columns.Contains("GirisKilidiBitisUtc") && columns.Contains("IlkGirisSifreDegisimiZorunlu"), "Açılış yükseltmesi giriş kilidi ve ilk şifre değişimi alanlarını geri eklemeliydi.");
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Yükseltme tamamlanınca şema sürümü kaydedilmeliydi.");
}

static async Task SchemaVersionOneAddsSetlistPreferences()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    await db.Database.ExecuteSqlRawAsync("DROP TABLE KonserSarkiTercihleri");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Konserler DROP COLUMN EsitOylarinTamaminiDahilEt");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 1");
    db.EnsureSchemaUpdates();

    var concert = await db.Konserler.SingleAsync(x => x.Id == fixture.ConcertId);
    Assert(!concert.EsitOylarinTamaminiDahilEt && concert.MaxSetlistSarkiSayisi == 2 && concert.OylamaAcikMi,
        "Var olan konser ayarları korunmalı, yeni eşit oy tercihi kapalı ve eski konser oylaması açık başlamalıydı.");
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Eski sürüm 1 veritabanı güncel sürüme çıkarılmalıydı.");
    Assert((await GetTableColumnsAsync(db, "KonserSarkiTercihleri")).Contains("SetlisttenCikar"),
        "Şarkı eleme tercih tablosu açılışta eklenmeliydi.");
}

static async Task SchemaMigrationVersionIsTrackedAndIdempotent()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "İlk şema yükseltmesi sürüm 13 olarak kaydedilmeliydi.");
    Assert(await TableExistsAsync(db, "AdminHesaplari") && await TableExistsAsync(db, "GrupBasvurulari"), "Admin hesap ve grup başvurusu tabloları şema yükseltmesiyle oluşturulmalıydı.");
    var columnsBefore = await GetTableColumnsAsync(db, "Sanatcilar");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 0");
    db.EnsureSchemaUpdates();
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Eski sürüm tekrar yükseltilince güncel sürüm olarak işaretlenmeliydi.");
    Assert((await GetTableColumnsAsync(db, "Sanatcilar")).SetEquals(columnsBefore), "Tekrarlanan yükseltme şema alanlarını değiştirmemeliydi.");
    db.EnsureSchemaUpdates();
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Güncel şema sürümünde yeniden çağrı idempotent kalmalıydı.");
}

static async Task<bool> TableExistsAsync(KonserDbContext db, string tableName)
{
    await using var command = db.Database.GetDbConnection().CreateCommand();
    command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
    var parameter = command.CreateParameter();
    parameter.ParameterName = "$name";
    parameter.Value = tableName;
    command.Parameters.Add(parameter);
    if (command.Connection?.State != System.Data.ConnectionState.Open) await command.Connection!.OpenAsync();
    return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
}

static async Task SchemaVersionThreeAddsFinalizedSetlists()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]);
    await db.Database.ExecuteSqlRawAsync("DROP TABLE KesinlesmisSetlistSarkilari");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 3");

    db.EnsureSchemaUpdates();
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 3, güncel sürüme yükseltilmeliydi.");
    Assert((await GetTableColumnsAsync(db, "KesinlesmisSetlistSarkilari")).Contains("SarkiId"), "Kesinleşmiş setlist tablosu eklenmeliydi.");
    Assert(await db.Oylar.CountAsync(x => x.BiletId == fixture.TicketId) == 1, "Yükseltme oy geçmişini korumalıydı.");
}

static async Task SchemaVersionFourAddsVotingWindow()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var concertBefore = await db.Konserler.AsNoTracking().SingleAsync(x => x.Id == fixture.ConcertId);
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Konserler DROP COLUMN OylamaBaslangicUtc");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Konserler DROP COLUMN OylamaBitisUtc");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 4");

    db.EnsureSchemaUpdates();
    var columns = await GetTableColumnsAsync(db, "Konserler");
    Assert(columns.Contains("OylamaBaslangicUtc") && columns.Contains("OylamaBitisUtc"), "İki planlı saat alanı eklenmeliydi.");
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 4, güncel sürüme yükseltilmeliydi.");
    var concertAfter = await db.Konserler.AsNoTracking().SingleAsync(x => x.Id == fixture.ConcertId);
    Assert(concertAfter.KonserAdi == concertBefore.KonserAdi && concertAfter.OylamaAcikMi == concertBefore.OylamaAcikMi
        && concertAfter.OylamaBaslangicUtc is null && concertAfter.OylamaBitisUtc is null,
        "Mevcut konser alanları korunmalı ve eski konserin zaman planı boş başlamalıydı.");
}

static async Task SchemaVersionFiveAddsTicketAudit()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var concertName = await db.Konserler.Where(concert => concert.Id == fixture.ConcertId)
        .Select(concert => concert.KonserAdi).SingleAsync();
    await db.Database.ExecuteSqlRawAsync("DROP TABLE BiletIslemKayitlari");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 5");

    db.EnsureSchemaUpdates();
    var columns = await GetTableColumnsAsync(db, "BiletIslemKayitlari");
    Assert(columns.Contains("IslemTuru") && columns.Contains("EslesenBiletSayisi") && columns.Contains("DegisenBiletSayisi") &&
        columns.Contains("IslemTarihiUtc") && !columns.Contains("SeriNo"),
        "Yeni tablo özet alanlarını içermeli ve seri numarası listesi saklamamalıydı.");
    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 5, güncel sürüme yükseltilmeliydi.");
    Assert(await db.Konserler.Where(concert => concert.Id == fixture.ConcertId).Select(concert => concert.KonserAdi).SingleAsync() == concertName,
        "Geçiş mevcut konser verisini korumalıydı.");

    db.BiletIslemKayitlari.Add(new BiletIslemKaydi
    {
        SanatciId = fixture.ArtistId,
        KonserId = fixture.ConcertId,
        IslemTuru = BiletIslemTuru.Aktarim,
        EslesenBiletSayisi = 3,
        DegisenBiletSayisi = 3
    });
    await db.SaveChangesAsync();
    Assert(await db.BiletIslemKayitlari.CountAsync() == 1, "Yükseltilen veri tablosu yeni işlem özetlerini kaydetmeliydi.");
}

static async Task SchemaVersionSixAddsStageProgress()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId]);
    await new SetlistKesinlestirmeServisi(db).KesinlestirAsync(fixture.ArtistId, fixture.ConcertId);
    var oldOrder = await db.KesinlesmisSetlistSarkilari.Where(song => song.KonserId == fixture.ConcertId)
        .OrderBy(song => song.Sira).Select(song => song.SarkiId).ToArrayAsync();
    var oldVoteCount = await db.Oylar.CountAsync(vote => vote.KonserId == fixture.ConcertId);
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE KesinlesmisSetlistSarkilari DROP COLUMN CalindiMi");
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 6");

    db.EnsureSchemaUpdates();

    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 6 güncel sürüme yükseltilmeliydi.");
    Assert((await GetTableColumnsAsync(db, "KesinlesmisSetlistSarkilari")).Contains("CalindiMi"),
        "Kesinleşmiş setliste çalındı durumu sütunu eklenmeliydi.");
    var migrated = await db.KesinlesmisSetlistSarkilari.Where(song => song.KonserId == fixture.ConcertId)
        .OrderBy(song => song.Sira).ToListAsync();
    Assert(migrated.Select(song => song.SarkiId).SequenceEqual(oldOrder) && migrated.All(song => !song.CalindiMi),
        "Yükseltme eski setlist sırasını koruyup çalındı bilgisini varsayılan kapalı eklemeliydi.");
    Assert(await db.Oylar.CountAsync(vote => vote.KonserId == fixture.ConcertId) == oldVoteCount,
        "Yükseltme oy geçmişini değiştirmemeliydi.");
}

static async Task SchemaVersionSevenUpgradesToCurrent()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId, fixture.SongTwoId]);
    await using var db = fixture.NewContext();
    var concertCount = await db.Konserler.CountAsync();
    var ticketCount = await db.Biletler.CountAsync();
    var voteCount = await db.Oylar.CountAsync();
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 7");

    db.EnsureSchemaUpdates();

    Assert(await GetDatabaseSchemaVersionAsync(db) == 13, "Şema sürüm 7 desteklenen en son sürüme yükselmeliydi.");
    Assert(await db.Konserler.CountAsync() == concertCount && await db.Biletler.CountAsync() == ticketCount && await db.Oylar.CountAsync() == voteCount,
        "Yükseltme sırasında konser, bilet ve oy verileri korunmalıydı.");
}

static async Task FutureSchemaVersionIsRejectedWithoutMutation()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 99");
    var columnsBefore = await GetTableColumnsAsync(db, "Sanatcilar");
    Exception? error = null;
    try { db.EnsureSchemaUpdates(); }
    catch (Exception ex) { error = ex; }
    Assert(error is InvalidOperationException && error.Message.Contains("bu uygulamanın desteklediği sürümden", StringComparison.Ordinal),
        "Daha yeni bir şema anlaşılır biçimde reddedilmeliydi.");
    Assert(await GetDatabaseSchemaVersionAsync(db) == 99, "Reddedilen veritabanının sürüm işareti değişmemeliydi.");
    Assert((await GetTableColumnsAsync(db, "Sanatcilar")).SetEquals(columnsBefore), "Reddedilen veritabanının alanları değişmemeliydi.");
    Assert(await db.Sanatcilar.CountAsync() == 2, "Reddedilen veritabanındaki sanatçı kayıtları korunmalıydı.");
}

static async Task ConcurrentArtistLoginFailuresStillLock()
{
    await using var fixture = await Fixture.CreateAsync();
    var now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
    await using (var setup = fixture.NewContext())
    {
        var artist = await setup.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
        artist.SifreBelirle("GrupTest123");
        await setup.SaveChangesAsync();
    }

    var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
    {
        await using var db = fixture.NewContext();
        return await new SanatciGirisServisi(db).GirisDogrulaAsync(fixture.ArtistId, "wrong-password", now);
    }));
    Assert(results.All(x => !x.Basarili), "Yanlış şifreli paralel isteklerden hiçbiri giriş açmamalıydı.");
    Assert(results.Any(x => x.Kilitli), "Eşzamanlı isteklerden biri hesabın kilitli olduğunu görmeliydi.");
    await using var verify = fixture.NewContext();
    var artistState = await verify.Sanatcilar.SingleAsync(x => x.Id == fixture.ArtistId);
    Assert(artistState.GirisKilidiBitisUtc == now.Add(Sanatci.GirisKilitSuresi), "Paralel yanlış girişler hesabın 15 dakikalık kilidini aşmamalıydı.");
}

static Task LegacyPasswordCopyMigratesToUserScope()
{
    var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "legacy-password.db")}")
            .Options;
        using var db = new KonserDbContext(options);
        db.Database.EnsureCreated();
        db.EnsureSchemaUpdates();
        const string password = "LegacyPass123";
        var artist = new Sanatci { Ad = "Eski grup", Tur = "Rock" };
        artist.SifreBelirle(password);
        typeof(Sanatci).GetProperty(nameof(Sanatci.SifreKasa))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(artist, [ProtectWithLegacyMachineScope(password)]);
        db.Sanatcilar.Add(artist);
        db.SaveChanges();

        KonserDbContext.Seed(db);
        Assert(artist.SifreKasa.StartsWith("dpapi-user-v1:", StringComparison.Ordinal), "Eski makine kapsamlı kopya yeni kullanıcı kapsamına taşınmalıydı.");
        Assert(artist.SifreyiCoz() == password, "Geçişten sonra mevcut PDF şifresi korunmalıydı.");
    }
    finally
    {
        try { Directory.Delete(directory, recursive: true); }
        catch (IOException) { }
    }
    return Task.CompletedTask;
}

static string ProtectWithLegacyMachineScope(string value) => LegacyMachineDpapi.Protect(value);

static async Task DatabaseRejectsDuplicateVote()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        db.Oylar.Add(new Oy { BiletId = fixture.TicketId, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
        await db.SaveChangesAsync();
    }

    await using var duplicateDb = fixture.NewContext();
    duplicateDb.Oylar.Add(new Oy { BiletId = fixture.TicketId, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
    await AssertThrowsAsync<DbUpdateException>(() => duplicateDb.SaveChangesAsync());
}

static async Task DatabaseRejectsOrphanVote()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Oylar.Add(new Oy { BiletId = int.MaxValue, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
    await AssertThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
}

static async Task LegacyVotesMigrateWithoutLosingRows()
{
    await using var fixture = await Fixture.CreateAsync();
    await CreateLegacyVoteTableAsync(fixture, duplicateVote: false);
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync() == 1, "Eski oy kaydı korunmalıydı.");
    var tables = await GetVoteForeignKeyTablesAsync(db);
    Assert(tables.SetEquals(["Biletler", "Konserler", "Sarkilar"]), "Bilet, konser ve şarkı yabancı anahtarları kurulmalıydı.");
    Assert(await HasVoteUniqueIndexAsync(db), "Temiz oy tablosuna benzersiz indeks eklenmeliydi.");
}

static async Task LegacyDuplicateVotesArePreserved()
{
    await using var fixture = await Fixture.CreateAsync();
    await CreateLegacyVoteTableAsync(fixture, duplicateVote: true);
    await using var db = fixture.NewContext();
    Assert(await db.Oylar.CountAsync() == 2, "Eski iki oy satırı da korunmalıydı.");
    Assert((await GetVoteForeignKeyTablesAsync(db)).Count == 3, "Yabancı anahtarlar kurulmalıydı.");
    Assert(!await HasVoteUniqueIndexAsync(db), "Eski yinelenen satırlar varken indeks eklenmemeliydi.");
}

static async Task LegacyOrphanVotesArePreserved()
{
    await using var fixture = await Fixture.CreateAsync();
    try
    {
        await CreateLegacyVoteTableAsync(fixture, duplicateVote: false, orphanVote: true);
        throw new InvalidOperationException("Sahipsiz eski oy için yükseltme hatası bekleniyordu.");
    }
    catch (InvalidOperationException ex) when (ex.Message.Contains("hedefi bulunmayan oy kaydı", StringComparison.Ordinal)) { }

    await using var verify = fixture.NewContext();
    Assert(await verify.Oylar.CountAsync() == 2, "Eski geçerli ve sahipsiz iki oy da korunmalıydı.");
    Assert((await GetVoteForeignKeyTablesAsync(verify)).Count == 0, "Geçersiz eski veri onarılmadan kısıt migration'ı yarım uygulanmamalıydı.");
}

static async Task ExpiredTicketsAreArchivedWithoutLosingVotes()
{
    await using var fixture = await Fixture.CreateAsync(concertDate: DateTime.Today.AddDays(-1));
    const string originalSerial = "TEST-0001";
    await using (var db = fixture.NewContext())
    {
        db.Oylar.Add(new Oy { BiletId = fixture.TicketId, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
        await db.SaveChangesAsync();
        Assert(KonserDbContext.GecmisKonserBiletleriniSifirla(db) == 1, "Geçmiş bilet arşivlenmeliydi.");
        Assert(KonserDbContext.GecmisKonserBiletleriniSifirla(db) == 0, "Arşivleme yeniden çalışınca etkisiz olmalıydı.");
    }
    await using var verify = fixture.NewContext();
    var ticket = await verify.Biletler.SingleAsync(x => x.Id == fixture.TicketId);
    Assert(ticket.SeriNo.StartsWith("ARSIV-", StringComparison.Ordinal) && ticket.OncekiSeriNo == originalSerial && ticket.GecersizMi, "Biletin yeni/önceki seri numaraları ve geçersiz durumu korunmalıydı.");
    Assert(await verify.Oylar.CountAsync(x => x.BiletId == fixture.TicketId) == 1, "Bilet arşivlenirken oy geçmişi korunmalıydı.");
}

static async Task CurrentSerialWinsOverArchivedSerial()
{
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    var archived = await db.Biletler.SingleAsync(x => x.Id == fixture.TicketId);
    archived.OncekiSeriNo = "OLD-TEST-0001";
    archived.SeriNo = "ARSIV-000001";
    archived.GecersizMi = true;
    var reissued = new Bilet { SeriNo = "TEST-0001", KonserId = fixture.ConcertId };
    db.Biletler.Add(reissued);
    await db.SaveChangesAsync();

    var finder = new BiletBulmaServisi(db);
    var current = await finder.SeriNoIleGetirAsync("test-0001");
    Assert(current?.Id == reissued.Id && !current.GecersizMi, "Mevcut seri numarası arşivdeki eski kayda tercih edilmeliydi.");
    var oldSerial = await finder.SeriNoIleGetirAsync("OLD-TEST-0001");
    Assert(oldSerial?.Id == archived.Id && oldSerial.GecersizMi, "Yeniden basılmayan eski seri açıklayıcı süresi doldu mesajı için bulunmalıydı.");
}

static async Task GeminiKeyStaysOutOfUrlAndResponsePartsAreCombined()
{
    Uri? requestUri = null;
    string? sentApiKey = null;
    var handler = new StubHandler(request =>
    {
        requestUri = request.RequestUri;
        sentApiKey = request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.Single() : null;
        return JsonResponse(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Birinci satır"},{"text":"İkinci satır"}]}}]}""");
    });
    using var http = new HttpClient(handler);
    var service = new GeminiAiServisi(http, "never-in-url-secret", "gemini-test");
    var answer = await service.CoverOnerisiGetirAsync(new Sanatci { Ad = "Test", Tur = "Rock" });
    Assert(answer == "Birinci satır\nİkinci satır", "Yanıtın tüm metin parçaları birleştirilmeliydi.");
    Assert(requestUri is not null && !requestUri.Query.Contains("secret", StringComparison.Ordinal), "API anahtarı URL içinde olmamalıydı.");
    Assert(sentApiKey == "never-in-url-secret", "API anahtarı x-goog-api-key başlığında gönderilmeliydi.");
}

static Task AiSetlistOrderIsValidated()
{
    var songs = new List<Sarki>
    {
        new OrijinalSarki { Id = 101, Ad = "Açılış", SureSaniye = 180, SanatciId = 1 },
        new CoverSarki { Id = 202, Ad = "Final", SureSaniye = 220, SanatciId = 1, OrijinalSanatci = "Örnek", DuzenlemeNotu = "Hızlı" }
    };
    const string valid = "```json\n{\"songs\":[{\"id\":202,\"reason\":\"Enerjiyi yükseltir\"},{\"id\":101,\"reason\":\"Finale güçlü giriş\"}]}\n```";
    var ordered = SetlistSahneSiraCozumleyici.Coz(valid, songs);
    Assert(ordered.Select(x => x.SarkiId).SequenceEqual([202, 101]), "AI sırası verilen şarkı kimliklerini seçtiği sırada döndürmeliydi.");
    Assert(ordered.All(x => !string.IsNullOrWhiteSpace(x.GecisNedeni)), "Her sırada Türkçe geçiş gerekçesi bulunmalıydı.");

    AssertThrows<InvalidOperationException>(() => SetlistSahneSiraCozumleyici.Coz(
        "{\"songs\":[{\"id\":202,\"reason\":\"A\"}]}", songs));
    AssertThrows<InvalidOperationException>(() => SetlistSahneSiraCozumleyici.Coz(
        "{\"songs\":[{\"id\":202,\"reason\":\"A\"},{\"id\":202,\"reason\":\"B\"}]}", songs));
    AssertThrows<InvalidOperationException>(() => SetlistSahneSiraCozumleyici.Coz(
        "{\"songs\":[{\"id\":202,\"reason\":\"A\"},{\"id\":999,\"reason\":\"B\"}]}", songs));
    AssertThrows<FormatException>(() => SetlistSahneSiraCozumleyici.Coz("not JSON", songs));
    return Task.CompletedTask;
}

static async Task GeminiRateLimitIsExplained()
{
    using var http = new HttpClient(new StubHandler(_ => JsonResponse(HttpStatusCode.TooManyRequests, """{"error":{"message":"Quota exceeded"}}""")));
    var service = new GeminiAiServisi(http, "test-key", "gemini-test");
    var message = await service.CoverOnerisiGetirAsync(new Sanatci { Ad = "Test", Tur = "Rock" });
    Assert(message.Contains("kullanım sınırına ulaşıldı", StringComparison.OrdinalIgnoreCase) && message.Contains("Quota exceeded", StringComparison.Ordinal), "429 yanıtı açıklayıcı olmalıydı.");
    Assert(!message.Contains("test-key", StringComparison.Ordinal), "Hata metni API anahtarını açığa çıkarmamalıydı.");
}

static async Task GeminiMissingKeyDoesNotCallApi()
{
    var calls = 0;
    using var http = new HttpClient(new StubHandler(_ =>
    {
        calls++;
        return JsonResponse(HttpStatusCode.OK, "{}");
    }));
    var service = new GeminiAiServisi(http, null);
    var message = await service.CoverOnerisiGetirAsync(new Sanatci { Ad = "Test", Tur = "Rock" });
    Assert(message.Contains("GEMINI_API_KEY", StringComparison.Ordinal) && calls == 0, "Anahtar yokken açıklama dönmeli ve istek gönderilmemeliydi.");
}

static async Task GeminiBlockedResponseIsExplained()
{
    using var http = new HttpClient(new StubHandler(_ => JsonResponse(HttpStatusCode.OK, """{"candidates":[],"promptFeedback":{"blockReason":"SAFETY"}}""")));
    var service = new GeminiAiServisi(http, "test-key");
    var message = await service.CoverOnerisiGetirAsync(new Sanatci { Ad = "Test", Tur = "Rock" });
    Assert(message.Contains("yanıt üretmedi", StringComparison.Ordinal) && message.Contains("SAFETY", StringComparison.Ordinal), "Engellenen üretim nedenini kullanıcıya göstermeliydi.");
}

static async Task EmptySetlistDoesNotCallAi()
{
    var calls = 0;
    using var http = new HttpClient(new StubHandler(_ =>
    {
        calls++;
        return JsonResponse(HttpStatusCode.OK, "{}");
    }));
    var service = new GeminiAiServisi(http, "test-key");
    var answer = await service.SetlistOptimizeEtAsync(new Konser { KonserAdi = "Test" }, []);
    Assert(answer.Contains("Sıralanacak şarkı yok", StringComparison.Ordinal) && calls == 0, "Boş setlist için bilgi verilmeli ve API çağrılmamalıydı.");
}

static async Task ModerationAgentOnlyProposes()
{
    var source = new FakeModerationSource();
    var model = new ScriptedAgentModel(
        [("bekleyen_basvurulari_listele", "{}")],
        [("basvuru_karari_oner", """{"basvuru_id":5,"onayla":true,"oncelik":"dusuk","gerekce":"İlk bakışta uygun."}"""),
         ("basvuru_karari_oner", """{"basvuru_id":999,"onayla":true,"oncelik":"dusuk","gerekce":"Uydurma"}"""),
         ("basvuru_karari_oner", """{"basvuru_id":6,"onayla":true,"oncelik":"yuksek","gerekce":"Açıklama yeterli."}""")],
        [("basvuru_karari_oner", """{"basvuru_id":5,"onayla":false,"oncelik":"orta","gerekce":"Aynı adlı grup kayıtlı."}""")]);
    model.FinalText = "Özet: 2 başvuru incelendi.";
    var agent = new KonserSetlist.Business.Ajanlar.ModerasyonAjani(model, source);
    var result = await agent.CalistirAsync("Kuyrukları incele.");
    Assert(result.Tamamlandi && result.Rapor.Contains("Özet", StringComparison.Ordinal), "Ajan son raporla tamamlanmalıydı.");
    Assert(result.Oneriler.Count == 2, $"İki geçerli öneri beklenirken {result.Oneriler.Count} geldi.");
    var basvuru = result.Oneriler.Single(x => x.HedefId == 5);
    Assert(basvuru.Eylem == KonserSetlist.Business.Ajanlar.ModerasyonEylemi.BasvuruyuReddet && basvuru.Oncelik == "Orta",
        "Aynı başvuruya gelen ikinci öneri ilkinin yerini almalıydı.");
    Assert(result.Oneriler.Any(x => x.Eylem == KonserSetlist.Business.Ajanlar.ModerasyonEylemi.BasvuruyuOnayla && x.HedefId == 6), "Onay önerisi kaydedilmeliydi.");
    Assert(result.Oneriler.All(x => x.HedefId != 999), "Uydurma kimlik öneriye dönüşmemeliydi.");
    Assert(model.SeenResults.Any(r => r.Contains("999", StringComparison.Ordinal) && r.Contains("hata", StringComparison.Ordinal)), "Geçersiz kimlik hatası modele geri verilmeliydi.");
    Assert(source.Calls == 1, "Başvuru kuyruğu bir kez okunmalı, sonra önbellekten kullanılmalıydı.");
}

static async Task SetlistAgentValidatesDraft()
{
    var konser = new Konser { Id = 1, KonserAdi = "Test", Mekan = "Sahne", KonserTarihi = DateTime.Today, MaxSetlistSarkiSayisi = 2, SanatciId = 1 };
    var adaylar = new List<SetlistAdayi>
    {
        new(new OrijinalSarki { Id = 11, Ad = "Açılış", SureSaniye = 200, SanatciId = 1 }, 9, 2, true),
        new(new OrijinalSarki { Id = 12, Ad = "Ballad", SureSaniye = 240, SanatciId = 1 }, 6, 1, true),
        new(new OrijinalSarki { Id = 13, Ad = "Çıkarılan", SureSaniye = 180, SanatciId = 1 }, 8, 0, false)
    };
    var model = new ScriptedAgentModel(
        [("konser_bilgisi", "{}"), ("oy_siralamasi", "{}"), ("sure_hesapla", """{"sarki_idleri":[11,12]}""")],
        [("setlist_taslagi_oner", """{"sarkilar":[{"id":11,"neden":"a"},{"id":12,"neden":"b"},{"id":13,"neden":"c"}],"ozet":"fazla"}""")],
        [("setlist_taslagi_oner", """{"sarkilar":[{"id":13,"neden":"a"},{"id":11,"neden":"b"}],"ozet":"çıkarılan"}""")],
        [("setlist_taslagi_oner", """{"sarkilar":[{"id":12,"neden":"Sakin giriş"},{"id":11,"neden":"Güçlü final"}],"ozet":"İki parça"}""")]);
    model.FinalText = "Taslak hazır.";
    var result = await new KonserSetlist.Business.Ajanlar.SetlistTaslakAjani(model, konser, adaylar).CalistirAsync("Taslak hazırla.");
    Assert(result.Tamamlandi && result.Oneriler.Count == 1, "Tek geçerli taslak dönmeliydi.");
    var draft = result.Oneriler[0];
    Assert(draft.Sarkilar.Select(x => x.SarkiId).SequenceEqual([12, 11]), "Taslak ajanın verdiği sahne sırasını korumalıydı.");
    Assert(draft.ToplamSaniye == 440 && draft.Sarkilar[1].Oy == 9, "Taslak süre ve oy bilgisini repertuvardan almalıydı.");
    Assert(model.SeenResults.Any(r => r.Contains("limiti", StringComparison.Ordinal)), "Limit aşımı modele hata olarak dönmeliydi.");
    Assert(model.SeenResults.Any(r => r.Contains("çıkarılmış", StringComparison.Ordinal)), "Sanatçının çıkardığı şarkı reddedilmeliydi.");
    Assert(model.SeenResults.Any(r => r.Contains("\"toplamSaniye\":440", StringComparison.Ordinal)), "Süre aracı toplam süreyi hesaplamalıydı.");
}

static async Task AgentStopsAtStepLimitAndReportsErrors()
{
    var looping = new ScriptedAgentModel(Enumerable.Range(0, 30).Select(_ => new[] { ("bekleyen_basvurulari_listele", "{}") }).ToArray());
    var result = await new KonserSetlist.Business.Ajanlar.ModerasyonAjani(looping, new FakeModerationSource()).CalistirAsync("Döngü");
    Assert(!result.Tamamlandi && result.Rapor.Contains("adım sınırına", StringComparison.Ordinal) && looping.Steps == 12, "Ajan 12 adımda durmalıydı.");

    var failing = new ScriptedAgentModel([]) { Error = "Gemini kullanım sınırına ulaşıldı." };
    var failed = await new KonserSetlist.Business.Ajanlar.ModerasyonAjani(failing, new FakeModerationSource()).CalistirAsync("Hata");
    Assert(!failed.Tamamlandi && failed.Rapor.Contains("kullanım sınırına", StringComparison.Ordinal), "Model hatası rapor olarak dönmeliydi.");

    var unknown = new ScriptedAgentModel([("dosya_sil", "{}")]) { FinalText = "bitti" };
    var unknownResult = await new KonserSetlist.Business.Ajanlar.ModerasyonAjani(unknown, new FakeModerationSource()).CalistirAsync("Bilinmeyen");
    Assert(unknownResult.Tamamlandi && unknown.SeenResults.Any(r => r.Contains("Bilinmeyen araç", StringComparison.Ordinal)), "Bilinmeyen araç çalıştırılmadan reddedilmeliydi.");
}

static async Task GeminiAgentEchoesThoughtSignature()
{
    var bodies = new List<string>();
    var urls = new List<Uri?>();
    string? key = null;
    var handler = new StubHandler(request =>
    {
        urls.Add(request.RequestUri);
        key = request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.Single() : null;
        bodies.Add(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
        return bodies.Count == 1
            ? JsonResponse(HttpStatusCode.OK, """{"candidates":[{"content":{"role":"model","parts":[{"functionCall":{"name":"bekleyen_basvurulari_listele","args":{},"id":"c1"},"thoughtSignature":"SIG-A"}]}}]}""")
            : JsonResponse(HttpStatusCode.OK, """{"candidates":[{"content":{"role":"model","parts":[{"text":"Rapor hazır."}]}}]}""");
    });
    using var http = new HttpClient(handler);
    var model = new KonserSetlist.Business.Ajanlar.GeminiAjanModeli(http, "agent-secret", "gemini-test");
    var result = await new KonserSetlist.Business.Ajanlar.ModerasyonAjani(model, new FakeModerationSource()).CalistirAsync("İncele");
    Assert(result.Tamamlandi && result.Rapor == "Rapor hazır.", "İkinci adımda metin rapor olarak dönmeliydi.");
    Assert(bodies.Count == 2, "İki model isteği beklenirdi.");
    using var first = JsonDocument.Parse(bodies[0]);
    Assert(first.RootElement.GetProperty("tools")[0].GetProperty("functionDeclarations").GetArrayLength() == 2, "İki araç bildirilmeliydi.");
    Assert(first.RootElement.TryGetProperty("systemInstruction", out _), "Sistem talimatı gönderilmeliydi.");
    using var second = JsonDocument.Parse(bodies[1]);
    var contents = second.RootElement.GetProperty("contents");
    Assert(contents.GetArrayLength() == 3, "Görev, model çağrısı ve araç sonucu sırayla gönderilmeliydi.");
    Assert(contents[1].GetProperty("parts")[0].GetProperty("thoughtSignature").GetString() == "SIG-A", "thoughtSignature olduğu gibi geri gönderilmeliydi.");
    var response = contents[2].GetProperty("parts")[0].GetProperty("functionResponse");
    Assert(contents[2].GetProperty("role").GetString() == "user" && response.GetProperty("name").GetString() == "bekleyen_basvurulari_listele" && response.GetProperty("id").GetString() == "c1",
        "Araç sonucu çağrının adı ve kimliğiyle kullanıcı turunda gönderilmeliydi.");
    Assert(key == "agent-secret" && urls.All(u => u is not null && !u.ToString().Contains("secret", StringComparison.Ordinal)), "Anahtar yalnız başlıkta taşınmalıydı.");
}

static async Task GeminiAgentMissingKeyDoesNotCallApi()
{
    var calls = 0;
    using var http = new HttpClient(new StubHandler(_ => { calls++; return JsonResponse(HttpStatusCode.OK, "{}"); }));
    var result = await new KonserSetlist.Business.Ajanlar.ModerasyonAjani(new KonserSetlist.Business.Ajanlar.GeminiAjanModeli(http, null), new FakeModerationSource()).CalistirAsync("İncele");
    Assert(calls == 0 && !result.Tamamlandi && result.Rapor.Contains("GEMINI_API_KEY", StringComparison.Ordinal), "Anahtar yokken istek gönderilmemeliydi.");
}

static async Task ModerationDataSourceHidesPersonalData()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var member = new ToplulukHesabi { Eposta = "gizli.uye@example.com", EpostaNorm = "gizli.uye@example.com", SifreHash = "x" };
        db.ToplulukHesaplari.Add(member);
        await db.SaveChangesAsync();
        db.GrupBasvurulari.AddRange(new GrupBasvurusu { KullaniciId = member.Id, GrupAdi = "Test grup", Tur = "Rock", Mesaj = "Merhaba" },
            new GrupBasvurusu { KullaniciId = member.Id, GrupAdi = "Kapalı", Durum = "Reddedildi" });
        await db.SaveChangesAsync();
    }
    await using var read = fixture.NewContext();
    var source = new EfModerasyonVeriKaynagi(read);
    var requests = await source.BekleyenBasvurularAsync(CancellationToken.None);
    Assert(requests.Count == 1 && requests[0].AyniAdliGrupVar, "Yalnız bekleyen başvuru gelmeli ve aynı adlı grup işaretlenmeliydi.");
    var json = JsonSerializer.Serialize(new { requests });
    Assert(!json.Contains("gizli.uye", StringComparison.OrdinalIgnoreCase), "Ajan verisi e-posta içermemeliydi.");
}

static Task AgentProposalsNeedHumanConfirmation()
{
    var root = FindProjectRoot();
    var admin = File.ReadAllText(Path.Combine(root, "UI", "FrmAdminAiInceleme.cs")).Replace("\r\n", "\n");
    var apply = admin[admin.IndexOf("private async Task ApplyAgentProposalAsync", StringComparison.Ordinal)..];
    apply = apply[..apply.IndexOf("\n    }\n", StringComparison.Ordinal)];
    Assert(apply.IndexOf("KonserMesajKutusu.Show", StringComparison.Ordinal) is >= 0 and var confirm &&
        confirm < apply.IndexOf("BackendApiClient.", StringComparison.Ordinal) && apply.Contains("DialogResult.Yes", StringComparison.Ordinal),
        "Ajan önerisi admin onayı alınmadan uygulanmamalıydı.");
    var run = admin[admin.IndexOf("private async Task RunModerationAgentAsync", StringComparison.Ordinal)..];
    run = run[..run.IndexOf("\n    }\n", StringComparison.Ordinal)];
    Assert(!run.Contains("KarariVerAsync", StringComparison.Ordinal), "Ajanı çalıştırmak hiçbir kararı uygulamamalıydı.");
    var artist = File.ReadAllText(Path.Combine(root, "UI", "FrmSanatciPaneli.cs")).Replace("\r\n", "\n");
    var agent = artist[artist.IndexOf("private Task SetlistAjaniCalistirAsync", StringComparison.Ordinal)..];
    agent = agent[..agent.IndexOf("private Task CoverOnerAsync", StringComparison.Ordinal)];
    Assert(!agent.Contains("SaveChanges", StringComparison.Ordinal) && !agent.Contains("SarkiTercihiniKaydet", StringComparison.Ordinal) && !agent.Contains("Kesinlestir", StringComparison.Ordinal),
        "Setlist ajanı setlisti veya tercihleri kendiliğinden değiştirmemeliydi.");
    var backend = File.ReadAllText(Path.Combine(root, "Backend", "Program.cs")).Replace("\r\n", "\n");
    Assert(backend.Contains("\"/ai/moderation-agent\"", StringComparison.Ordinal) && backend.Contains("\"/ai/setlist-agent\"", StringComparison.Ordinal), "Ajan uçları backend'de olmalıydı.");
    foreach (var endpoint in new[] { "\"/ai/moderation-agent\"", "\"/ai/setlist-agent\"" })
    {
        var body = backend[backend.IndexOf(endpoint, StringComparison.Ordinal)..];
        body = body[..body.IndexOf("RequireRateLimiting", StringComparison.Ordinal)];
        Assert(!body.Contains("SaveChanges", StringComparison.Ordinal), $"{endpoint} ucu veri yazmamalıydı.");
    }
    return Task.CompletedTask;
}

static Task SongSuggestionsRankBySimilarity()
{
    var secilen = new OrijinalSarki { Id = 1, Ad = "Y.O.K.", SureSaniye = 280, SanatciId = 1, AlbumAdi = "Y.O.K.", CikisYili = 2005 };
    var ayniAlbum = new OrijinalSarki { Id = 2, Ad = "Sorma", SureSaniye = 279, SanatciId = 1, AlbumAdi = "Y.O.K.", CikisYili = 2005 };
    var yakinDonem = new OrijinalSarki { Id = 3, Ad = "Hezarfen", SureSaniye = 250, SanatciId = 1, AlbumAdi = "Başka", CikisYili = 2007 };
    var birlikte = new OrijinalSarki { Id = 4, Ad = "Akrep", SureSaniye = 200, SanatciId = 1, AlbumAdi = "Uzak", CikisYili = 2018 };
    var alakasiz = new OrijinalSarki { Id = 5, Ad = "Uzun intro", SureSaniye = 900, SanatciId = 1, AlbumAdi = "Uzak", CikisYili = 2018 };
    var ranked = SarkiOneriPuanlayici.Sirala([secilen], [secilen, ayniAlbum, yakinDonem, birlikte, alakasiz],
        new Dictionary<int, int> { [4] = 3 }, new Dictionary<int, int> { [5] = 1 });
    Assert(ranked.All(x => x.Id != 1), "Seçilmiş şarkı önerilmemeliydi.");
    Assert(ranked[0].Id == 2 && ranked[0].Neden.Contains("aynı albümden", StringComparison.Ordinal), "Aynı albümden şarkı ilk sırada olmalıydı.");
    Assert(ranked[1].Id == 4 && ranked[1].Neden.Contains("3 seyirci", StringComparison.Ordinal), "Birlikte seçilen şarkı ikinci olmalıydı.");
    Assert(ranked[^1].Id == 5, "Hiçbir benzerliği olmayan şarkı sonda olmalıydı.");
    Assert(ranked.All(x => x.Neden.Length > 0 && char.IsUpper(x.Neden[0])), "Her adayın okunur bir gerekçesi olmalıydı.");
    var again = SarkiOneriPuanlayici.Sirala([secilen], [ayniAlbum, yakinDonem, birlikte, alakasiz],
        new Dictionary<int, int> { [4] = 3 }, new Dictionary<int, int> { [5] = 1 });
    Assert(again.Select(x => x.Id).SequenceEqual(ranked.Select(x => x.Id)), "Sıralama her çağrıda aynı olmalıydı.");
    var backend = File.ReadAllText(Path.Combine(FindProjectRoot(), "Backend", "Program.cs")).Replace("\r\n", "\n");
    var endpoint = backend[backend.IndexOf("/api/tickets/ai/song-suggestions", StringComparison.Ordinal)..];
    endpoint = endpoint[..endpoint.IndexOf("RequireRateLimiting", StringComparison.Ordinal)];
    Assert(endpoint.Contains("SarkiOneriPuanlayici.Sirala", StringComparison.Ordinal) && endpoint.Contains("safeSuggestions.Count == 0", StringComparison.Ordinal),
        "Öneri ucu puanlamayı kullanmalı ve AI yanıt vermezse puanlamaya dönmeliydi.");
    Assert(!endpoint.Contains("SaveChanges", StringComparison.Ordinal), "Öneri ucu veri yazmamalıydı.");
    return Task.CompletedTask;
}

static async Task ConcertHasSingleArtistRelation()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        var columns = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Konserler')").ToListAsync();
        Assert(columns.Contains("SanatciId") && !columns.Contains("SanatciId1"), "Konserler tablosu tek SanatciId sütunuyla kurulmalıydı.");
        // Önceki sürümlerin kurduğu veritabanlarında kalan boş sütun.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE Konserler ADD COLUMN SanatciId1 INTEGER NULL REFERENCES Sanatcilar (Id)");
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IX_Konserler_SanatciId1 ON Konserler (SanatciId1)");
    }
    await using (var db = fixture.NewContext())
    {
        db.EnsureSchemaUpdates();
        db.Konserler.Add(new Konser { KonserAdi = "Eski dosyadaki konser", Mekan = "Test", KonserTarihi = DateTime.Today.AddDays(5), SanatciId = fixture.ArtistId });
        await db.SaveChangesAsync();
        var artist = await db.Sanatcilar.Include(x => x.Konserler).SingleAsync(x => x.Id == fixture.ArtistId);
        Assert(artist.Konserler.Count == 2, "Sanatçının konserleri tek ilişki üzerinden okunmalıydı.");
        db.Konserler.Remove(artist.Konserler.Single(x => x.Id != fixture.ConcertId));
        await db.SaveChangesAsync();
        Assert(await db.Konserler.CountAsync(x => x.SanatciId == fixture.ArtistId) == 1, "Eski dosyada konser silinebilmeliydi.");
    }
}

static Task PasswordFieldsCanBeRevealed()
{
    var ui = Path.Combine(FindProjectRoot(), "UI");
    var field = File.ReadAllText(Path.Combine(ui, "SifreAlani.cs"));
    Assert(field.Contains("ButtonClick +=", StringComparison.Ordinal) && field.Contains("string.IsNullOrEmpty(Text)", StringComparison.Ordinal),
        "Göz butonu şifreyi açıp kapatmalı ve alan boşalınca yeniden gizlenmeliydi.");
    foreach (var name in new[] { "FrmAdminGiris.cs", "FrmSanatciGiris.Designer.cs", "FrmUyeGirisi.cs", "AdminHesabiDialog.cs", "FrmSanatciPaneli.cs", "FrmGiris.cs" })
        Assert(File.ReadAllText(Path.Combine(ui, name)).Contains("new SifreAlani()", StringComparison.Ordinal), $"{name} ortak şifre alanını kullanmalıydı.");
    var direct = Directory.GetFiles(ui, "*.cs").Where(path => Path.GetFileName(path) != "SifreAlani.cs" &&
        File.ReadAllText(path).Contains("UseSystemPasswordChar", StringComparison.Ordinal)).Select(Path.GetFileName).ToArray();
    Assert(direct.Length == 0, $"Göster butonu olmayan şifre alanı kalmamalıydı: {string.Join(", ", direct)}");
    return Task.CompletedTask;
}

static async Task GroupNamesCompareWithTurkishCasing()
{
    Assert(GrupAdiKarsilastirici.AyniMi("Çilekeş", " ÇİLEKEŞ ") && GrupAdiKarsilastirici.AyniMi("Işık", "ışık") && GrupAdiKarsilastirici.AyniMi("Rain", "RAIN"),
        "Harf büyüklüğü farkı aynı ad sayılmalıydı.");
    Assert(!GrupAdiKarsilastirici.AyniMi("Çilekeş", "Çilek"), "Farklı adlar aynı sayılmamalıydı.");
    await using var fixture = await Fixture.CreateAsync();
    await using var db = fixture.NewContext();
    db.Sanatcilar.Add(new Sanatci { Ad = "Çilekeş", Tur = "Rock" });
    await db.SaveChangesAsync();
    Assert(await GrupAdiKarsilastirici.KayitliMiAsync(db, "Çilekeş") && await GrupAdiKarsilastirici.KayitliMiAsync(db, "çilekeş"), "Kayıtlı Türkçe grup adı bulunmalıydı.");
    Assert(!await GrupAdiKarsilastirici.KayitliMiAsync(db, "Yepyeni grup"), "Yeni ad kayıtlı görünmemeliydi.");
    var root = FindProjectRoot();
    foreach (var file in new[] { "Program.cs", "CommunityApi.cs" })
        Assert(File.ReadAllText(Path.Combine(root, "Backend", file)).Contains("GrupAdiKarsilastirici.KayitliMiAsync", StringComparison.Ordinal), $"{file} ortak ad karşılaştırmasını kullanmalıydı.");
}

static async Task AiSetlistOrderRequestsJson()
{
    string? body = null;
    using var http = new HttpClient(new StubHandler(request =>
    {
        body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        return JsonResponse(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"düşünce {","thought":true},{"text":"{\"songs\":[{\"id\":7,\"reason\":\"Güçlü "},{"text":"açılış\"}]}"}]}}]}""");
    }));
    var song = new OrijinalSarki { Id = 7, Ad = "Açılış", SureSaniye = 180, SanatciId = 1 };
    var answer = await new GeminiAiServisi(http, "test-key", "gemini-test").SetlistOptimizeEtAsync(new Konser { KonserAdi = "Test", Mekan = "Test" }, [song]);
    Assert(SetlistSahneSiraCozumleyici.Coz(answer, [song]).Single().GecisNedeni == "Güçlü açılış", "Parçalara bölünen JSON yanıtı okunabilmeliydi.");
    using var sent = JsonDocument.Parse(body!);
    Assert(sent.RootElement.GetProperty("generationConfig").GetProperty("responseMimeType").GetString() == "application/json", "Sahne sırası JSON biçiminde istenmeliydi.");
}

static Task FirstConcertGridAndShortNoteAreHandled()
{
    var ui = Path.Combine(FindProjectRoot(), "UI");
    Assert(File.ReadAllText(Path.Combine(ui, "FrmSanatciPaneli.cs")).Contains("is null) view.PopulateColumns();", StringComparison.Ordinal), "İlk konserde eksik setlist sütunları oluşturulmalıydı.");
    Assert(File.ReadAllText(Path.Combine(ui, "GrupBasvuruDialog.cs")).Contains("Yöneticiye not en az 10 karakter olmalı.", StringComparison.Ordinal), "Kısa başvuru notu sessizce kapanmamalıydı.");
    return Task.CompletedTask;
}

static Task SwitchingAccountEndsAdminSession()
{
    var ui = Path.Combine(FindProjectRoot(), "UI");
    var shell = File.ReadAllText(Path.Combine(ui, "FrmGiris.cs"));
    var navigate = shell[shell.IndexOf("private void NavigateToPage(", StringComparison.Ordinal)..];
    navigate = navigate[..navigate.IndexOf("private void AnaSayfayaDon(", StringComparison.Ordinal)];
    Assert(navigate.Contains("page is FrmSanatciPaneli or FrmSeyirciOylama) OncekiAdminOturumunuBitir();", StringComparison.Ordinal),
        "Sanatçı veya seyirci girişi önceki admin oturumunu bitirmeliydi.");
    var end = shell[shell.IndexOf("private void OncekiAdminOturumunuBitir(", StringComparison.Ordinal)..];
    Assert(end.Contains("SetAdminSession(null);", StringComparison.Ordinal) && end.Contains("FrmAdminPaneli or FrmAdminHesapYonetimi or FrmAdminAiInceleme", StringComparison.Ordinal) &&
           end.Contains("YoneticiOturumunuKapatAsync(session)", StringComparison.Ordinal),
        "Admin butonu, geçmişteki admin sayfaları ve sunucudaki oturum birlikte kapanmalıydı.");
    return Task.CompletedTask;
}

static Task MemberSessionOpensOwnGroup()
{
    var root = FindProjectRoot();
    string Read(params string[] parts) => File.ReadAllText(Path.Combine([root, .. parts]));
    var api = Read("Backend", "CommunityApi.cs");
    var start = api.IndexOf("/api/members/artist-session", StringComparison.Ordinal);
    Assert(start > 0, "Üyenin grup oturumu ucu bulunmalıydı.");
    var endpoint = api[start..api.IndexOf("/api/group-requests", start, StringComparison.Ordinal)];
    Assert(endpoint.Contains("AddEndpointFilter(MemberAuth)", StringComparison.Ordinal) && endpoint.Contains("x.Id == memberId && x.EtkinMi && x.Rol == \"Sanatci\"", StringComparison.Ordinal),
        "Grup oturumu yalnız giriş yapmış üyenin kendi bağlı grubuna açılmalıydı.");
    var shell = Read("UI", "FrmGiris.cs");
    Assert(shell.Contains("\"Hesabım\"", StringComparison.Ordinal) && shell.Contains("AktifUyeOturumu() is { } session ? new FrmUyeProfili(session)", StringComparison.Ordinal) && shell.Contains("GrupOturumuAcAsync(session)", StringComparison.Ordinal),
        "Giriş yapan üye üst çubukta hesabını görmeli ve grubuna geçebilmeliydi.");
    var complete = shell[shell.IndexOf("private void UyeGirisiniTamamla(", StringComparison.Ordinal)..];
    complete = complete[..complete.IndexOf("private void AdminOturumunuKapat(", StringComparison.Ordinal)];
    Assert(complete.Contains("OncekiAdminOturumunuBitir();", StringComparison.Ordinal) && complete.Contains("AnaSayfayaDon();", StringComparison.Ordinal) && shell.Contains("Grubum: ", StringComparison.Ordinal),
        "Üye girişinden sonra oy verme ve grup butonunun olduğu ana sayfa açılmalıydı.");
    Assert(Read("UI", "FrmSanatciGiris.cs").Contains("catch (UnauthorizedAccessException ex)", StringComparison.Ordinal) && Read("UI", "BackendApiClient.cs").Contains("Şifre yanlış.", StringComparison.Ordinal),
        "Yanlış grup şifresi beklenmeyen hata gibi gösterilmemeliydi.");
    return Task.CompletedTask;
}

static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
    new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

static async Task CreateLegacyVoteTableAsync(Fixture fixture, bool duplicateVote, bool orphanVote = false)
{
    await using var db = fixture.NewContext();
    await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 0");
    db.Oylar.Add(new Oy { BiletId = fixture.TicketId, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
    await db.SaveChangesAsync();
    await db.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS IX_Oylar_BiletId_SarkiId");
    await db.Database.ExecuteSqlRawAsync("CREATE TABLE Oylar_legacy (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, BiletId INTEGER NOT NULL, KonserId INTEGER NOT NULL, SarkiId INTEGER NOT NULL, OyTarihi TEXT NOT NULL)");
    await db.Database.ExecuteSqlRawAsync("INSERT INTO Oylar_legacy SELECT Id, BiletId, KonserId, SarkiId, OyTarihi FROM Oylar");
    if (duplicateVote)
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Oylar_legacy (BiletId, KonserId, SarkiId, OyTarihi) SELECT BiletId, KonserId, SarkiId, OyTarihi FROM Oylar_legacy");
    if (orphanVote)
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Oylar_legacy (BiletId, KonserId, SarkiId, OyTarihi) VALUES (2147483647, 2147483647, 2147483647, CURRENT_TIMESTAMP)");
    await db.Database.ExecuteSqlRawAsync("DROP TABLE Oylar");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE Oylar_legacy RENAME TO Oylar");
    db.EnsureSchemaUpdates();
}

static async Task<HashSet<string>> GetVoteForeignKeyTablesAsync(KonserDbContext db)
{
    var connection = db.Database.GetDbConnection();
    if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync();
    try
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_key_list('Oylar')";
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync()) tables.Add(reader.GetString(2));
        return tables;
    }
    finally { await connection.CloseAsync(); }
}

static async Task<HashSet<string>> GetTableColumnsAsync(KonserDbContext db, string tableName)
{
    var connection = db.Database.GetDbConnection();
    var wasOpen = connection.State == System.Data.ConnectionState.Open;
    if (!wasOpen) await connection.OpenAsync();
    try
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info('{tableName}')";
        await using var reader = await command.ExecuteReaderAsync();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
        return columns;
    }
    finally { if (!wasOpen) await connection.CloseAsync(); }
}

static async Task<int> GetDatabaseSchemaVersionAsync(KonserDbContext db)
{
    var connection = db.Database.GetDbConnection();
    var wasOpen = connection.State == System.Data.ConnectionState.Open;
    if (!wasOpen) await connection.OpenAsync();
    try
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
    finally { if (!wasOpen) await connection.CloseAsync(); }
}

static async Task<bool> HasVoteUniqueIndexAsync(KonserDbContext db) =>
    await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE type='index' AND name='IX_Oylar_BiletId_SarkiId'").SingleAsync() > 0;

static async Task VotedSongCannotBeDeleted()
{
    await using var fixture = await Fixture.CreateAsync();
    await using (var db = fixture.NewContext())
    {
        db.Oylar.Add(new Oy { BiletId = fixture.TicketId, KonserId = fixture.ConcertId, SarkiId = fixture.SongOneId });
        await db.SaveChangesAsync();
    }
    await AssertThrowsAsync<InvalidOperationException>(() => DeleteSongAsync(fixture, fixture.ArtistId, fixture.SongOneId));
    await using var verify = fixture.NewContext();
    Assert(await verify.Sarkilar.AnyAsync(x => x.Id == fixture.SongOneId), "Oy geçmişi olan şarkı kalmalıydı.");
    Assert(await verify.Oylar.AnyAsync(x => x.SarkiId == fixture.SongOneId), "Oy kaydı korunmalıydı.");
    await AssertThrowsAsync<InvalidOperationException>(() => UpdateSongAsync(fixture, fixture.ArtistId, fixture.SongOneId, "Geçmişi değiştir", 99));
}

static async Task UnvotedSongCanBeDeleted()
{
    await using var fixture = await Fixture.CreateAsync();
    await DeleteSongAsync(fixture, fixture.ArtistId, fixture.SongOneId);
    await using var verify = fixture.NewContext();
    Assert(!await verify.Sarkilar.AnyAsync(x => x.Id == fixture.SongOneId), "Oyu olmayan şarkı silinmeliydi.");
}

static async Task OtherArtistSongCannotBeDeleted()
{
    await using var fixture = await Fixture.CreateAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => DeleteSongAsync(fixture, fixture.ArtistId, fixture.ForeignSongId));
    await using var verify = fixture.NewContext();
    Assert(await verify.Sarkilar.AnyAsync(x => x.Id == fixture.ForeignSongId), "Diğer grubun şarkısı kalmalıydı.");
}

static async Task OtherArtistSongCannotBeEdited()
{
    await using var fixture = await Fixture.CreateAsync();
    await AssertThrowsAsync<InvalidOperationException>(() => UpdateSongAsync(fixture, fixture.ArtistId, fixture.ForeignSongId, "Yetkisiz değişiklik", 240));
    await using var verify = fixture.NewContext();
    var song = await verify.Sarkilar.SingleAsync(x => x.Id == fixture.ForeignSongId);
    Assert(song.Ad == "Başka grup şarkısı" && song.SureSaniye == 200, "Diğer grubun şarkısı değişmemeliydi.");
}

static async Task DeleteSongAsync(Fixture fixture, int artistId, int songId)
{
    await using var db = fixture.NewContext();
    await new RepertuvarYonetimServisi(db).SarkiSilAsync(artistId, songId);
}

static async Task VoteAsync(Fixture fixture, int ticketId, IReadOnlyCollection<int> songIds)
{
    await using var db = fixture.NewContext();
    await new OyKullanmaServisi(db).OyVerAsync(ticketId, songIds);
}

static async Task SongDetailsCanBeUpdated()
{
    await using var fixture = await Fixture.CreateAsync();
    await UpdateSongAsync(fixture, fixture.ArtistId, fixture.SongOneId, "Düzenlenmiş şarkı", 252);
    await using var verify = fixture.NewContext();
    var song = await verify.Sarkilar.SingleAsync(x => x.Id == fixture.SongOneId);
    Assert(song.Ad == "Düzenlenmiş şarkı" && song.SureSaniye == 252 && song.SureFormatliGetir() == "4:12", "Ad ve süre doğru güncellenmeliydi.");
    await AssertThrowsAsync<InvalidOperationException>(() => UpdateSongAsync(fixture, fixture.ArtistId, fixture.SongOneId, "Hatalı süre", 0));
}

static async Task VotedSongCannotBeEdited()
{
    await using var fixture = await Fixture.CreateAsync();
    await VoteAsync(fixture, fixture.TicketId, [fixture.SongOneId]);
    await AssertThrowsAsync<InvalidOperationException>(() => UpdateSongAsync(fixture, fixture.ArtistId, fixture.SongOneId, "Değiştirilemez geçmiş", 245));
    await using var verify = fixture.NewContext();
    var song = await verify.Sarkilar.SingleAsync(x => x.Id == fixture.SongOneId);
    Assert(song.Ad == "İlk şarkı" && song.SureSaniye == 180, "Oy geçmişindeki ad ve süre değişmemeliydi.");
}

static async Task UpdateSongAsync(Fixture fixture, int artistId, int songId, string name, int seconds)
{
    await using var db = fixture.NewContext();
    await new RepertuvarYonetimServisi(db).SarkiBilgisiGuncelleAsync(artistId, songId, name, seconds);
}

static Task SongDurationCatalogIsComplete()
{
    var resource = typeof(OyKullanmaServisi).Assembly.GetManifestResourceStream("KonserSetlist.DataAccess.SarkiSureleri.json");
    Assert(resource is not null, "Gömülü süre kataloğu bulunamadı.");
    using (resource)
    {
        using var document = JsonDocument.Parse(resource!);
        var items = document.RootElement.EnumerateArray().ToArray();
        Assert(items.Length == 438, $"438 kayıt bekleniyordu, {items.Length} bulundu.");
        Assert(items.All(x => x.GetProperty("duration").GetInt32() > 0), "Sıfır/negatif süre bulundu.");
        Assert(items.All(x => Uri.TryCreate(x.GetProperty("source").GetString(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps), "Kaynak bağlantısı olmayan kayıt bulundu.");
    }
    return Task.CompletedTask;
}

static Task SetlistRuntimeIsCalculated()
{
    var songs = new Sarki[]
    {
        new OrijinalSarki { Ad = "Bir", SureSaniye = 245 },
        new CoverSarki { Ad = "İki", SureSaniye = 239 }
    };
    var seconds = SetlistSureHesaplayici.ToplamSaniye(songs);
    Assert(seconds == 484, "Toplam saniye 484 olmalıydı.");
    Assert(SetlistSureHesaplayici.Formatla(seconds) == "8 dk 4 sn", "Görünen süre 8 dk 4 sn olmalıydı.");
    Assert(SetlistSureHesaplayici.Formatla(0) == "0 sn", "Boş süre 0 sn görünmeliydi.");
    Assert(SetlistSureHesaplayici.Formatla(3843) == "1 sa 4 dk 3 sn", "Bir saati aşan süre saat/dakika/saniye göstermeliydi.");
    AssertThrows<ArgumentOutOfRangeException>(() => SetlistSureHesaplayici.Formatla(-1));
    return Task.CompletedTask;
}

static Regex GeneratedDemoPassword() => new("^Cb-[A-HJ-NP-Za-km-np-z2-9]{4}-[A-HJ-NP-Za-km-np-z2-9]{4}-[A-HJ-NP-Za-km-np-z2-9]{4}$");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertThrows<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"{typeof(TException).Name} bekleniyordu.");
}

static async Task AssertThrowsAsync<TException>(Func<Task> action) where TException : Exception
{
    try { await action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"{typeof(TException).Name} bekleniyordu.");
}

static async Task<Exception?> CaptureExceptionAsync(Func<Task> action)
{
    try { await action(); return null; }
    catch (Exception ex) { return ex; }
}

sealed class Fixture : IAsyncDisposable
{
    private readonly string _directory;
    private readonly DbContextOptions<KonserDbContext> _options;
    public int ArtistId { get; private init; }
    public int ForeignArtistId { get; private init; }
    public int ConcertId { get; private init; }
    public int TicketId { get; private init; }
    public int SongOneId { get; private init; }
    public int SongTwoId { get; private init; }
    public int SongThreeId { get; private init; }
    public int ForeignSongId { get; private init; }

    private Fixture(string directory, DbContextOptions<KonserDbContext> options) => (_directory, _options) = (directory, options);

    public KonserDbContext NewContext() => new(_options);
    public DbContextOptions<KonserDbContext> Options => _options;

    public static async Task<Fixture> CreateAsync(DateTime? concertDate = null)
    {
        var directory = Path.Combine(Path.GetTempPath(), "KonserSetlist-Checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<KonserDbContext>()
            .UseSqlite($"Data Source={Path.Combine(directory, "checks.db")};Default Timeout=1")
            .Options;
        await using var db = new KonserDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.EnsureSchemaUpdates();
        var home = new Sanatci { Ad = "Test grup", Tur = "Rock" };
        var other = new Sanatci { Ad = "Diğer grup", Tur = "Rock" };
        db.Sanatcilar.AddRange(home, other);
        await db.SaveChangesAsync();
        var concert = new Konser { KonserAdi = "Test konseri", Mekan = "Test", KonserTarihi = concertDate ?? DateTime.Today.AddDays(10), SanatciId = home.Id, MaxSetlistSarkiSayisi = 2 };
        db.Konserler.Add(concert);
        var ticket = new Bilet { SeriNo = "TEST-0001", Konser = concert };
        var first = new OrijinalSarki { Ad = "İlk şarkı", SureSaniye = 180, SanatciId = home.Id };
        var second = new OrijinalSarki { Ad = "İkinci şarkı", SureSaniye = 210, SanatciId = home.Id };
        var third = new OrijinalSarki { Ad = "Üçüncü şarkı", SureSaniye = 190, SanatciId = home.Id };
        var foreign = new OrijinalSarki { Ad = "Başka grup şarkısı", SureSaniye = 200, SanatciId = other.Id };
        db.Biletler.Add(ticket);
        db.Sarkilar.AddRange(first, second, third, foreign);
        await db.SaveChangesAsync();
        return new Fixture(directory, options)
        {
            ArtistId = home.Id,
            ForeignArtistId = other.Id,
            ConcertId = concert.Id,
            TicketId = ticket.Id,
            SongOneId = first.Id,
            SongTwoId = second.Id,
            SongThreeId = third.Id,
            ForeignSongId = foreign.Id
        };
    }

    public ValueTask DisposeAsync()
    {
        try { Directory.Delete(_directory, recursive: true); }
        catch (IOException) { }
        return ValueTask.CompletedTask;
    }
}

sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(respond(request));
}

static class LegacyMachineDpapi
{
    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob { public int Length; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public static string Protect(string value)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(value);
        var inputPointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, inputPointer, bytes.Length);
        var input = new DataBlob { Length = bytes.Length, Data = inputPointer };
        try
        {
            if (!CryptProtectData(ref input, "Legacy machine-scoped password", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output))
                throw new CryptographicException(Marshal.GetLastWin32Error());
            try
            {
                var encrypted = new byte[output.Length];
                Marshal.Copy(output.Data, encrypted, 0, encrypted.Length);
                return Convert.ToBase64String(encrypted);
            }
            finally { if (output.Data != IntPtr.Zero) LocalFree(output.Data); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            Marshal.FreeHGlobal(inputPointer);
        }
    }
}

sealed class FakeModerationSource : KonserSetlist.Business.Ajanlar.IModerasyonVeriKaynagi
{
    public int Calls { get; private set; }
    public Task<IReadOnlyList<KonserSetlist.Business.Ajanlar.ModerasyonBasvuruOzeti>> BekleyenBasvurularAsync(CancellationToken ct)
    {
        Calls++;
        return Task.FromResult<IReadOnlyList<KonserSetlist.Business.Ajanlar.ModerasyonBasvuruOzeti>>(
            [new(5, "Test grup", "Rock", "Merhaba", DateTime.UtcNow, true), new(6, "Yeni grup", "Pop", "Küçük salonlarda çalıyoruz.", DateTime.UtcNow, false)]);
    }
}

/// <summary>Her adımda önceden yazılmış araç çağrılarını döndüren, sonra son metni veren sahte model.</summary>
sealed class ScriptedAgentModel(params (string Name, string Args)[][] script) : KonserSetlist.Business.Ajanlar.IAjanModeli
{
    public string FinalText { get; set; } = "Tamam.";
    public string? Error { get; init; }
    public int Steps { get; private set; }
    public List<string> SeenResults { get; } = [];

    public Task<KonserSetlist.Business.Ajanlar.AjanModelYaniti> SiradakiAdimAsync(string sistemTalimati, IReadOnlyList<KonserSetlist.Business.Ajanlar.AjanTuru> gecmis,
        IReadOnlyList<KonserSetlist.Business.Ajanlar.IAjanAraci> araclar, CancellationToken ct)
    {
        if (Error is not null) return Task.FromResult(KonserSetlist.Business.Ajanlar.AjanModelYaniti.HataIle(Error));
        if (gecmis[^1].AracSonuclari is { } results)
            SeenResults.AddRange(results.Select(r => JsonSerializer.Serialize(r.Sonuc, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })));
        if (Steps >= script.Length) return Task.FromResult(KonserSetlist.Business.Ajanlar.AjanModelYaniti.Metin(FinalText));
        var calls = script[Steps++].Select(c => new KonserSetlist.Business.Ajanlar.AjanAracCagrisi(c.Name, JsonDocument.Parse(c.Args).RootElement.Clone())).ToList();
        return Task.FromResult(new KonserSetlist.Business.Ajanlar.AjanModelYaniti(null, calls));
    }
}
