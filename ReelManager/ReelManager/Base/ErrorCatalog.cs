namespace ReelManager.Base;

/// <param name="Code">Symbolic name. Part of the published API contract.</param>
/// <param name="Id">Stable RM-MODULE-NNNN number. Never reuse a retired number.</param>
/// <param name="Statuses">Allowed HTTP statuses. Empty for CLI, desktop, browser and background errors.</param>
public sealed record ErrorDefinition(string Code, string Id, int[] Statuses, string English, string Turkish, string CauseEn, string CauseTr)
{
    public string Module { get; } = Id.Split('-')[1];
}

/// <summary>
/// Single source for error codes. Erorr_Code.md and the browser and desktop message files are generated
/// from this list by tests/catalog.mjs, which also rejects drift.
/// </summary>
public static class ErrorCatalog
{
    public static IReadOnlyList<ErrorDefinition> Entries { get; } = new ErrorDefinition[]
    {
        new("INVALID_CREDENTIALS", "RM-AUTH-0001", [401], "Check your username and password.", "Kullanıcı adınızı ve parolanızı kontrol edin.", "Unknown account or wrong password.", "Hesap bilinmiyor veya parola yanlış."),
        new("ACCOUNT_DISABLED", "RM-AUTH-0002", [401,403], "Account unavailable. Contact your administrator.", "Hesap kullanılamıyor. Yöneticiyle görüşün.", "An administrator disabled the account.", "Hesap bir yönetici tarafından kapatıldı."),
        new("ACCOUNT_LOCKED", "RM-AUTH-0003", [423], "Account temporarily locked. Try again later.", "Hesap geçici olarak kilitlendi. Daha sonra deneyin.", "Too many failed passwords or verification codes.", "Çok sayıda hatalı parola veya doğrulama kodu girildi."),
        new("PASSWORD_CHANGE_REQUIRED", "RM-AUTH-0004", [403], "Change your temporary password to continue.", "Devam etmek için geçici parolanızı değiştirin.", "The account still uses a temporary password.", "Hesap hâlâ geçici parola kullanıyor."),
        new("WEAK_PASSWORD", "RM-AUTH-0005", [422], "Choose a password that meets the password policy.", "Parola politikasına uygun bir parola seçin.", "The password violates Security:PasswordPolicy or repeats the old one.", "Parola Security:PasswordPolicy kuralına uymuyor veya eskisiyle aynı."),
        new("INVALID_PASSWORD", "RM-AUTH-0006", [400], "Check your current password.", "Mevcut parolanızı kontrol edin.", "Password re-entry failed for a sensitive operation.", "Hassas işlem için girilen mevcut parola yanlış."),
        new("INVALID_RESET_TOKEN", "RM-AUTH-0007", [400], "Request a new password reset code.", "Yeni bir parola sıfırlama kodu isteyin.", "The code expired after 15 minutes, was used or was replaced.", "Kodun 15 dakikalık süresi doldu, kod kullanıldı veya yenilendi."),
        new("MAIL_UNAVAILABLE", "RM-AUTH-0008", [503], "Mail service unavailable. Contact your administrator.", "E-posta hizmeti kullanılamıyor. Yöneticiyle görüşün.", "SMTP is disabled or incomplete.", "SMTP kapalı veya eksik yapılandırılmış."),
        new("UNAUTHORIZED", "RM-AUTH-0009", [401], "Sign in to continue.", "Devam etmek için giriş yapın.", "Missing, expired or revoked session.", "Oturum yok, süresi dolmuş veya iptal edilmiş."),
        new("FORBIDDEN", "RM-PERM-0001", [403], "Ask your administrator for permission.", "Yöneticinizden işlem yetkisi isteyin.", "The role lacks the permission, or a protected record was targeted.", "Rolde izin yok veya korunan bir kayıt hedeflendi."),
        new("INVALID_SCOPE", "RM-KEY-0001", [403], "Select only permissions assigned to you.", "Yalnız size atanmış yetkileri seçin.", "An API key requested a permission its owner does not hold.", "API anahtarı, sahibinde olmayan bir izin istedi."),
        new("INVALID_MFA_CODE", "RM-MFA-0001", [401,422], "Check the verification or recovery code.", "Doğrulama veya kurtarma kodunu kontrol edin.", "Wrong, expired or already used verification code.", "Doğrulama kodu yanlış, süresi dolmuş veya kullanılmış."),
        new("MFA_ALREADY_ENABLED", "RM-MFA-0002", [409], "Two-factor authentication is already enabled.", "İki adımlı doğrulama zaten etkin.", "Setup was started on an enrolled account.", "Kurulum, doğrulaması zaten açık bir hesapta başlatıldı."),
        new("MFA_NOT_INITIALIZED", "RM-MFA-0003", [400], "Start two-factor setup first.", "Önce iki adımlı doğrulamayı kurun.", "No enrolment exists for this account.", "Bu hesap için başlatılmış kurulum yok."),
        new("TOKEN_REUSE_DETECTED", "RM-SESSION-0001", [401], "Session revoked after token reuse. Sign in again.", "Belirteç tekrar kullanıldı ve oturum kapatıldı. Yeniden giriş yapın.", "A rotated refresh token was presented again.", "Yenilenmiş bir belirteç yeniden sunuldu."),
        new("INVALID_REFRESH_TOKEN", "RM-SESSION-0002", [401], "Session expired or invalid. Sign in again.", "Oturum geçersiz veya süresi dolmuş. Yeniden giriş yapın.", "Unknown, expired or revoked refresh token.", "Yenileme belirteci bilinmiyor, süresi dolmuş veya iptal edilmiş."),
        new("API_ENDPOINT_NOT_FOUND", "RM-API-0001", [404], "Check the API address.", "API adresini kontrol edin.", "The client called a route this version does not provide.", "İstemci bu sürümde olmayan bir adresi çağırdı."),
        new("NOT_FOUND", "RM-API-0002", [404], "Record not found. Refresh the list.", "Kayıt bulunamadı. Listeyi yenileyin.", "The record was removed or the identifier is wrong.", "Kayıt kaldırıldı veya kimliği yanlış."),
        new("BAD_REQUEST", "RM-API-0003", [400], "Check the request format.", "İstek biçimini kontrol edin.", "Malformed JSON, a wrong field type or a missing required field.", "JSON bozuk, alan türü yanlış veya zorunlu alan eksik."),
        new("METHOD_NOT_ALLOWED", "RM-API-0004", [405], "Use a supported HTTP method.", "Desteklenen bir HTTP yöntemi kullanın.", "The route does not accept this HTTP method.", "Adres bu HTTP yöntemini kabul etmiyor."),
        new("TOO_LARGE", "RM-API-0005", [413], "Reduce the upload size.", "Yükleme boyutunu küçültün.", "The request exceeds the configured upload limit.", "İstek, yapılandırılmış yükleme sınırını aşıyor."),
        new("MEDIA_TYPE", "RM-API-0006", [415], "Check the content type.", "İçerik türünü kontrol edin.", "Unsupported Content-Type header.", "Content-Type başlığı desteklenmiyor."),
        new("RATE_LIMIT", "RM-API-0007", [429], "Too many requests. Wait before retrying.", "Çok fazla istek gönderildi. Yeniden denemeden önce bekleyin.", "The client address exceeded RateLimiting in one window.", "İstemci adresi tek pencerede RateLimiting sınırını aştı."),
        new("VALIDATION_ERROR", "RM-VAL-0001", [422], "Check the submitted values.", "Gönderilen değerleri kontrol edin.", "A value is out of range, too long or inconsistent.", "Bir değer sınır dışında, çok uzun veya tutarsız."),
        new("INVALID_QTY", "RM-VAL-0002", [422], "Check quantity, units and request key length.", "Miktarı, birimi ve işlem anahtarının uzunluğunu kontrol edin.", "Quantity is not positive, overflows, or the request key exceeds 191 characters.", "Miktar pozitif değil, taşıyor veya işlem anahtarı 191 karakteri aşıyor."),
        new("EMPTY_QUERY", "RM-VAL-0003", [422], "Enter a search term.", "Bir arama terimi girin.", "The search text is empty.", "Arama metni boş."),
        new("EMPTY_ITEMS", "RM-VAL-0004", [422], "Add at least one line.", "En az bir kalem ekleyin.", "The document has no lines.", "Belgede hiç kalem yok."),
        new("CONCURRENCY_CONFLICT", "RM-DB-0001", [409], "Data changed. Refresh before retrying.", "Veri değişti. Yeniden denemeden önce sayfayı yenileyin.", "Another operation changed the record first. Nothing was saved.", "Kaydı önce başka bir işlem değiştirdi. Hiçbir şey kaydedilmedi."),
        new("CONFLICT", "RM-DB-0002", [409], "A related or duplicate record prevents this change.", "İlişkili veya yinelenen bir kayıt değişikliği engelliyor.", "A unique value already exists or linked records block the change.", "Benzersiz bir değer zaten var veya bağlı kayıtlar değişikliği engelliyor."),
        new("DATABASE_NOT_CONFIGURED", "RM-DB-0003", [503], "Complete database setup.", "Veritabanı kurulumunu tamamlayın.", "ConnectionStrings.ReelManager is empty.", "ConnectionStrings.ReelManager boş."),
        new("DATABASE_CONNECTION_FAILED", "RM-DB-0004", [400], "Check SQL Server settings and connectivity.", "SQL Server ayarlarını ve bağlantıyı kontrol edin.", "Setup could not open or create the database.", "Kurulum veritabanını açamadı veya oluşturamadı."),
        new("INVALID_DATABASE", "RM-DB-0005", [400], "Select a database in connection settings.", "Bağlantı ayarlarında bir veritabanı seçin.", "The connection string has no database name.", "Bağlantı dizesinde veritabanı adı yok."),
        new("INVALID_DATABASE_NAME", "RM-DB-0006", [422], "Use 1–128 letters, digits, underscores or hyphens.", "Veritabanı adında 1–128 harf, rakam, alt çizgi veya tire kullanın.", "The name contains characters that are not allowed.", "Ad, izin verilmeyen karakterler içeriyor."),
        new("NON_EMPTY_DATABASE", "RM-DB-0007", [409], "Select an empty or existing ReelManager database.", "Boş veya mevcut bir ReelManager veritabanı seçin.", "The target contains tables that do not belong to ReelManager.", "Hedefte ReelManager dışı tablolar var."),
        new("SCHEMA_INSTALL_FAILED", "RM-MIG-0001", [500], "Schema installation failed. Review migration logs.", "Şema kurulamadı. Geçiş günlüklerini inceleyin.", "A T-SQL script failed and its transaction was rolled back.", "Bir T-SQL betiği başarısız oldu ve işlemi geri alındı."),
        new("MIGRATION_INVALID", "RM-MIG-0002", [422], "Check users, unique SKUs and unreserved balances before importing.", "Aktarımdan önce kullanıcıları, benzersiz SKU ve serbest stok miktarlarını denetleyin.", "The legacy payload contains invalid or reserved records.", "Eski veri geçersiz veya rezerve kayıt içeriyor."),
        new("EMPTY_MIGRATION_PAYLOAD", "RM-MIG-0003", [422], "Supply legacy users or components.", "Eski kullanıcı veya komponent kayıtlarını sağlayın.", "No users or components were supplied.", "Kullanıcı veya komponent gönderilmedi."),
        new("INSTALLER_LOCKED", "RM-INSTALL-0001", [403], "Setup is complete and locked.", "Kurulum tamamlandı ve kilitlendi.", "Setup was called on an installed server.", "Kurulu bir sunucuda kurulum çağrıldı."),
        new("INSTALL_IN_PROGRESS", "RM-INSTALL-0002", [409], "Wait for the running installation.", "Devam eden kurulumun bitmesini bekleyin.", "A second installation started within the lock.", "Kilit sürerken ikinci bir kurulum başlatıldı."),
        new("INVALID_SETUP_TOKEN", "RM-INSTALL-0003", [403], "Check the local setup token.", "Yerel kurulum anahtarını kontrol edin.", "The token is wrong or older than 24 hours.", "Anahtar yanlış veya 24 saatten eski."),
        new("LICENSE_REQUIRED", "RM-INSTALL-0004", [422], "Review and accept the license before installation.", "Kurulumdan önce lisansı inceleyip kabul edin.", "The AGPL-3.0 terms were not accepted.", "AGPL-3.0 koşulları kabul edilmedi."),
        new("INVALID_ALTERNATIVE", "RM-COMP-0001", [422], "Choose a different component.", "Farklı bir komponent seçin.", "A component was linked to itself.", "Komponent kendisine bağlanmak istendi."),
        new("UNSAFE_URL", "RM-COMP-0002", [422], "Use an approved datasheet address.", "İzin verilen bir veri sayfası adresi kullanın.", "The address is not a plain http or https URL.", "Adres düz bir http veya https URL değil."),
        new("UNSAFE_WEBHOOK_URL", "RM-WEBHOOK-0001", [422], "Choose an allowed webhook destination.", "İzin verilen bir webhook hedefi seçin.", "The target resolves to a private, loopback or reserved address.", "Hedef özel, yerel veya ayrılmış bir adrese çözümleniyor."),
        new("EMPTY_CODE", "RM-BAR-0001", [422], "Enter a barcode or QR value.", "Barkod veya QR değeri girin.", "The scanner sent an empty value.", "Okuyucu boş değer gönderdi."),
        new("INVALID_QR_CONTENT", "RM-QR-0001", [400], "Enter 1–512 characters.", "1–512 karakter girin.", "The QR text is empty or longer than 512 characters.", "QR metni boş veya 512 karakterden uzun."),
        new("INVALID_SPLIT_QUANTITY", "RM-REEL-0001", [422], "Leave available stock on the parent reel.", "Ana makarada kullanılabilir stok bırakın.", "The split would empty the parent or exceed its available stock.", "Bölme ana makarayı boşaltıyor veya kullanılabilir stoğu aşıyor."),
        new("INVALID_STATUS", "RM-REEL-0002", [422], "Select a supported reel status.", "Geçerli bir makara durumu seçin.", "The requested reel status does not exist.", "İstenen makara durumu tanımlı değil."),
        new("REEL_RESERVED", "RM-REEL-0003", [409], "Release reservations before changing this reel.", "Makarayı değiştirmeden önce rezervasyonları kaldırın.", "Reserved stock would leave its warehouse or status.", "Rezerve stok deposundan veya durumundan çıkacaktı."),
        new("REEL_MISMATCH", "RM-REEL-0004", [409], "Check the reel, component, status and warehouse.", "Makara, komponent, durum ve depoyu kontrol edin.", "The reel belongs to another component, warehouse or location.", "Makara başka bir komponente, depoya veya konuma ait."),
        new("INVALID_LOCATION", "RM-LOC-0001", [422], "Choose an active location in the selected warehouse.", "Seçili depoda etkin bir konum seçin.", "The location is inactive or belongs to another warehouse.", "Konum etkin değil veya başka bir depoya ait."),
        new("INSUFFICIENT_STOCK", "RM-STOCK-0001", [409], "Reduce demand or replenish available stock.", "Talebi azaltın veya kullanılabilir stoğu artırın.", "Requested quantity exceeds usable stock. Nothing was deducted.", "İstenen miktar kullanılabilir stoğu aşıyor. Stok düşülmedi."),
        new("NEGATIVE_STOCK", "RM-STOCK-0002", [409], "This adjustment would create negative stock.", "Düzeltme negatif stok oluşturacak.", "The correction exceeds the free quantity of the reel.", "Düzeltme makaranın serbest miktarını aşıyor."),
        new("INVALID_DELTA", "RM-STOCK-0003", [422], "Use a nonzero change within stock limits.", "Stok sınırları içinde sıfırdan farklı bir değişim girin.", "The change is zero or exceeds the supported range.", "Değişim sıfır veya desteklenen aralığın dışında."),
        new("IDEMPOTENCY_CONFLICT", "RM-STOCK-0004", [409], "Check the original operation before using another key.", "Başka anahtar kullanmadan önce ilk işlemi kontrol edin.", "The key was already used for a different operation.", "Anahtar daha önce farklı bir işlem için kullanıldı."),
        new("RESERVATION_LIMIT", "RM-RES-0001", [409], "Check remaining production demand and warehouse.", "Kalan üretim ihtiyacını ve depoyu kontrol edin.", "The order is closed, in another warehouse or already fully reserved.", "Emir kapalı, başka depoda veya ihtiyacı zaten rezerve."),
        new("BOM_REVISION_REQUIRED", "RM-BOM-0001", [422], "Choose a revision belonging to this project and BOM.", "Bu projeye ve ürün ağacına ait revizyonu seçin.", "The BOM has no active revision or it belongs to another project.", "BOM etkin revizyona sahip değil veya başka projeye ait."),
        new("BOM_UNMATCHED", "RM-BOM-0002", [422], "Match all required parts before production.", "Üretimden önce gerekli tüm parçaları eşleştirin.", "A required line has no active component.", "Zorunlu bir kalemin etkin komponenti yok."),
        new("PRODUCTION_OUTPUT", "RM-PROD-0001", [422], "Passed plus failed must equal the plan.", "Sağlam ve hatalı toplamı planlanan miktara eşit olmalı.", "Passed plus failed units differ from the planned quantity.", "Sağlam ve hatalı toplamı planlanan miktardan farklı."),
        new("INVALID_STATE", "RM-SYS-0002", [409], "Current status prevents this operation. Refresh the record.", "Mevcut durum işleme izin vermiyor. Kaydı yenileyin.", "The record already moved to a status that excludes this action.", "Kayıt, bu işlemi dışlayan bir duruma geçmiş."),
        new("CURRENCY_MISMATCH", "RM-BOM-0003", [422], "Use one currency for the BOM and consumed stock.", "Ürün ağacı ve tüketilen stok için aynı para birimini kullanın.", "Lines or reels use different currencies and no rate is defined.", "Kalem veya makaraların para birimi farklı ve kur tanımlı değil."),
        new("INVALID_PRICE", "RM-PO-0001", [422], "Check quantities, prices, costs and exchange rate.", "Miktarları, fiyatları, giderleri ve kuru kontrol edin.", "A price, cost or rate is negative or exceeds 14 integer digits.", "Fiyat, gider veya kur negatif ya da 14 tam basamağı aşıyor."),
        new("PO_CANCELLED", "RM-PO-0002", [409], "Cancelled orders cannot receive goods.", "İptal edilen siparişe mal kabul edilemez.", "Goods were booked against a cancelled order.", "İptal edilmiş siparişe mal kabul girildi."),
        new("INVALID_LINE", "RM-GR-0001", [404], "Select a line belonging to this order.", "Bu siparişe ait bir kalem seçin.", "The receipt line belongs to a different order.", "Mal kabul kalemi başka bir siparişe ait."),
        new("RECEIPT_LIMIT", "RM-GR-0002", [409], "Reduce the receipt to the outstanding quantity.", "Mal kabul miktarını kalan sipariş miktarına düşürün.", "The receipt exceeds the open quantity. Nothing was received.", "Mal kabul açık miktarı aşıyor. Hiçbir kalem işlenmedi."),
        new("RECEIPT_COMPLETE", "RM-GR-0003", [409], "The order has already been received in full.", "Siparişin tamamı zaten teslim alınmış.", "Every line of the order is already received.", "Siparişin tüm kalemleri zaten teslim alınmış."),
        new("CHECKSUM_MISMATCH", "RM-BKP-0001", [422], "Backup checksum mismatch. Use another verified backup.", "Yedek sağlama toplamı uyuşmuyor. Doğrulanmış başka bir yedek seçin.", "The backup file changed after it was created.", "Yedek dosyası oluşturulduktan sonra değişmiş."),
        new("MAINTENANCE_BUSY", "RM-RST-0001", [503], "Maintenance requires exclusive access. Contact the operator.", "Bakım için tek erişim gerekli. Sistem sorumlusuna başvurun.", "A restore is running, or other requests are still active.", "Geri yükleme sürüyor veya başka istekler hâlâ etkin."),
        new("PROVIDER_SETTINGS", "RM-INT-0001", [422], "Check priority, request rate and cache duration.", "Önceliği, istek sınırını ve önbellek süresini kontrol edin.", "Priority, rate or cache duration is out of range.", "Öncelik, istek sınırı veya önbellek süresi aralık dışında."),
        new("RESTORE_TARGET", "RM-RST-0002", [422], "Check the database identity and backup directory.", "Veritabanı kimliğini ve yedek dizinini kontrol edin.", "The backup belongs to another database or lies outside the backup folder.", "Yedek başka veritabanına ait veya yedek klasörünün dışında."),
        new("RESTORE_CONFIRMATION", "RM-RST-0003", [400], "Confirm the selected backup before restoring.", "Geri yüklemeden önce seçilen yedeği onaylayın.", "The RESTORE-<id> confirmation is missing.", "RESTORE-<id> onayı eksik."),
        new("UPDATE_UNAVAILABLE", "RM-UPD-0001", [503], "Release information unavailable. Try later.", "Sürüm bilgisi alınamadı. Daha sonra deneyin.", "GitHub Releases could not be reached or parsed.", "GitHub Releases erişilemedi veya yanıtı okunamadı."),
        new("IMPORT_FORMAT", "RM-IMP-0001", [400], "Use the correct CSV or XLSX template.", "İşleme uygun CSV veya XLSX şablonunu kullanın.", "Wrong header, extension, encoding, sheet count or size.", "Başlık, uzantı, kodlama, sayfa sayısı veya boyut hatalı."),
        new("IMPORT_ROW", "RM-IMP-0002", [422], "Check the indicated import row.", "Belirtilen içe aktarma satırını kontrol edin.", "One row is invalid. The whole file was rolled back.", "Bir satır geçersiz. Dosyanın tamamı geri alındı."),
        new("INTERNAL_ERROR", "RM-SYS-0001", [500], "Unexpected error. Share the correlation ID with support.", "Beklenmeyen hata. Destek ekibine takip numarasını iletin.", "An unexpected exception. Its details are in the server log.", "Beklenmeyen bir istisna. Ayrıntısı sunucu günlüğünde."),
        new("DATABASE_UNAVAILABLE", "RM-DB-0008", [503], "The database is unreachable. Try again shortly.", "Veritabanına ulaşılamıyor. Kısa süre sonra yeniden deneyin.", "SQL Server is stopped, unreachable or timed out.", "SQL Server durmuş, erişilemiyor veya zaman aşımına uğradı."),
        new("MIGRATION_FAILED", "RM-MIG-0004", [500], "The database update failed. Review the server log.", "Veritabanı güncellenemedi. Sunucu günlüğünü inceleyin.", "A pending script failed or an applied script was altered.", "Bekleyen bir betik başarısız oldu veya uygulanmış bir betik değiştirildi."),
        new("SCHEMA_OUTDATED", "RM-MIG-0005", [503], "The database must be updated first. An administrator applies the update under System health.", "Önce veritabanı güncellenmeli. Yönetici güncellemeyi Sistem sağlığı sayfasından uygular.", "The program was updated, but its database scripts were not applied yet.", "Program güncellendi, ancak veritabanı betikleri henüz uygulanmadı."),
        new("API_KEY_EXPIRY", "RM-KEY-0002", [422], "Choose a future expiry date.", "Gelecekte bir bitiş tarihi seçin.", "The requested expiry is in the past.", "İstenen bitiş tarihi geçmişte."),
        new("SELF_PROTECTION", "RM-USER-0001", [409], "You cannot apply this action to your own account.", "Bu işlemi kendi hesabınıza uygulayamazsınız.", "An administrator targeted the account in use.", "Yönetici, kullanmakta olduğu hesabı hedefledi."),
        new("PROTECTED_USER", "RM-USER-0002", [403], "Only a super administrator can change this account.", "Bu hesabı yalnız süper yönetici değiştirebilir.", "The target holds permissions the actor lacks.", "Hedef hesap, işlemi yapanda olmayan izinlere sahip."),
        new("ROLE_IN_USE", "RM-ROLE-0001", [409], "Move the users of this role first.", "Önce bu roldeki kullanıcıları taşıyın.", "Users are still assigned to the role.", "Role hâlâ kullanıcılar atanmış."),
        new("SETTING_INVALID", "RM-CONFIG-0001", [422], "Check the value. The previous settings were kept.", "Değeri kontrol edin. Önceki ayarlar korundu.", "The key is not editable or the value is out of range.", "Anahtar düzenlenemez veya değer aralık dışında."),
        new("CONFIG_WRITE_FAILED", "RM-CONFIG-0002", [500], "Settings could not be written. The previous settings were kept.", "Ayarlar yazılamadı. Önceki ayarlar korundu.", "appsettings.json is read-only, locked or corrupt.", "appsettings.json salt okunur, kilitli veya bozuk."),
        new("DUPLICATE_PART", "RM-COMP-0003", [409], "This manufacturer part number is already registered.", "Bu üretici parça numarası zaten kayıtlı.", "The same MPN exists for the same manufacturer.", "Aynı üreticide aynı MPN mevcut."),
        new("MSL_LEVEL", "RM-MSL-0001", [422], "Use MSL 1, 2, 2a, 3, 4, 5, 5a or 6.", "MSL 1, 2, 2a, 3, 4, 5, 5a veya 6 kullanın.", "The level is not defined in J-STD-020.", "Seviye J-STD-020 içinde tanımlı değil."),
        new("EXPOSURE_STATE", "RM-MSL-0002", [409], "Check whether the bag is already open or sealed.", "Paketin zaten açık veya kapalı olup olmadığını kontrol edin.", "An open reel was opened again, or a sealed one was sealed.", "Açık makara yeniden açılmak veya kapalı olan kapatılmak istendi."),
        new("MATERIAL_BLOCKED", "RM-LOT-0001", [409], "The reserved material expired or exceeded its floor life.", "Rezerve malzemenin son kullanma tarihi veya zemin ömrü dolmuş.", "Reserved reels must be baked, replaced or released first.", "Rezerve makaralar önce fırınlanmalı, değiştirilmeli veya serbest bırakılmalı."),
        new("WAREHOUSE_IN_USE", "RM-WH-0001", [409], "Move or remove the stock in this warehouse first.", "Önce bu depodaki stoğu taşıyın veya çıkarın.", "Reels, open orders or history still reference the warehouse.", "Makara, açık emir veya geçmiş kayıtlar depoya bağlı."),
        new("DEFAULT_WAREHOUSE", "RM-WH-0002", [409], "Choose another default warehouse first.", "Önce başka bir varsayılan depo seçin.", "The default warehouse cannot be closed.", "Varsayılan depo kapatılamaz."),
        new("LOCATION_IN_USE", "RM-LOC-0002", [409], "Move the stock and sub-locations first.", "Önce stoğu ve alt konumları taşıyın.", "Reels or child locations still use the location.", "Konumu kullanan makara veya alt konum var."),
        new("LOCATION_CYCLE", "RM-LOC-0003", [422], "A location cannot be placed under itself.", "Bir konum kendi altına yerleştirilemez.", "The new parent is the location itself or a descendant.", "Yeni üst konum, konumun kendisi veya alt konumu."),
        new("RESERVATION_EXPIRY", "RM-RES-0002", [422], "Choose a future expiry time.", "Gelecekte bir bitiş zamanı seçin.", "The reservation would already be expired.", "Rezervasyon oluşturulduğunda süresi dolmuş olacaktı."),
        new("REVISION_EXISTS", "RM-BOM-0004", [409], "Use a new revision code.", "Yeni bir revizyon kodu kullanın.", "The BOM already contains this revision code.", "BOM bu revizyon kodunu zaten içeriyor."),
        new("LABEL_TEMPLATE", "RM-LBL-0001", [422], "Check the label size, target and ZPL markers.", "Etiket boyutunu, hedefini ve ZPL işaretlerini kontrol edin.", "ZPL must start with ^XA, end with ^XZ and use known fields.", "ZPL ^XA ile başlamalı, ^XZ ile bitmeli ve bilinen alanları kullanmalı."),
        new("EXPORT_FORMAT", "RM-EXP-0001", [400], "Choose CSV, XLSX or JSON.", "CSV, XLSX veya JSON seçin.", "The requested export format is unknown.", "İstenen dışa aktarma biçimi tanımlı değil."),
        new("EXPORT_LIMIT", "RM-EXP-0002", [422], "Too many rows. Ask your administrator to raise the limit.", "Satır sayısı çok fazla. Yöneticiden sınırı artırmasını isteyin.", "The result exceeds Reporting:MaximumExportRows.", "Sonuç Reporting:MaximumExportRows değerini aşıyor."),
        new("BACKUP_FAILED", "RM-BKP-0002", [500], "The backup failed. Check disk space and SQL Server permissions.", "Yedekleme başarısız. Disk alanını ve SQL Server izinlerini kontrol edin.", "BACKUP DATABASE or RESTORE VERIFYONLY returned an error.", "BACKUP DATABASE veya RESTORE VERIFYONLY hata döndürdü."),
        new("RESTORE_FAILED", "RM-RST-0004", [500], "The restore failed. Do not retry before checking the database.", "Geri yükleme başarısız. Veritabanını kontrol etmeden yeniden denemeyin.", "RESTORE DATABASE or DBCC CHECKDB failed. The safety backup is intact.", "RESTORE DATABASE veya DBCC CHECKDB başarısız. Güvenlik yedeği duruyor."),
        new("WEBHOOK_EVENT", "RM-WEBHOOK-0002", [422], "Select at least one known event.", "Tanımlı en az bir olay seçin.", "The event name is not published by this version.", "Olay adı bu sürümde yayımlanmıyor."),
        new("WEBHOOK_DELIVERY", "RM-WEBHOOK-0003", [], "The webhook target did not accept the event.", "Webhook hedefi olayı kabul etmedi.", "Five attempts failed. The delivery list shows the last response.", "Beş deneme başarısız oldu. Son yanıt teslimat listesinde."),
        new("JOB_FAILED", "RM-JOB-0001", [], "A background task failed and will be retried.", "Bir arka plan görevi başarısız oldu ve yeniden denenecek.", "Cleanup, reservation release, scheduled backup or alerts raised an error.", "Temizlik, rezervasyon bırakma, zamanlanmış yedek veya uyarı görevi hata verdi."),
        new("CLI_UNKNOWN", "RM-CLI-0001", [], "Unsupported command. Run help for usage.", "Desteklenmeyen komut. Kullanım için help çalıştırın.", "The command or subcommand does not exist. Exit code 2.", "Komut veya alt komut yok. Çıkış kodu 2."),
        new("CLI_ARGUMENT", "RM-CLI-0002", [], "Check the command arguments.", "Komut bağımsız değişkenlerini kontrol edin.", "A required value or confirmation is missing. Exit code 2.", "Gerekli bir değer veya onay eksik. Çıkış kodu 2."),
        new("CLI_FAILED", "RM-CLI-0003", [], "The command failed. Check configuration and service availability.", "Komut başarısız. Yapılandırmayı ve hizmet erişimini kontrol edin.", "The operation returned an error. Exit code 1.", "İşlem hata döndürdü. Çıkış kodu 1."),
        new("NETWORK_ERROR", "RM-NET-0001", [], "The server cannot be reached. Check your connection.", "Sunucuya ulaşılamıyor. Bağlantınızı kontrol edin.", "The browser or desktop could not open a connection.", "Tarayıcı veya masaüstü bağlantı açamadı."),
        new("REQUEST_TIMEOUT", "RM-NET-0002", [], "The server did not answer in time. Check the result before retrying.", "Sunucu zamanında yanıt vermedi. Yinelemeden önce sonucu kontrol edin.", "No response within the client limit. The operation may have completed.", "İstemci süresinde yanıt gelmedi. İşlem tamamlanmış olabilir."),
        new("SERVER_URL", "RM-NET-0003", [], "Enter an HTTPS address without credentials or parameters.", "Kimlik bilgisi veya parametre içermeyen bir HTTPS adresi girin.", "Plain HTTP is accepted only for this computer.", "Düz HTTP yalnız bu bilgisayar için kabul edilir."),
        new("INVALID_RESPONSE", "RM-UI-0001", [], "Unexpected server response. Reload the page.", "Beklenmeyen sunucu yanıtı. Sayfayı yenileyin.", "The response is not valid ReelManager JSON.", "Yanıt geçerli ReelManager JSON verisi değil."),
        new("RENDER_FAILED", "RM-UI-0002", [], "This page could not be displayed. Reload it.", "Bu sayfa görüntülenemedi. Yeniden yükleyin.", "A component raised an error while rendering.", "Bir bileşen görüntülenirken hata verdi."),
        new("BACKEND_MISSING", "RM-DESK-0001", [], "The local server is not included in this package.", "Bu paket yerel sunucuyu içermiyor.", "The self-contained backend executable was not found.", "Bağımsız sunucu dosyası bulunamadı."),
        new("BACKEND_START", "RM-DESK-0002", [], "The local server did not start. Check its log folder.", "Yerel sunucu başlamadı. Günlük klasörünü kontrol edin.", "The process exited or never passed its health check.", "Süreç kapandı veya sağlık denetimini hiç geçemedi."),
        new("SECURE_STORAGE", "RM-DESK-0003", [], "Secure storage is unavailable. The address was not saved.", "Güvenli depolama kullanılamıyor. Adres kaydedilmedi.", "The operating system offers no encrypted key store.", "İşletim sistemi şifreli anahtar deposu sunmuyor."),
        new("IPC_BLOCKED", "RM-IPC-0001", [], "The desktop request was blocked.", "Masaüstü isteği engellendi.", "A message came from an untrusted frame.", "İleti güvenilmeyen bir çerçeveden geldi."),
    };

