# ReelManager hata kodları

Bu dosya [ErrorCatalog.cs](ReelManager/ReelManager/Base/ErrorCatalog.cs) kaynağından üretilir. Elle düzenlemeyin, `node tests/catalog.mjs --write` çalıştırın.

- API yanıtı RFC 9457 biçimindedir. `errorCode` kalıcı numarayı, `code` önceki sürümlerden beri kullanılan sembolik adı, `correlationId` takip numarasını taşır.
- `Accept-Language: tr` Türkçe iletiyi seçer. Web ve masaüstü istemcileri HTTP dışı kodları bu katalogdan üretilen ileti dosyalarından okur.
- Başarısız isteklerin işlemi geri alınır. Hata yanıtı alan hiçbir çağrı stok, rezervasyon veya belge değiştirmez.
- Durum değiştiren başarısız çağrılar `AuditLogs.ErrorCode` alanına yazılır (429, 503 ve anonim 401 dışında). 5xx kodlarının ayrıntısı yalnız sunucu günlüğündedir.
- Sembolik adlar 4.5.0 sürümünde yayımlandı, numaralar bu çalışma ağacında eklendi. Kullanımdan kaldırılmış kod veya takma ad yoktur.
- CLI çıkış kodları: 0 başarı, 1 işlem hatası, 2 kullanım hatası.

