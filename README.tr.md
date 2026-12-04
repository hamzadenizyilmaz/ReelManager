<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg">
    <img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" width="38%" align="middle">
  </picture>
  &nbsp;&nbsp;&nbsp;&nbsp;
  <a href="https://www.bilhost.com/panel/aff.php?aff=37">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="assets/branding/bilhost-logo-dark.svg">
      <img src="assets/branding/bilhost-logo.svg" alt="Bilhost" width="35%" align="middle">
    </picture>
  </a>
</p>

<h2 align="center">Projemiz <a href="https://www.bilhost.com/panel/aff.php?aff=37">Bilhost</a> tarafından desteklenmektedir.</h2>

<p align="center"><a href="https://www.bilhost.com/panel/aff.php?aff=37"><b>www.bilhost.com</b></a></p>

<div align="center">

# ReelManager

Elektronik komponent envanter, fiziksel makara izlenebilirliği, BOM ve üretim yönetim platformu.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19-149ECA?logo=react&logoColor=white)
![Electron](https://img.shields.io/badge/Electron-45-47848F?logo=electron&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022%2B-CC2927?logo=microsoftsqlserver&logoColor=white)
![Sürüm](https://img.shields.io/badge/s%C3%BCr%C3%BCm-4.5.0-0778E6)
[![Lisans: AGPL-3.0](https://img.shields.io/badge/Lisans-AGPL%203.0-1C3934)](LICENSE)

[English](README.md) &nbsp;|&nbsp;
**Türkçe** &nbsp;|&nbsp;
[Resmi Web Sitesi](https://reelmanager.com.tr) &nbsp;|&nbsp;
[Değişiklik Günlüğü](CHANGELOG.md) &nbsp;|&nbsp;
[Güvenlik](SECURITY.md) &nbsp;|&nbsp;
[Katkıda Bulunma](CONTRIBUTING.md)

</div>

---

## İçindekiler

1. [Genel Bakış](#genel-bakış)
2. [Temel Özellikler](#temel-özellikler)
3. [Sistem Mimarisi](#sistem-mimarisi)
4. [Teknoloji Yığını](#teknoloji-yığını)
5. [Microsoft SQL Server ve Veritabanı Betikleri](#microsoft-sql-server-ve-veritabanı-betikleri)
6. [Kurulum ve Dağıtım](#kurulum-ve-dağıtım)
7. [Masaüstü Uygulaması](#masaüstü-uygulaması)
8. [Komut Satırı Aracı (CLI)](#komut-satırı-aracı-cli)
9. [REST API](#rest-api)
10. [Güvenlik](#güvenlik)
11. [Lisans](#lisans)

---

## Genel Bakış

**ReelManager v4.5.0**; elektronik laboratuvarları, donanım mühendisliği ekipleri, EMS üretim hatları ve PCB dizgi tesisleri için geliştirilmiş, açık kaynaklı ve kendi sunucunuzda barındırabileceğiniz (self-hosted) bir komponent envanter ve üretim yönetim platformudur.

SMD makaraları, kesme bantları (cut tape), tepsileri, tüpleri ve BOM malzeme eksiklerini tablo dosyalarında takip etmek yerine; fiziksel makara izlenebilirliğini, çoklu depo stok yönetimini, revizyonlu BOM planlamasını, atomik üretim tüketimini, satın alma süreçlerini, barkod/ZPL etiket basımını ve yerel Microsoft SQL Server yönetimini tek bir **.NET 10 Modüler Monolit** yapısında toplar.

---

## Temel Özellikler

| Alan | Kapsam |
| :--- | :--- |
| **Komponent Kataloğu** | Üretici parça numarası (MPN), dahili SKU, üretici, kılıf/footprint, montaj tipi (SMD/THT), dinamik parametrik teknik özellikler, datasheet dokümanları, muadil parçalar ve Türkçe/İngilizce dil desteği. |
| **Fiziksel Makara İzlenebilirliği** | SMD makara, cut tape, tüp, tepsi, dökme paket ve serbest stok takibi; benzersiz barkod/QR kodu, makara bölme (split) ve ata-çocuk soyağacı, lot/parti numarası, üretim tarihi kodu, MSL nem ömrü ve son kullanma tarihi kontrolü. |
| **Depo ve Envanter Yönetimi** | Hiyerarşik lokasyon yapısı (`Depo`, `Bölge`, `Raf`, `Göz`, `Kutu`), atomik stok giriş, çıkış, transfer, rezervasyon/serbest bırakma, düzeltme, fiziksel sayım, negatif stok engelleme (`409 Conflict`), iyimser eşzamanlılık (`RowVersion`) ve T-SQL trigger ile korunan değiştirilemez `StockMovements` kayıt defteri. |
| **Mühendislik ve BOM** | Çoklu proje yönetimi, revizyonlu BOM takibi, DNP işaretleme, CSV/Excel içe aktarma, gerçek zamanlı stok yeterliliği ve eksik parça analizi, üretim toplama listeleri. |
| **Üretim Emirleri** | BOM revizyon anlık görüntüsü, malzeme rezervasyonu, üretim tamamlandığında atomik stok tüketimi, fire (scrap) takibi ve maliyet hesaplama. |
| **Satın Alma** | Tedarikçi rehberi, tedarikçi parça eşleştirmeleri, satın alma siparişleri (PO), kısmi veya tam mal kabul (otomatik makara oluşturma) ve kritik stok uyarıları. |
| **Barkod, Etiket ve Veri Aktarımı** | Code 128 ve QR üretimi, termal yazıcılar için **ZPL** etiket çıktısı, hızlı barkod sorgulama, CSV/XLSX içe-dışa aktarım ve nötr JSON veri aktarımı. |
| **Yönetim ve Operasyon** | Rehberli Web Kurulum Sihirbazı, `sp_getapplock` korumalı T-SQL şema güncellemeleri, yerel SQL Server `BACKUP DATABASE` / `RESTORE VERIFYONLY` / `RESTORE DATABASE` / `DBCC CHECKDB`, RBAC, TOTP MFA, kapsamlı API anahtarları, SSRF korumalı webhook bildirimleri ve denetim kayıtları. |

### Fiziksel Makara Yaşam Döngüsü

<p align="center">
  <img src="assets/reel-lifecycle.svg" alt="Fiziksel Makara Yaşam Döngüsü ve İzlenebilirlik" width="100%">
</p>

### Mühendislik, BOM ve Üretim Akışı

<p align="center">
  <img src="assets/production-pipeline.svg" alt="Mühendislik, BOM ve Üretim Akışı" width="100%">
</p>

---

## Sistem Mimarisi

<p align="center">
  <img src="assets/architecture.svg" alt="ReelManager v4.5.0 Sistem Mimarisi" width="100%">
</p>

ReelManager **Tek Proje Modüler Monolit** mimarisiyle çalışır:

- **Tek Solution ve Tek Proje:** `ReelManager/ReelManager.sln` ve `ReelManager/ReelManager/ReelManager.csproj` içerisinde Web arayüzü, `/api/*` REST API, SignalR gerçek zamanlı iletişim, Web Kurulum Sihirbazı ve CLI bir arada bulunur.
- **Tek Konfigürasyon Dosyası:** `ReelManager/ReelManager/appsettings.json` (`ConnectionStrings.ReelManager`) tüm ayarları atomik dosya yazma, başlangıç doğrulaması, hassas veri maskeleme ve sıkı HTTP erişim korumasıyla yönetir.
- **Doğrudan Veri Erişimi:** Entity Framework veya Prisma kullanmadan saf `Microsoft.Data.SqlClient`, `Dapper` ve `ADO.NET` ile parametreli T-SQL sorguları, `SqlBulkCopy` ve açık transaction yönetimi kullanılır.

---

## Teknoloji Yığını

| Katman | Teknoloji |
| :--- | :--- |
| **Backend / API / CLI** | ASP.NET Core **.NET 10** |
| **Veritabanı Motoru** | **Microsoft SQL Server** (`Microsoft.Data.SqlClient 8.0.0`, `Dapper 2.1.66`, `ADO.NET`) |
| **Web Arayüzü** | **React 19**, **TypeScript** (strict mode), **Tailwind CSS 4**, Açık/Koyu/Sistem temaları, TR/EN dil desteği |
| **Masaüstü Uygulaması** | **Electron 45.6.1** (`sandbox: true`, `contextIsolation: true`, `nodeIntegration: false`), **React 19**, gömülü self-contained `.NET 10` backend |
| **Raporlama ve Etiket** | `ClosedXML`, `QRCoder`, yerel termal **ZPL** üreticisi |

---

## Microsoft SQL Server ve Veritabanı Betikleri

ReelManager yalnızca **Microsoft SQL Server** destekler:

| Sürüm / Edition | Önerilen Kullanım | Açıklama |
| :--- | :--- | :--- |
| **SQL Server 2022 / 2025 Standard & Enterprise** | Üretim (Production) | Yüksek kapasite, yüksek erişilebilirlik, yerel yedek sıkıştırma |
| **SQL Server 2022 / 2025 Express** | Küçük laboratuvarlar ve ekipler | Ücretsiz sürüm (veritabanı başına 10 GB sınır) |
| **SQL Server LocalDB** *(yalnızca Windows)* | Tek kullanıcılı Masaüstü Yerel Mod | `(localdb)\MSSQLLocalDB`; yalnızca Windows ortamında |
| **SQL Server Developer** | Geliştirme ve CI test ortamı | Üretim ortamına dağıtılmamalıdır |

### Veritabanı Kurulum Seçenekleri

1. **Web Kurulum Sihirbazı:** Uygulamayı başlatıp tarayıcıda `/installer` ekranını açarak (veya CLI üzerinden `ReelManager install` çalıştırarak) tüm T-SQL şemasını otomatik kurabilirsiniz.
2. **Doğrudan SQL Betiği ile Kurulum:** Hazır `publish/database/` paketindeki `ReelManager-Install-v4.5.0.sql` betiğini boş hedef veritabanında çalıştırarak (`sqlcmd -b -f 65001`) tüm tabloları, trigger'ları, indeksleri, görünümleri ve başlangıç verilerini tek seferde oluşturabilirsiniz. Mevcut kurulumlarda şema doğrulaması için `ReelManager-Update-v4.5.0.sql` kullanılır.

---

## Kurulum ve Dağıtım

### 1. Hazır Dağıtım Paketi (`publish/`)

1. Hedef SQL Server veritabanında `database/ReelManager-Install-v4.5.0.sql` betiğini çalıştırın (veya boş veritabanını Web Kurulum Sihirbazına bırakın).
2. `httpdocs/ReelManager.exe` dosyasını doğrudan bağımsız servis olarak çalıştırın ya da IIS üzerinde site kök dizinini `httpdocs/` klasörüne yönlendirin (`.NET 10` ASP.NET Core Hosting Bundle ve paketteki `web.config` ile).
3. Tarayıcıdan uygulama adresini açın, `keys/setup.token` içindeki tek kullanımlık kurulum anahtarını girin, SQL Server bağlantısını doğrulayın ve yönetici hesabınızı oluşturun.

### 2. Kaynak Koddan Derleme

**Gereksinimler:** [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22 LTS](https://nodejs.org/) ve erişilebilir bir Microsoft SQL Server sunucusu.

```bash
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager

# Web Arayüzünü wwwroot/ klasörüne derleyin
cd ReelManager/ReelManager/ClientApp
npm ci && npm run build

# Backend uygulamasını çalıştırın (Web + API + Kurulum Sihirbazı)
cd ..
dotnet run -c Release
```

### 3. Docker Compose (SQL Server 2022 ile)

```bash
cd Deploy/Docker
docker compose up -d
```

---

## Masaüstü Uygulaması

Masaüstü istemcisi (`ReelManagerDeskop/`), kendi içinde derlenmiş `.NET 10` backend bileşenini barındırır ve iki çalışma modu sunar:

- **Yerel Sunucu Modu (Windows):** Bilgisayardaki yerel Microsoft SQL Server Express ve LocalDB örneklerini otomatik algılar ve yalnızca yerel ağda (`127.0.0.1`) çalışan backend servisini başlatır.
- **Uzak Sunucu Modu (Windows / Linux / macOS):** Ekibinizin barındırdığı ReelManager sunucusuna HTTPS `/api` üzerinden bağlanır; bağlantı profillerini işletim sistemi şifrelemesi (`safeStorage`) ile korur.

---

## Komut Satırı Aracı (CLI)

```bash
# Sürüm ve Sistem Kontrolü
ReelManager.exe --version --json
ReelManager.exe doctor --json

# Katılımsız Microsoft SQL Server Kurulumu
echo "GucluYoneticiParolasi!2026" | ReelManager.exe install \
  --db-host localhost --db-port 1433 --db-name ReelManager \
  --db-user reelmanager_app --db-pass "<DB_PAROLA>" \
  --email admin@example.com --username admin --password-stdin --json

# Veritabanı ve Yerel Yedekleme İşlemleri
ReelManager.exe database test --json
ReelManager.exe database status --json
ReelManager.exe database migrate --json
ReelManager.exe backup create --json
```

---

## REST API

Tüm REST uç noktaları sürüm ön eki olmadan doğrudan `/api` altında yer alır, hata durumlarında RFC 7807 Problem Details standardında yanıt döner ve `/api/docs` adresinde etkileşimli OpenAPI dokümantasyonu sunar:

| Grup | Temel Uç Noktalar |
| :--- | :--- |
| Kimlik Doğrulama ve Hesap | `/api/auth`, `/api/account` |
| Katalog ve Parametrik Veriler | `/api/components`, `/api/categories`, `/api/manufacturers`, `/api/packages` |
| Makara ve Depo Stokları | `/api/reels`, `/api/warehouses`, `/api/locations`, `/api/stock`, `/api/inventory` |
| Mühendislik, BOM ve Üretim | `/api/projects`, `/api/bom`, `/api/production` |
| Satın Alma | `/api/suppliers`, `/api/purchase-orders`, `/api/goods-receipts` |
| Araçlar, Raporlar ve Veri Aktarımı | `/api/barcode`, `/api/labels`, `/api/reports`, `/api/import`, `/api/export` |
| Yönetim ve Operasyon | `/api/users`, `/api/roles`, `/api/api-keys`, `/api/webhooks`, `/api/settings`, `/api/backup`, `/api/audit`, `/api/system` |

---

## Güvenlik

<p align="center">
  <img src="assets/security-pipeline.svg" alt="ReelManager Güvenlik ve SQL Server Koruma Katmanları" width="100%">
</p>

- **Kimlik Doğrulama:** Web oturumlarında `HttpOnly` SameSite çerezler, kısa ömürlü JWT erişim anahtarları, otomatik yeniden kullanım tespiti (`401 TOKEN_REUSE_DETECTED`) ile Refresh Token rotasyonu ve kurtarma kodlu TOTP MFA.
- **Yetkilendirme:** Rol tabanlı erişim kontrolü (RBAC) ve kapsamı sınırlandırılmış `X-Api-Key` anahtarları.
- **Koruma Katmanları:** `/appsettings.json`, `/keys/`, `/data/`, `/backups/` ve kodlanmış dizin geçiş isteklerinin HTTP katmanında engellenmesi; parola ve bağlantı bilgilerinin maskelenmesi; dışa giden webhook isteklerinde özel/yerel IP adreslerine karşı SSRF koruması; hız sınırlama ve denetim kayıtları.

Güvenlik bildirimleri için [SECURITY.md](SECURITY.md) dosyasına bakınız.

---

## Lisans

ReelManager, **GNU Affero General Public License v3.0 (AGPL-3.0)** lisansı ile dağıtılmaktadır.  
Ayrıntılar için [LICENSE](LICENSE) ve [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) dosyalarını inceleyebilirsiniz.

Telif Hakkı © 2026 **Hamza Deniz Yılmaz** — [reelmanager.com.tr](https://reelmanager.com.tr)