    private static readonly IReadOnlyDictionary<string, ErrorDefinition> Lookup = Entries.ToDictionary(e => e.Code);

    public static ErrorDefinition? Find(string? code) => code is not null && Lookup.TryGetValue(code, out var entry) ? entry : null;

    public static ErrorResponse Create(HttpContext context, string? code, int status, IReadOnlyList<string>? errors = null)
    {
        var entry = Find(code);
        if (entry is null || !entry.Statuses.Contains(status))
        {
            entry = Lookup["INTERNAL_ERROR"];
            status = 500;
            errors = null;
        }
        context.Items["ErrorCode"] = entry.Code;
        var language = context.Request.Headers.AcceptLanguage.ToString();
        var detail = language.StartsWith("tr", StringComparison.OrdinalIgnoreCase) ? entry.Turkish : entry.English;
        return new ErrorResponse
        {
            Type = "urn:reelmanager:error:" + entry.Code,
            Title = detail, Detail = detail, Status = status, Code = entry.Code, ErrorCode = entry.Id,
            Errors = errors is { Count: > 0 } ? errors : null,
            Instance = context.Request.Path, CorrelationId = context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier
        };
    }

    public static Task WriteAsync(HttpContext context, string code, int status, IReadOnlyList<string>? errors = null)
    {
        var error = Create(context, code, status, errors);
        context.Response.StatusCode = error.Status;
        return context.Response.WriteAsJsonAsync(error, JsonDefaults.Web, "application/problem+json", context.RequestAborted);
    }
}