| Modül | Kod sayısı |
|---|---:|
| [RM-API · REST API](#rm-api) | 7 |
| [RM-AUTH · Kimlik doğrulama](#rm-auth) | 9 |
| [RM-BAR · Barkod](#rm-bar) | 1 |
| [RM-BKP · Yedekleme](#rm-bkp) | 2 |
| [RM-BOM · BOM](#rm-bom) | 4 |
| [RM-CLI · Komut satırı](#rm-cli) | 3 |
| [RM-COMP · Komponent](#rm-comp) | 3 |
| [RM-CONFIG · Yapılandırma](#rm-config) | 2 |
| [RM-DB · Veritabanı](#rm-db) | 8 |
| [RM-DESK · Masaüstü](#rm-desk) | 3 |
| [RM-EXP · Dışa aktarma](#rm-exp) | 2 |
| [RM-GR · Mal kabul](#rm-gr) | 3 |
| [RM-IMP · İçe aktarma](#rm-imp) | 2 |
| [RM-INSTALL · Kurulum](#rm-install) | 4 |
| [RM-INT · Haricî entegrasyon](#rm-int) | 1 |
| [RM-IPC · Electron IPC](#rm-ipc) | 1 |
| [RM-JOB · Arka plan görevi](#rm-job) | 1 |
| [RM-KEY · API anahtarları](#rm-key) | 2 |
| [RM-LBL · Etiket](#rm-lbl) | 1 |
| [RM-LOC · Lokasyon](#rm-loc) | 3 |
| [RM-LOT · Lot ve son kullanma](#rm-lot) | 1 |
| [RM-MFA · İki adımlı doğrulama](#rm-mfa) | 3 |
| [RM-MIG · Migration](#rm-mig) | 5 |
| [RM-MSL · Nem hassasiyeti](#rm-msl) | 2 |
| [RM-NET · Ağ bağlantısı](#rm-net) | 3 |
| [RM-PERM · Yetkilendirme](#rm-perm) | 1 |
| [RM-PO · Satın alma siparişi](#rm-po) | 2 |
| [RM-PROD · Üretim](#rm-prod) | 1 |
| [RM-QR · QR kod](#rm-qr) | 1 |
| [RM-REEL · Fiziksel makara](#rm-reel) | 4 |
| [RM-RES · Rezervasyon](#rm-res) | 2 |
| [RM-ROLE · Rol](#rm-role) | 1 |
| [RM-RST · Geri yükleme](#rm-rst) | 4 |
| [RM-SESSION · Oturum](#rm-session) | 2 |
| [RM-STOCK · Stok](#rm-stock) | 4 |
| [RM-SYS · Genel sistem](#rm-sys) | 2 |
| [RM-UI · Web arayüzü](#rm-ui) | 2 |
| [RM-UPD · Güncelleme](#rm-upd) | 1 |
| [RM-USER · Kullanıcı](#rm-user) | 2 |
| [RM-VAL · Veri doğrulama](#rm-val) | 4 |
| [RM-WEBHOOK · Webhook](#rm-webhook) | 3 |
| [RM-WH · Depo](#rm-wh) | 2 |

<a id="rm-api"></a>
## RM-API · REST API

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-API-0001 — API_ENDPOINT_NOT_FOUND

| Alan | Değer |
|---|---|
| HTTP | 404 |
| Önem ve günlük düzeyi | Warning |
| TR | API adresini kontrol edin. |
| EN | Check the API address. |
| Neden | İstemci bu sürümde olmayan bir adresi çağırdı. |
| Cause | The client called a route this version does not provide. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [UnmatchedApiRoute.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/UnmatchedApiRoute.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-API-0002 — NOT_FOUND

| Alan | Değer |
|---|---|
| HTTP | 404 |
| Önem ve günlük düzeyi | Warning |
| TR | Kayıt bulunamadı. Listeyi yenileyin. |
| EN | Record not found. Refresh the list. |
| Neden | Kayıt kaldırıldı veya kimliği yanlış. |
| Cause | The record was removed or the identifier is wrong. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DomainExceptions.cs](ReelManager/ReelManager/Base/DomainExceptions.cs), [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs), [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs), [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs), [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) ve 8 dosya |
| Test | [refusals.mjs](tests/refusals.mjs), [workflows.mjs](tests/workflows.mjs), [lifecycle.mjs](tests/lifecycle.mjs), [recovery.mjs](tests/recovery.mjs), [RuleTests.cs](ReelManager/ReelManager.Tests/RuleTests.cs), [DomainTests.cs](ReelManager/ReelManager.Tests/DomainTests.cs) |

### RM-API-0003 — BAD_REQUEST

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | İstek biçimini kontrol edin. |
| EN | Check the request format. |
| Neden | JSON bozuk, alan türü yanlış veya zorunlu alan eksik. |
| Cause | Malformed JSON, a wrong field type or a missing required field. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AdminController.cs](ReelManager/ReelManager/Controllers/API/AdminController.cs), [ApplicationServiceExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/ApplicationServiceExtensions.cs), [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs), [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [workflows.mjs](tests/workflows.mjs), [install.mjs](tests/install.mjs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs) |

### RM-API-0004 — METHOD_NOT_ALLOWED

| Alan | Değer |
|---|---|
| HTTP | 405 |
| Önem ve günlük düzeyi | Warning |
| TR | Desteklenen bir HTTP yöntemi kullanın. |
| EN | Use a supported HTTP method. |
| Neden | Adres bu HTTP yöntemini kabul etmiyor. |
| Cause | The route does not accept this HTTP method. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [UnmatchedApiRoute.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/UnmatchedApiRoute.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-API-0005 — TOO_LARGE

| Alan | Değer |
|---|---|
| HTTP | 413 |
| Önem ve günlük düzeyi | Warning |
| TR | Yükleme boyutunu küçültün. |
| EN | Reduce the upload size. |
| Neden | İstek, yapılandırılmış yükleme sınırını aşıyor. |
| Cause | The request exceeds the configured upload limit. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs) |

### RM-API-0006 — MEDIA_TYPE

| Alan | Değer |
|---|---|
| HTTP | 415 |
| Önem ve günlük düzeyi | Warning |
| TR | İçerik türünü kontrol edin. |
| EN | Check the content type. |
| Neden | Content-Type başlığı desteklenmiyor. |
| Cause | Unsupported Content-Type header. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [UnmatchedApiRoute.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/UnmatchedApiRoute.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-API-0007 — RATE_LIMIT

| Alan | Değer |
|---|---|
| HTTP | 429 |
| Önem ve günlük düzeyi | Warning |
| TR | Çok fazla istek gönderildi. Yeniden denemeden önce bekleyin. |
| EN | Too many requests. Wait before retrying. |
| Neden | İstemci adresi tek pencerede RateLimiting sınırını aştı. |
| Cause | The client address exceeded RateLimiting in one window. |
| Yeniden deneme | Evet, bekleme süresinden sonra. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs) |
| Test | [contracts.mjs](tests/contracts.mjs) |

<a id="rm-auth"></a>
## RM-AUTH · Kimlik doğrulama

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-AUTH-0001 — INVALID_CREDENTIALS

| Alan | Değer |
|---|---|
| HTTP | 401 |
| Önem ve günlük düzeyi | Warning |
| TR | Kullanıcı adınızı ve parolanızı kontrol edin. |
| EN | Check your username and password. |
| Neden | Hesap bilinmiyor veya parola yanlış. |
| Cause | Unknown account or wrong password. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-AUTH-0002 — ACCOUNT_DISABLED

| Alan | Değer |
|---|---|
| HTTP | 401, 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Hesap kullanılamıyor. Yöneticiyle görüşün. |
| EN | Account unavailable. Contact your administrator. |
| Neden | Hesap bir yönetici tarafından kapatıldı. |
| Cause | An administrator disabled the account. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-AUTH-0003 — ACCOUNT_LOCKED

| Alan | Değer |
|---|---|
| HTTP | 423 |
| Önem ve günlük düzeyi | Warning |
| TR | Hesap geçici olarak kilitlendi. Daha sonra deneyin. |
| EN | Account temporarily locked. Try again later. |
| Neden | Çok sayıda hatalı parola veya doğrulama kodu girildi. |
| Cause | Too many failed passwords or verification codes. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs), [access.mjs](tests/access.mjs) |

### RM-AUTH-0004 — PASSWORD_CHANGE_REQUIRED

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Devam etmek için geçici parolanızı değiştirin. |
| EN | Change your temporary password to continue. |
| Neden | Hesap hâlâ geçici parola kullanıyor. |
| Cause | The account still uses a temporary password. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-AUTH-0005 — WEAK_PASSWORD

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Parola politikasına uygun bir parola seçin. |
| EN | Choose a password that meets the password policy. |
| Neden | Parola Security:PasswordPolicy kuralına uymuyor veya eskisiyle aynı. |
| Cause | The password violates Security:PasswordPolicy or repeats the old one. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs), [PasswordResetService.cs](ReelManager/ReelManager/Services/Authentication/PasswordResetService.cs), [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs), [SystemAdminService.cs](ReelManager/ReelManager/Services/System/SystemAdminService.cs), [UserAdminService.cs](ReelManager/ReelManager/Services/System/UserAdminService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs), [install.mjs](tests/install.mjs) |

### RM-AUTH-0006 — INVALID_PASSWORD

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | Mevcut parolanızı kontrol edin. |
| EN | Check your current password. |
| Neden | Hassas işlem için girilen mevcut parola yanlış. |
| Cause | Password re-entry failed for a sensitive operation. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AdminController.cs](ReelManager/ReelManager/Controllers/API/AdminController.cs), [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

### RM-AUTH-0007 — INVALID_RESET_TOKEN

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | Yeni bir parola sıfırlama kodu isteyin. |
| EN | Request a new password reset code. |
| Neden | Kodun 15 dakikalık süresi doldu, kod kullanıldı veya yenilendi. |
| Cause | The code expired after 15 minutes, was used or was replaced. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [PasswordResetService.cs](ReelManager/ReelManager/Services/Authentication/PasswordResetService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-AUTH-0008 — MAIL_UNAVAILABLE

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | E-posta hizmeti kullanılamıyor. Yöneticiyle görüşün. |
| EN | Mail service unavailable. Contact your administrator. |
| Neden | SMTP kapalı veya eksik yapılandırılmış. |
| Cause | SMTP is disabled or incomplete. |
| Yeniden deneme | Evet, hizmet dönünce. |
| Kaynak | [PasswordResetService.cs](ReelManager/ReelManager/Services/Authentication/PasswordResetService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-AUTH-0009 — UNAUTHORIZED

| Alan | Değer |
|---|---|
| HTTP | 401 |
| Önem ve günlük düzeyi | Warning |
| TR | Devam etmek için giriş yapın. |
| EN | Sign in to continue. |
| Neden | Oturum yok, süresi dolmuş veya iptal edilmiş. |
| Cause | Missing, expired or revoked session. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DomainExceptions.cs](ReelManager/ReelManager/Base/DomainExceptions.cs), [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [contracts.mjs](tests/contracts.mjs), [install.mjs](tests/install.mjs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs) |

<a id="rm-bar"></a>
## RM-BAR · Barkod

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-BAR-0001 — EMPTY_CODE

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Barkod veya QR değeri girin. |
| EN | Enter a barcode or QR value. |
| Neden | Okuyucu boş değer gönderdi. |
| Cause | The scanner sent an empty value. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-bkp"></a>
## RM-BKP · Yedekleme

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-BKP-0001 — CHECKSUM_MISMATCH

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Yedek sağlama toplamı uyuşmuyor. Doğrulanmış başka bir yedek seçin. |
| EN | Backup checksum mismatch. Use another verified backup. |
| Neden | Yedek dosyası oluşturulduktan sonra değişmiş. |
| Cause | The backup file changed after it was created. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

### RM-BKP-0002 — BACKUP_FAILED

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Error |
| TR | Yedekleme başarısız. Disk alanını ve SQL Server izinlerini kontrol edin. |
| EN | The backup failed. Check disk space and SQL Server permissions. |
| Neden | BACKUP DATABASE veya RESTORE VERIFYONLY hata döndürdü. |
| Cause | BACKUP DATABASE or RESTORE VERIFYONLY returned an error. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-bom"></a>
## RM-BOM · BOM

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-BOM-0001 — BOM_REVISION_REQUIRED

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Bu projeye ve ürün ağacına ait revizyonu seçin. |
| EN | Choose a revision belonging to this project and BOM. |
| Neden | BOM etkin revizyona sahip değil veya başka projeye ait. |
| Cause | The BOM has no active revision or it belongs to another project. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-BOM-0002 — BOM_UNMATCHED

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Üretimden önce gerekli tüm parçaları eşleştirin. |
| EN | Match all required parts before production. |
| Neden | Zorunlu bir kalemin etkin komponenti yok. |
| Cause | A required line has no active component. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-BOM-0003 — CURRENCY_MISMATCH

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Ürün ağacı ve tüketilen stok için aynı para birimini kullanın. |
| EN | Use one currency for the BOM and consumed stock. |
| Neden | Kalem veya makaraların para birimi farklı ve kur tanımlı değil. |
| Cause | Lines or reels use different currencies and no rate is defined. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-BOM-0004 — REVISION_EXISTS

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Yeni bir revizyon kodu kullanın. |
| EN | Use a new revision code. |
| Neden | BOM bu revizyon kodunu zaten içeriyor. |
| Cause | The BOM already contains this revision code. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-cli"></a>
## RM-CLI · Komut satırı

Yönetici: Sunucunun erişilebilir olduğunu ve istemci sürümünün eşleştiğini doğrulayın.

### RM-CLI-0001 — CLI_UNKNOWN

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Desteklenmeyen komut. Kullanım için help çalıştırın. |
| EN | Unsupported command. Run help for usage. |
| Neden | Komut veya alt komut yok. Çıkış kodu 2. |
| Cause | The command or subcommand does not exist. Exit code 2. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [CommandDispatcher.cs](ReelManager/ReelManager/Infrastructure/CLI/CommandDispatcher.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-CLI-0002 — CLI_ARGUMENT

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Komut bağımsız değişkenlerini kontrol edin. |
| EN | Check the command arguments. |
| Neden | Gerekli bir değer veya onay eksik. Çıkış kodu 2. |
| Cause | A required value or confirmation is missing. Exit code 2. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [CommandDispatcher.cs](ReelManager/ReelManager/Infrastructure/CLI/CommandDispatcher.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-CLI-0003 — CLI_FAILED

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Komut başarısız. Yapılandırmayı ve hizmet erişimini kontrol edin. |
| EN | The command failed. Check configuration and service availability. |
| Neden | İşlem hata döndürdü. Çıkış kodu 1. |
| Cause | The operation returned an error. Exit code 1. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [CommandDispatcher.cs](ReelManager/ReelManager/Infrastructure/CLI/CommandDispatcher.cs), [CliOutputFormatter.cs](ReelManager/ReelManager/Infrastructure/CLI/Output/CliOutputFormatter.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-comp"></a>
## RM-COMP · Komponent

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-COMP-0001 — INVALID_ALTERNATIVE

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Farklı bir komponent seçin. |
| EN | Choose a different component. |
| Neden | Komponent kendisine bağlanmak istendi. |
| Cause | A component was linked to itself. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-COMP-0002 — UNSAFE_URL

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | İzin verilen bir veri sayfası adresi kullanın. |
| EN | Use an approved datasheet address. |
| Neden | Adres düz bir http veya https URL değil. |
| Cause | The address is not a plain http or https URL. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-COMP-0003 — DUPLICATE_PART

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Bu üretici parça numarası zaten kayıtlı. |
| EN | This manufacturer part number is already registered. |
| Neden | Aynı üreticide aynı MPN mevcut. |
| Cause | The same MPN exists for the same manufacturer. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-config"></a>
## RM-CONFIG · Yapılandırma

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-CONFIG-0001 — SETTING_INVALID

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Değeri kontrol edin. Önceki ayarlar korundu. |
| EN | Check the value. The previous settings were kept. |
| Neden | Anahtar düzenlenemez veya değer aralık dışında. |
| Cause | The key is not editable or the value is out of range. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AdminController.cs](ReelManager/ReelManager/Controllers/API/AdminController.cs), [AppSettingsService.cs](ReelManager/ReelManager/Services/Configuration/AppSettingsService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-CONFIG-0002 — CONFIG_WRITE_FAILED

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Error |
| TR | Ayarlar yazılamadı. Önceki ayarlar korundu. |
| EN | Settings could not be written. The previous settings were kept. |
| Neden | appsettings.json salt okunur, kilitli veya bozuk. |
| Cause | appsettings.json is read-only, locked or corrupt. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AppSettingsService.cs](ReelManager/ReelManager/Services/Configuration/AppSettingsService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-db"></a>
## RM-DB · Veritabanı

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-DB-0001 — CONCURRENCY_CONFLICT

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Veri değişti. Yeniden denemeden önce sayfayı yenileyin. |
| EN | Data changed. Refresh before retrying. |
| Neden | Kaydı önce başka bir işlem değiştirdi. Hiçbir şey kaydedilmedi. |
| Cause | Another operation changed the record first. Nothing was saved. |
| Yeniden deneme | Evet, kayıt yeniden okunduktan sonra. |
| Kaynak | [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs), [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs), [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs), [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs), [AccessManagement.cs](ReelManager/ReelManager/Services/System/AccessManagement.cs) |
| Test | [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

### RM-DB-0002 — CONFLICT

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | İlişkili veya yinelenen bir kayıt değişikliği engelliyor. |
| EN | A related or duplicate record prevents this change. |
| Neden | Benzersiz bir değer zaten var veya bağlı kayıtlar değişikliği engelliyor. |
| Cause | A unique value already exists or linked records block the change. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DomainExceptions.cs](ReelManager/ReelManager/Base/DomainExceptions.cs), [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs), [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs), [LegacyMigrationService.cs](ReelManager/ReelManager/Services/Database/LegacyMigrationService.cs), [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs), [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) ve 3 dosya |
| Test | [workflows.mjs](tests/workflows.mjs), [install.mjs](tests/install.mjs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs), [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

### RM-DB-0003 — DATABASE_NOT_CONFIGURED

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | Veritabanı kurulumunu tamamlayın. |
| EN | Complete database setup. |
| Neden | ConnectionStrings.ReelManager boş. |
| Cause | ConnectionStrings.ReelManager is empty. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DbConnectionFactory.cs](ReelManager/ReelManager/DAL/Connections/DbConnectionFactory.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-DB-0004 — DATABASE_CONNECTION_FAILED

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | SQL Server ayarlarını ve bağlantıyı kontrol edin. |
| EN | Check SQL Server settings and connectivity. |
| Neden | Kurulum veritabanını açamadı veya oluşturamadı. |
| Cause | Setup could not open or create the database. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-DB-0005 — INVALID_DATABASE

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | Bağlantı ayarlarında bir veritabanı seçin. |
| EN | Select a database in connection settings. |
| Neden | Bağlantı dizesinde veritabanı adı yok. |
| Cause | The connection string has no database name. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-DB-0006 — INVALID_DATABASE_NAME

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Veritabanı adında 1–128 harf, rakam, alt çizgi veya tire kullanın. |
| EN | Use 1–128 letters, digits, underscores or hyphens. |
| Neden | Ad, izin verilmeyen karakterler içeriyor. |
| Cause | The name contains characters that are not allowed. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-DB-0007 — NON_EMPTY_DATABASE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Boş veya mevcut bir ReelManager veritabanı seçin. |
| EN | Select an empty or existing ReelManager database. |
| Neden | Hedefte ReelManager dışı tablolar var. |
| Cause | The target contains tables that do not belong to ReelManager. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-DB-0008 — DATABASE_UNAVAILABLE

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | Veritabanına ulaşılamıyor. Kısa süre sonra yeniden deneyin. |
| EN | The database is unreachable. Try again shortly. |
| Neden | SQL Server durmuş, erişilemiyor veya zaman aşımına uğradı. |
| Cause | SQL Server is stopped, unreachable or timed out. |
| Yeniden deneme | Evet, hizmet dönünce. |
| Kaynak | [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs) |
| Test | [outage.mjs](tests/outage.mjs), [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

<a id="rm-desk"></a>
## RM-DESK · Masaüstü

Yönetici: Sunucunun erişilebilir olduğunu ve istemci sürümünün eşleştiğini doğrulayın.

### RM-DESK-0001 — BACKEND_MISSING

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Bu paket yerel sunucuyu içermiyor. |
| EN | The local server is not included in this package. |
| Neden | Bağımsız sunucu dosyası bulunamadı. |
| Cause | The self-contained backend executable was not found. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [localBackendManager.ts](ReelManagerDeskop/ReelManagerDeskop/electron/backend/localBackendManager.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-DESK-0002 — BACKEND_START

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Yerel sunucu başlamadı. Günlük klasörünü kontrol edin. |
| EN | The local server did not start. Check its log folder. |
| Neden | Süreç kapandı veya sağlık denetimini hiç geçemedi. |
| Cause | The process exited or never passed its health check. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [localBackendManager.ts](ReelManagerDeskop/ReelManagerDeskop/electron/backend/localBackendManager.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts), [main.tsx](ReelManagerDeskop/ReelManagerDeskop/src/main.tsx) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-DESK-0003 — SECURE_STORAGE

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Güvenli depolama kullanılamıyor. Adres kaydedilmedi. |
| EN | Secure storage is unavailable. The address was not saved. |
| Neden | İşletim sistemi şifreli anahtar deposu sunmuyor. |
| Cause | The operating system offers no encrypted key store. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts), [main.tsx](ReelManagerDeskop/ReelManagerDeskop/src/main.tsx) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-exp"></a>
## RM-EXP · Dışa aktarma

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-EXP-0001 — EXPORT_FORMAT

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | CSV, XLSX veya JSON seçin. |
| EN | Choose CSV, XLSX or JSON. |
| Neden | İstenen dışa aktarma biçimi tanımlı değil. |
| Cause | The requested export format is unknown. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-EXP-0002 — EXPORT_LIMIT

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Satır sayısı çok fazla. Yöneticiden sınırı artırmasını isteyin. |
| EN | Too many rows. Ask your administrator to raise the limit. |
| Neden | Sonuç Reporting:MaximumExportRows değerini aşıyor. |
| Cause | The result exceeds Reporting:MaximumExportRows. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-gr"></a>
## RM-GR · Mal kabul

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-GR-0001 — INVALID_LINE

| Alan | Değer |
|---|---|
| HTTP | 404 |
| Önem ve günlük düzeyi | Warning |
| TR | Bu siparişe ait bir kalem seçin. |
| EN | Select a line belonging to this order. |
| Neden | Mal kabul kalemi başka bir siparişe ait. |
| Cause | The receipt line belongs to a different order. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-GR-0002 — RECEIPT_LIMIT

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Mal kabul miktarını kalan sipariş miktarına düşürün. |
| EN | Reduce the receipt to the outstanding quantity. |
| Neden | Mal kabul açık miktarı aşıyor. Hiçbir kalem işlenmedi. |
| Cause | The receipt exceeds the open quantity. Nothing was received. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-GR-0003 — RECEIPT_COMPLETE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Siparişin tamamı zaten teslim alınmış. |
| EN | The order has already been received in full. |
| Neden | Siparişin tüm kalemleri zaten teslim alınmış. |
| Cause | Every line of the order is already received. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

<a id="rm-imp"></a>
## RM-IMP · İçe aktarma

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-IMP-0001 — IMPORT_FORMAT

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | İşleme uygun CSV veya XLSX şablonunu kullanın. |
| EN | Use the correct CSV or XLSX template. |
| Neden | Başlık, uzantı, kodlama, sayfa sayısı veya boyut hatalı. |
| Cause | Wrong header, extension, encoding, sheet count or size. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [ComponentImportService.cs](ReelManager/ReelManager/Services/Components/ComponentImportService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-IMP-0002 — IMPORT_ROW

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Belirtilen içe aktarma satırını kontrol edin. |
| EN | Check the indicated import row. |
| Neden | Bir satır geçersiz. Dosyanın tamamı geri alındı. |
| Cause | One row is invalid. The whole file was rolled back. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [FormDialog.tsx](ReelManager/ReelManager/ClientApp/src/components/dialogs/FormDialog.tsx), [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [ComponentImportService.cs](ReelManager/ReelManager/Services/Components/ComponentImportService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [workflows.mjs](tests/workflows.mjs), [contracts.mjs](tests/contracts.mjs) |

<a id="rm-install"></a>
## RM-INSTALL · Kurulum

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-INSTALL-0001 — INSTALLER_LOCKED

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Kurulum tamamlandı ve kilitlendi. |
| EN | Setup is complete and locked. |
| Neden | Kurulu bir sunucuda kurulum çağrıldı. |
| Cause | Setup was called on an installed server. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerController.cs](ReelManager/ReelManager/Controllers/Installer/InstallerController.cs), [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-INSTALL-0002 — INSTALL_IN_PROGRESS

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Devam eden kurulumun bitmesini bekleyin. |
| EN | Wait for the running installation. |
| Neden | Kilit sürerken ikinci bir kurulum başlatıldı. |
| Cause | A second installation started within the lock. |
| Yeniden deneme | Evet, hizmet dönünce. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-INSTALL-0003 — INVALID_SETUP_TOKEN

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Yerel kurulum anahtarını kontrol edin. |
| EN | Check the local setup token. |
| Neden | Anahtar yanlış veya 24 saatten eski. |
| Cause | The token is wrong or older than 24 hours. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

### RM-INSTALL-0004 — LICENSE_REQUIRED

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Kurulumdan önce lisansı inceleyip kabul edin. |
| EN | Review and accept the license before installation. |
| Neden | AGPL-3.0 koşulları kabul edilmedi. |
| Cause | The AGPL-3.0 terms were not accepted. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | [install.mjs](tests/install.mjs) |

<a id="rm-int"></a>
## RM-INT · Haricî entegrasyon

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-INT-0001 — PROVIDER_SETTINGS

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Önceliği, istek sınırını ve önbellek süresini kontrol edin. |
| EN | Check priority, request rate and cache duration. |
| Neden | Öncelik, istek sınırı veya önbellek süresi aralık dışında. |
| Cause | Priority, rate or cache duration is out of range. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [SystemAdminService.cs](ReelManager/ReelManager/Services/System/SystemAdminService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-ipc"></a>
## RM-IPC · Electron IPC

Yönetici: Sunucunun erişilebilir olduğunu ve istemci sürümünün eşleştiğini doğrulayın.

### RM-IPC-0001 — IPC_BLOCKED

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Masaüstü isteği engellendi. |
| EN | The desktop request was blocked. |
| Neden | İleti güvenilmeyen bir çerçeveden geldi. |
| Cause | A message came from an untrusted frame. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [registerIpcHandlers.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/registerIpcHandlers.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts), [main.tsx](ReelManagerDeskop/ReelManagerDeskop/src/main.tsx) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-job"></a>
## RM-JOB · Arka plan görevi

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-JOB-0001 — JOB_FAILED

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Bir arka plan görevi başarısız oldu ve yeniden denenecek. |
| EN | A background task failed and will be retried. |
| Neden | Temizlik, rezervasyon bırakma, zamanlanmış yedek veya uyarı görevi hata verdi. |
| Cause | Cleanup, reservation release, scheduled backup or alerts raised an error. |
| Yeniden deneme | Sistem kendisi yineler. |
| Kaynak | [MaintenanceBackgroundService.cs](ReelManager/ReelManager/Infrastructure/BackgroundServices/MaintenanceBackgroundService.cs), [MaintenanceService.cs](ReelManager/ReelManager/Services/Operations/MaintenanceService.cs), [WebhookDispatcher.cs](ReelManager/ReelManager/Services/Webhooks/WebhookDispatcher.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-key"></a>
## RM-KEY · API anahtarları

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-KEY-0001 — INVALID_SCOPE

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Yalnız size atanmış yetkileri seçin. |
| EN | Select only permissions assigned to you. |
| Neden | API anahtarı, sahibinde olmayan bir izin istedi. |
| Cause | An API key requested a permission its owner does not hold. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [SystemAdminService.cs](ReelManager/ReelManager/Services/System/SystemAdminService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-KEY-0002 — API_KEY_EXPIRY

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Gelecekte bir bitiş tarihi seçin. |
| EN | Choose a future expiry date. |
| Neden | İstenen bitiş tarihi geçmişte. |
| Cause | The requested expiry is in the past. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [SystemAdminService.cs](ReelManager/ReelManager/Services/System/SystemAdminService.cs) |
| Test | [contracts.mjs](tests/contracts.mjs) |

<a id="rm-lbl"></a>
## RM-LBL · Etiket

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-LBL-0001 — LABEL_TEMPLATE

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Etiket boyutunu, hedefini ve ZPL işaretlerini kontrol edin. |
| EN | Check the label size, target and ZPL markers. |
| Neden | ZPL ^XA ile başlamalı, ^XZ ile bitmeli ve bilinen alanları kullanmalı. |
| Cause | ZPL must start with ^XA, end with ^XZ and use known fields. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-loc"></a>
## RM-LOC · Lokasyon

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-LOC-0001 — INVALID_LOCATION

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Seçili depoda etkin bir konum seçin. |
| EN | Choose an active location in the selected warehouse. |
| Neden | Konum etkin değil veya başka bir depoya ait. |
| Cause | The location is inactive or belongs to another warehouse. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ComponentImportService.cs](ReelManager/ReelManager/Services/Components/ComponentImportService.cs), [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs), [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-LOC-0002 — LOCATION_IN_USE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Önce stoğu ve alt konumları taşıyın. |
| EN | Move the stock and sub-locations first. |
| Neden | Konumu kullanan makara veya alt konum var. |
| Cause | Reels or child locations still use the location. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-LOC-0003 — LOCATION_CYCLE

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Bir konum kendi altına yerleştirilemez. |
| EN | A location cannot be placed under itself. |
| Neden | Yeni üst konum, konumun kendisi veya alt konumu. |
| Cause | The new parent is the location itself or a descendant. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-lot"></a>
## RM-LOT · Lot ve son kullanma

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-LOT-0001 — MATERIAL_BLOCKED

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Rezerve malzemenin son kullanma tarihi veya zemin ömrü dolmuş. |
| EN | The reserved material expired or exceeded its floor life. |
| Neden | Rezerve makaralar önce fırınlanmalı, değiştirilmeli veya serbest bırakılmalı. |
| Cause | Reserved reels must be baked, replaced or released first. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-mfa"></a>
## RM-MFA · İki adımlı doğrulama

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-MFA-0001 — INVALID_MFA_CODE

| Alan | Değer |
|---|---|
| HTTP | 401, 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Doğrulama veya kurtarma kodunu kontrol edin. |
| EN | Check the verification or recovery code. |
| Neden | Doğrulama kodu yanlış, süresi dolmuş veya kullanılmış. |
| Cause | Wrong, expired or already used verification code. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-MFA-0002 — MFA_ALREADY_ENABLED

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | İki adımlı doğrulama zaten etkin. |
| EN | Two-factor authentication is already enabled. |
| Neden | Kurulum, doğrulaması zaten açık bir hesapta başlatıldı. |
| Cause | Setup was started on an enrolled account. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-MFA-0003 — MFA_NOT_INITIALIZED

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | Önce iki adımlı doğrulamayı kurun. |
| EN | Start two-factor setup first. |
| Neden | Bu hesap için başlatılmış kurulum yok. |
| Cause | No enrolment exists for this account. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-mig"></a>
## RM-MIG · Migration

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-MIG-0001 — SCHEMA_INSTALL_FAILED

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Error |
| TR | Şema kurulamadı. Geçiş günlüklerini inceleyin. |
| EN | Schema installation failed. Review migration logs. |
| Neden | Bir T-SQL betiği başarısız oldu ve işlemi geri alındı. |
| Cause | A T-SQL script failed and its transaction was rolled back. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-MIG-0002 — MIGRATION_INVALID

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Aktarımdan önce kullanıcıları, benzersiz SKU ve serbest stok miktarlarını denetleyin. |
| EN | Check users, unique SKUs and unreserved balances before importing. |
| Neden | Eski veri geçersiz veya rezerve kayıt içeriyor. |
| Cause | The legacy payload contains invalid or reserved records. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [LegacyMigrationService.cs](ReelManager/ReelManager/Services/Database/LegacyMigrationService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-MIG-0003 — EMPTY_MIGRATION_PAYLOAD

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Eski kullanıcı veya komponent kayıtlarını sağlayın. |
| EN | Supply legacy users or components. |
| Neden | Kullanıcı veya komponent gönderilmedi. |
| Cause | No users or components were supplied. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [LegacyMigrationService.cs](ReelManager/ReelManager/Services/Database/LegacyMigrationService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-MIG-0004 — MIGRATION_FAILED

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Critical |
| TR | Veritabanı güncellenemedi. Sunucu günlüğünü inceleyin. |
| EN | The database update failed. Review the server log. |
| Neden | Bekleyen bir betik başarısız oldu veya uygulanmış bir betik değiştirildi. |
| Cause | A pending script failed or an applied script was altered. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [Program.cs](ReelManager/ReelManager/Program.cs), [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs), [HealthService.cs](ReelManager/ReelManager/Services/Operations/HealthService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-MIG-0005 — SCHEMA_OUTDATED

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | Önce veritabanı güncellenmeli. Yönetici güncellemeyi Sistem sağlığı sayfasından uygular. |
| EN | The database must be updated first. An administrator applies the update under System health. |
| Neden | Program güncellendi, ancak veritabanı betikleri henüz uygulanmadı. |
| Cause | The program was updated, but its database scripts were not applied yet. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

<a id="rm-msl"></a>
## RM-MSL · Nem hassasiyeti

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-MSL-0001 — MSL_LEVEL

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | MSL 1, 2, 2a, 3, 4, 5, 5a veya 6 kullanın. |
| EN | Use MSL 1, 2, 2a, 3, 4, 5, 5a or 6. |
| Neden | Seviye J-STD-020 içinde tanımlı değil. |
| Cause | The level is not defined in J-STD-020. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs), [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-MSL-0002 — EXPOSURE_STATE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Paketin zaten açık veya kapalı olup olmadığını kontrol edin. |
| EN | Check whether the bag is already open or sealed. |
| Neden | Açık makara yeniden açılmak veya kapalı olan kapatılmak istendi. |
| Cause | An open reel was opened again, or a sealed one was sealed. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-net"></a>
## RM-NET · Ağ bağlantısı

Yönetici: Sunucunun erişilebilir olduğunu ve istemci sürümünün eşleştiğini doğrulayın.

### RM-NET-0001 — NETWORK_ERROR

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Sunucuya ulaşılamıyor. Bağlantınızı kontrol edin. |
| EN | The server cannot be reached. Check your connection. |
| Neden | Tarayıcı veya masaüstü bağlantı açamadı. |
| Cause | The browser or desktop could not open a connection. |
| Yeniden deneme | Okuma için evet. Yazmada önce sonucu kontrol edin, aynı işlem anahtarıyla yineleyin. |
| Kaynak | [api.ts](ReelManager/ReelManager/ClientApp/src/services/api.ts), [RemoteApiCommands.cs](ReelManager/ReelManager/Infrastructure/CLI/Commands/RemoteApiCommands.cs), [registerIpcHandlers.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/registerIpcHandlers.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts), [main.tsx](ReelManagerDeskop/ReelManagerDeskop/src/main.tsx) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-NET-0002 — REQUEST_TIMEOUT

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Sunucu zamanında yanıt vermedi. Yinelemeden önce sonucu kontrol edin. |
| EN | The server did not answer in time. Check the result before retrying. |
| Neden | İstemci süresinde yanıt gelmedi. İşlem tamamlanmış olabilir. |
| Cause | No response within the client limit. The operation may have completed. |
| Yeniden deneme | Okuma için evet. Yazmada önce sonucu kontrol edin, aynı işlem anahtarıyla yineleyin. |
| Kaynak | [api.ts](ReelManager/ReelManager/ClientApp/src/services/api.ts), [RemoteApiCommands.cs](ReelManager/ReelManager/Infrastructure/CLI/Commands/RemoteApiCommands.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-NET-0003 — SERVER_URL

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Kimlik bilgisi veya parametre içermeyen bir HTTPS adresi girin. |
| EN | Enter an HTTPS address without credentials or parameters. |
| Neden | Düz HTTP yalnız bu bilgisayar için kabul edilir. |
| Cause | Plain HTTP is accepted only for this computer. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [RemoteApiCommands.cs](ReelManager/ReelManager/Infrastructure/CLI/Commands/RemoteApiCommands.cs), [registerIpcHandlers.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/registerIpcHandlers.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts) |
| Test | [workflows.mjs](tests/workflows.mjs) |

<a id="rm-perm"></a>
## RM-PERM · Yetkilendirme

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-PERM-0001 — FORBIDDEN

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Yöneticinizden işlem yetkisi isteyin. |
| EN | Ask your administrator for permission. |
| Neden | Rolde izin yok veya korunan bir kayıt hedeflendi. |
| Cause | The role lacks the permission, or a protected record was targeted. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs), [AccessManagement.cs](ReelManager/ReelManager/Services/System/AccessManagement.cs), [SystemAdminService.cs](ReelManager/ReelManager/Services/System/SystemAdminService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-po"></a>
## RM-PO · Satın alma siparişi

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-PO-0001 — INVALID_PRICE

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Miktarları, fiyatları, giderleri ve kuru kontrol edin. |
| EN | Check quantities, prices, costs and exchange rate. |
| Neden | Fiyat, gider veya kur negatif ya da 14 tam basamağı aşıyor. |
| Cause | A price, cost or rate is negative or exceeds 14 integer digits. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-PO-0002 — PO_CANCELLED

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | İptal edilen siparişe mal kabul edilemez. |
| EN | Cancelled orders cannot receive goods. |
| Neden | İptal edilmiş siparişe mal kabul girildi. |
| Cause | Goods were booked against a cancelled order. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-prod"></a>
## RM-PROD · Üretim

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-PROD-0001 — PRODUCTION_OUTPUT

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Sağlam ve hatalı toplamı planlanan miktara eşit olmalı. |
| EN | Passed plus failed must equal the plan. |
| Neden | Sağlam ve hatalı toplamı planlanan miktardan farklı. |
| Cause | Passed plus failed units differ from the planned quantity. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-qr"></a>
## RM-QR · QR kod

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-QR-0001 — INVALID_QR_CONTENT

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | 1–512 karakter girin. |
| EN | Enter 1–512 characters. |
| Neden | QR metni boş veya 512 karakterden uzun. |
| Cause | The QR text is empty or longer than 512 characters. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsController.cs](ReelManager/ReelManager/Controllers/API/ToolsController.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-reel"></a>
## RM-REEL · Fiziksel makara

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-REEL-0001 — INVALID_SPLIT_QUANTITY

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Ana makarada kullanılabilir stok bırakın. |
| EN | Leave available stock on the parent reel. |
| Neden | Bölme ana makarayı boşaltıyor veya kullanılabilir stoğu aşıyor. |
| Cause | The split would empty the parent or exceed its available stock. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-REEL-0002 — INVALID_STATUS

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Geçerli bir makara durumu seçin. |
| EN | Select a supported reel status. |
| Neden | İstenen makara durumu tanımlı değil. |
| Cause | The requested reel status does not exist. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-REEL-0003 — REEL_RESERVED

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Makarayı değiştirmeden önce rezervasyonları kaldırın. |
| EN | Release reservations before changing this reel. |
| Neden | Rezerve stok deposundan veya durumundan çıkacaktı. |
| Cause | Reserved stock would leave its warehouse or status. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-REEL-0004 — REEL_MISMATCH

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Makara, komponent, durum ve depoyu kontrol edin. |
| EN | Check the reel, component, status and warehouse. |
| Neden | Makara başka bir komponente, depoya veya konuma ait. |
| Cause | The reel belongs to another component, warehouse or location. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-res"></a>
## RM-RES · Rezervasyon

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-RES-0001 — RESERVATION_LIMIT

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Kalan üretim ihtiyacını ve depoyu kontrol edin. |
| EN | Check remaining production demand and warehouse. |
| Neden | Emir kapalı, başka depoda veya ihtiyacı zaten rezerve. |
| Cause | The order is closed, in another warehouse or already fully reserved. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-RES-0002 — RESERVATION_EXPIRY

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Gelecekte bir bitiş zamanı seçin. |
| EN | Choose a future expiry time. |
| Neden | Rezervasyon oluşturulduğunda süresi dolmuş olacaktı. |
| Cause | The reservation would already be expired. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

<a id="rm-role"></a>
## RM-ROLE · Rol

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-ROLE-0001 — ROLE_IN_USE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Önce bu roldeki kullanıcıları taşıyın. |
| EN | Move the users of this role first. |
| Neden | Role hâlâ kullanıcılar atanmış. |
| Cause | Users are still assigned to the role. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AccessManagement.cs](ReelManager/ReelManager/Services/System/AccessManagement.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-rst"></a>
## RM-RST · Geri yükleme

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-RST-0001 — MAINTENANCE_BUSY

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | Bakım için tek erişim gerekli. Sistem sorumlusuna başvurun. |
| EN | Maintenance requires exclusive access. Contact the operator. |
| Neden | Geri yükleme sürüyor veya başka istekler hâlâ etkin. |
| Cause | A restore is running, or other requests are still active. |
| Yeniden deneme | Evet, hizmet dönünce. |
| Kaynak | [AdminController.cs](ReelManager/ReelManager/Controllers/API/AdminController.cs), [MiddlewareExtensions.cs](ReelManager/ReelManager/Infrastructure/DependencyInjection/MiddlewareExtensions.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

### RM-RST-0002 — RESTORE_TARGET

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Veritabanı kimliğini ve yedek dizinini kontrol edin. |
| EN | Check the database identity and backup directory. |
| Neden | Yedek başka veritabanına ait veya yedek klasörünün dışında. |
| Cause | The backup belongs to another database or lies outside the backup folder. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

### RM-RST-0003 — RESTORE_CONFIRMATION

| Alan | Değer |
|---|---|
| HTTP | 400 |
| Önem ve günlük düzeyi | Warning |
| TR | Geri yüklemeden önce seçilen yedeği onaylayın. |
| EN | Confirm the selected backup before restoring. |
| Neden | RESTORE-<id> onayı eksik. |
| Cause | The RESTORE-<id> confirmation is missing. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AdminController.cs](ReelManager/ReelManager/Controllers/API/AdminController.cs) |
| Test | [recovery.mjs](tests/recovery.mjs) |

### RM-RST-0004 — RESTORE_FAILED

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Critical |
| TR | Geri yükleme başarısız. Veritabanını kontrol etmeden yeniden denemeyin. |
| EN | The restore failed. Do not retry before checking the database. |
| Neden | RESTORE DATABASE veya DBCC CHECKDB başarısız. Güvenlik yedeği duruyor. |
| Cause | RESTORE DATABASE or DBCC CHECKDB failed. The safety backup is intact. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [BackupService.cs](ReelManager/ReelManager/Services/Backup/BackupService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-session"></a>
## RM-SESSION · Oturum

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-SESSION-0001 — TOKEN_REUSE_DETECTED

| Alan | Değer |
|---|---|
| HTTP | 401 |
| Önem ve günlük düzeyi | Critical |
| TR | Belirteç tekrar kullanıldı ve oturum kapatıldı. Yeniden giriş yapın. |
| EN | Session revoked after token reuse. Sign in again. |
| Neden | Yenilenmiş bir belirteç yeniden sunuldu. |
| Cause | A rotated refresh token was presented again. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

### RM-SESSION-0002 — INVALID_REFRESH_TOKEN

| Alan | Değer |
|---|---|
| HTTP | 401 |
| Önem ve günlük düzeyi | Warning |
| TR | Oturum geçersiz veya süresi dolmuş. Yeniden giriş yapın. |
| EN | Session expired or invalid. Sign in again. |
| Neden | Yenileme belirteci bilinmiyor, süresi dolmuş veya iptal edilmiş. |
| Cause | Unknown, expired or revoked refresh token. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-stock"></a>
## RM-STOCK · Stok

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-STOCK-0001 — INSUFFICIENT_STOCK

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Talebi azaltın veya kullanılabilir stoğu artırın. |
| EN | Reduce demand or replenish available stock. |
| Neden | İstenen miktar kullanılabilir stoğu aşıyor. Stok düşülmedi. |
| Cause | Requested quantity exceeds usable stock. Nothing was deducted. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [screens.mjs](tests/screens.mjs), [lifecycle.mjs](tests/lifecycle.mjs), [api.mjs](ReelManager/ReelManager/ClientApp/tests/api.mjs) |

### RM-STOCK-0002 — NEGATIVE_STOCK

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Düzeltme negatif stok oluşturacak. |
| EN | This adjustment would create negative stock. |
| Neden | Düzeltme makaranın serbest miktarını aşıyor. |
| Cause | The correction exceeds the free quantity of the reel. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-STOCK-0003 — INVALID_DELTA

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Stok sınırları içinde sıfırdan farklı bir değişim girin. |
| EN | Use a nonzero change within stock limits. |
| Neden | Değişim sıfır veya desteklenen aralığın dışında. |
| Cause | The change is zero or exceeds the supported range. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-STOCK-0004 — IDEMPOTENCY_CONFLICT

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Başka anahtar kullanmadan önce ilk işlemi kontrol edin. |
| EN | Check the original operation before using another key. |
| Neden | Anahtar daha önce farklı bir işlem için kullanıldı. |
| Cause | The key was already used for a different operation. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

<a id="rm-sys"></a>
## RM-SYS · Genel sistem

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-SYS-0001 — INTERNAL_ERROR

| Alan | Değer |
|---|---|
| HTTP | 500 |
| Önem ve günlük düzeyi | Error |
| TR | Beklenmeyen hata. Destek ekibine takip numarasını iletin. |
| EN | Unexpected error. Share the correlation ID with support. |
| Neden | Beklenmeyen bir istisna. Ayrıntısı sunucu günlüğünde. |
| Cause | An unexpected exception. Its details are in the server log. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ErrorResponse.cs](ReelManager/ReelManager/Base/ErrorResponse.cs), [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs) |
| Test | [RuleTests.cs](ReelManager/ReelManager.Tests/RuleTests.cs), [DomainTests.cs](ReelManager/ReelManager.Tests/DomainTests.cs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs), [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

### RM-SYS-0002 — INVALID_STATE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Mevcut durum işleme izin vermiyor. Kaydı yenileyin. |
| EN | Current status prevents this operation. Refresh the record. |
| Neden | Kayıt, bu işlemi dışlayan bir duruma geçmiş. |
| Cause | The record already moved to a status that excludes this action. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs), [ReelService.cs](ReelManager/ReelManager/Services/Reels/ReelService.cs), [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | [workflows.mjs](tests/workflows.mjs) |

<a id="rm-ui"></a>
## RM-UI · Web arayüzü

Yönetici: Sunucunun erişilebilir olduğunu ve istemci sürümünün eşleştiğini doğrulayın.

### RM-UI-0001 — INVALID_RESPONSE

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Beklenmeyen sunucu yanıtı. Sayfayı yenileyin. |
| EN | Unexpected server response. Reload the page. |
| Neden | Yanıt geçerli ReelManager JSON verisi değil. |
| Cause | The response is not valid ReelManager JSON. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [api.ts](ReelManager/ReelManager/ClientApp/src/services/api.ts), [registerIpcHandlers.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/registerIpcHandlers.ts), [result.ts](ReelManagerDeskop/ReelManagerDeskop/electron/ipc/result.ts) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-UI-0002 — RENDER_FAILED

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Bu sayfa görüntülenemedi. Yeniden yükleyin. |
| EN | This page could not be displayed. Reload it. |
| Neden | Bir bileşen görüntülenirken hata verdi. |
| Cause | A component raised an error while rendering. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DashboardLayout.tsx](ReelManager/ReelManager/ClientApp/src/layouts/DashboardLayout/DashboardLayout.tsx) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

<a id="rm-upd"></a>
## RM-UPD · Güncelleme

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-UPD-0001 — UPDATE_UNAVAILABLE

| Alan | Değer |
|---|---|
| HTTP | 503 |
| Önem ve günlük düzeyi | Error |
| TR | Sürüm bilgisi alınamadı. Daha sonra deneyin. |
| EN | Release information unavailable. Try later. |
| Neden | GitHub Releases erişilemedi veya yanıtı okunamadı. |
| Cause | GitHub Releases could not be reached or parsed. |
| Yeniden deneme | Evet, hizmet dönünce. |
| Kaynak | [UpdateCenterService.cs](ReelManager/ReelManager/Services/Updates/UpdateCenterService.cs) |
| Test | [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

<a id="rm-user"></a>
## RM-USER · Kullanıcı

Yönetici: Yönetim ekranında hesabı, rolü ve güvenlik olaylarını denetleyin.

### RM-USER-0001 — SELF_PROTECTION

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Bu işlemi kendi hesabınıza uygulayamazsınız. |
| EN | You cannot apply this action to your own account. |
| Neden | Yönetici, kullanmakta olduğu hesabı hedefledi. |
| Cause | An administrator targeted the account in use. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [UserAdminService.cs](ReelManager/ReelManager/Services/System/UserAdminService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-USER-0002 — PROTECTED_USER

| Alan | Değer |
|---|---|
| HTTP | 403 |
| Önem ve günlük düzeyi | Warning |
| TR | Bu hesabı yalnız süper yönetici değiştirebilir. |
| EN | Only a super administrator can change this account. |
| Neden | Hedef hesap, işlemi yapanda olmayan izinlere sahip. |
| Cause | The target holds permissions the actor lacks. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [UserAdminService.cs](ReelManager/ReelManager/Services/System/UserAdminService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-val"></a>
## RM-VAL · Veri doğrulama

Yönetici: Denetim kayıtlarında hata koduna ve takip numarasına göre süzün.

### RM-VAL-0001 — VALIDATION_ERROR

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Gönderilen değerleri kontrol edin. |
| EN | Check the submitted values. |
| Neden | Bir değer sınır dışında, çok uzun veya tutarsız. |
| Cause | A value is out of range, too long or inconsistent. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [DomainExceptions.cs](ReelManager/ReelManager/Base/DomainExceptions.cs), [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs), [AuthService.cs](ReelManager/ReelManager/Services/Authentication/AuthService.cs), [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [ComponentService.cs](ReelManager/ReelManager/Services/Components/ComponentService.cs), [InstallerService.cs](ReelManager/ReelManager/Services/Installer/InstallerService.cs) ve 5 dosya |
| Test | [refusals.mjs](tests/refusals.mjs), [workflows.mjs](tests/workflows.mjs), [lifecycle.mjs](tests/lifecycle.mjs), [install.mjs](tests/install.mjs), [BoundaryTests.cs](ReelManager/ReelManager.Tests/BoundaryTests.cs), [OutsideWorldTests.cs](ReelManager/ReelManager.Tests/OutsideWorldTests.cs) |

### RM-VAL-0002 — INVALID_QTY

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Miktarı, birimi ve işlem anahtarının uzunluğunu kontrol edin. |
| EN | Check quantity, units and request key length. |
| Neden | Miktar pozitif değil, taşıyor veya işlem anahtarı 191 karakteri aşıyor. |
| Cause | Quantity is not positive, overflows, or the request key exceeds 191 characters. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ExceptionHandlingMiddleware.cs](ReelManager/ReelManager/Middleware/ExceptionHandlingMiddleware.cs), [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs), [ProductionService.cs](ReelManager/ReelManager/Services/Production/ProductionService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-VAL-0003 — EMPTY_QUERY

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Bir arama terimi girin. |
| EN | Enter a search term. |
| Neden | Arama metni boş. |
| Cause | The search text is empty. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [ToolsAndReportingService.cs](ReelManager/ReelManager/Services/Tools/ToolsAndReportingService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-VAL-0004 — EMPTY_ITEMS

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | En az bir kalem ekleyin. |
| EN | Add at least one line. |
| Neden | Belgede hiç kalem yok. |
| Cause | The document has no lines. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [EngineeringService.cs](ReelManager/ReelManager/Services/BOM/EngineeringService.cs), [ProcurementService.cs](ReelManager/ReelManager/Services/Purchasing/ProcurementService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

<a id="rm-webhook"></a>
## RM-WEBHOOK · Webhook

Yönetici: Sistem Sağlığı ekranını ve logs klasörünü aynı takip numarasıyla inceleyin.

### RM-WEBHOOK-0001 — UNSAFE_WEBHOOK_URL

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | İzin verilen bir webhook hedefi seçin. |
| EN | Choose an allowed webhook destination. |
| Neden | Hedef özel, yerel veya ayrılmış bir adrese çözümleniyor. |
| Cause | The target resolves to a private, loopback or reserved address. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [WebhookService.cs](ReelManager/ReelManager/Services/Webhooks/WebhookService.cs) |
| Test | Özel senaryo yok. Yalnız katalog ve eşleme testi kapsıyor. |

### RM-WEBHOOK-0002 — WEBHOOK_EVENT

| Alan | Değer |
|---|---|
| HTTP | 422 |
| Önem ve günlük düzeyi | Warning |
| TR | Tanımlı en az bir olay seçin. |
| EN | Select at least one known event. |
| Neden | Olay adı bu sürümde yayımlanmıyor. |
| Cause | The event name is not published by this version. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [WebhookService.cs](ReelManager/ReelManager/Services/Webhooks/WebhookService.cs) |
| Test | [lifecycle.mjs](tests/lifecycle.mjs) |

### RM-WEBHOOK-0003 — WEBHOOK_DELIVERY

| Alan | Değer |
|---|---|
| HTTP | N/A |
| Önem ve günlük düzeyi | Error |
| TR | Webhook hedefi olayı kabul etmedi. |
| EN | The webhook target did not accept the event. |
| Neden | Beş deneme başarısız oldu. Son yanıt teslimat listesinde. |
| Cause | Five attempts failed. The delivery list shows the last response. |
| Yeniden deneme | Sistem kendisi yineler. |
| Kaynak | [WebhookDispatcher.cs](ReelManager/ReelManager/Services/Webhooks/WebhookDispatcher.cs) |
| Test | [DomainTests.cs](ReelManager/ReelManager.Tests/DomainTests.cs) |

<a id="rm-wh"></a>
## RM-WH · Depo

Yönetici: Kaydın hareket geçmişini ve rezervasyonlarını ilgili ekranda denetleyin. Yanlış hareketi silmeyin, düzeltme hareketi girin.

### RM-WH-0001 — WAREHOUSE_IN_USE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Önce bu depodaki stoğu taşıyın veya çıkarın. |
| EN | Move or remove the stock in this warehouse first. |
| Neden | Makara, açık emir veya geçmiş kayıtlar depoya bağlı. |
| Cause | Reels, open orders or history still reference the warehouse. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs) |

### RM-WH-0002 — DEFAULT_WAREHOUSE

| Alan | Değer |
|---|---|
| HTTP | 409 |
| Önem ve günlük düzeyi | Warning |
| TR | Önce başka bir varsayılan depo seçin. |
| EN | Choose another default warehouse first. |
| Neden | Varsayılan depo kapatılamaz. |
| Cause | The default warehouse cannot be closed. |
| Yeniden deneme | Hayır. Önce girdi, yetki veya kayıt durumu düzeltilmeli. |
| Kaynak | [InventoryService.cs](ReelManager/ReelManager/Services/Inventory/InventoryService.cs) |
| Test | [refusals.mjs](tests/refusals.mjs), [lifecycle.mjs](tests/lifecycle.mjs) |
