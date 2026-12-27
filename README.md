<p align="center">
  <a href="https://reelmanager.com.tr"><picture><source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg"><img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" height="64"></picture></a>
  &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
  <a href="https://www.bilhost.com/panel/aff.php?aff=37"><picture><source media="(prefers-color-scheme: dark)" srcset="assets/branding/bilhost-logo-dark.svg"><img src="assets/branding/bilhost-logo.svg" alt="Bilhost" height="64"></picture></a>
</p>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/readme/header-tr-dark.svg">
  <img src="assets/readme/header-tr-light.svg" alt="ReelManager: mal kabulden üretime makara takibi" width="100%">
</picture>

<p align="center">
  <a href="https://github.com/hamzadenizyilmaz/ReelManager/releases/latest"><img src="https://img.shields.io/github/v/release/hamzadenizyilmaz/ReelManager?label=s%C3%BCr%C3%BCm&color=1c5a50" alt="sürüm"></a>
  <img src="https://img.shields.io/badge/.NET-10-1c5a50" alt=".NET 10">
  <img src="https://img.shields.io/badge/React-19-1c5a50" alt="React 19">
  <img src="https://img.shields.io/badge/veritaban%C4%B1-SQL%20Server-1c5a50" alt="SQL Server">
  <a href="LICENSE"><img src="https://img.shields.io/badge/lisans-AGPL--3.0-1c5a50" alt="AGPL-3.0"></a>
</p>

<p align="center">
  <a href="https://reelmanager.com.tr"><b>Web sitesi</b></a> |
  <a href="#kurulum">Kurulum</a> |
  <a href="#özellikler">Özellikler</a> |
  <a href="#api-örneği">API örneği</a> |
  <a href="#ekranlar">Ekranlar</a> |
  <a href="#güvenlik">Güvenlik</a> |
  <a href="#sorun-giderme">Sorun giderme</a> |
  <a href="README.en.md">English</a>
</p>

Elektronik komponentleri, SMD makaraları, BOM'ları ve üretim emirlerini kendi sunucunuzda takip eden açık kaynak uygulama. Laboratuvarlar, donanım ekipleri ve kart dizgi atölyeleri içindir. Web arayüzü, Windows masaüstü uygulaması, REST API ve komut satırı vardır.

## Nasıl çalışır

<img src="assets/readme/tour-tr.gif" alt="Değere göre parça arama, makara bölme, makara geçmişi, malzeme ihtiyacı, toplama listesi ve hata kodu arama" width="100%">

Kayıttaki parçalar, miktarlar ve kullanıcılar örnektir.

## Kurulum

İki şey gerekir:

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server 2022 veya üzeri. Kendi bilgisayarınızda [LocalDB](https://learn.microsoft.com/tr-tr/sql/database-engine/configure-windows/sql-server-express-localdb) yeterlidir.

```powershell
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager
dotnet run --project ReelManager/ReelManager
```

1. Tarayıcıda `http://localhost:5080` adresini açın. Kurulum sihirbazı gelir.
2. `ReelManager/ReelManager/keys/setup.token` dosyasındaki anahtarı yapıştırın. Anahtar 24 saat geçerlidir.
3. SQL Server bilgisini girip **Bağlantıyı dene** düğmesine basın. LocalDB için sunucu adı `(localdb)\MSSQLLocalDB`.
4. Yönetici hesabınızı oluşturun ve giriş yapın.

Sihirbaz veritabanını ve tabloları kendisi oluşturur, bitince kilitlenir. Arayüz depoda derlenmiş olarak gelir. Değiştirmek isterseniz [Node.js 22](https://nodejs.org/) ile `ReelManager/ReelManager/ClientApp` klasöründe `npm ci` ve `npm run build` çalıştırın.

### Ayarlar

Günlük ayarların tamamı panelde, **Ayarlar** sayfasındadır. Sunucuya ait olanlar tek dosyada, `appsettings.json` içinde durur:

| Ayar | Ne işe yarar | Ne zaman değişir |
|---|---|---|
| `ConnectionStrings:ReelManager` | SQL Server bağlantısı | Sihirbaz yazar |
| `AllowedHosts` | Uygulamanın yanıt verdiği alan adları | Yeni bir adres eklerken |
| `ReverseProxy:KnownProxies` | Güvenilen vekil sunucular | Vekil başka makinedeyse |
| `Backup:Directory` | Yedek klasörü | Yedekler başka diskteyse |
| `Webhooks:AllowPrivateNetworks` | İç ağa webhook izni | Yalnız güvenilen iç sistemler için |

Bu dosyayı kurulumdan sonra depoya eklemeyin, veritabanı parolasını içerir.

<details>
<summary><b>Sunucuya kurma</b></summary>

<br>

```powershell
dotnet publish ReelManager/ReelManager -c Release -o yayin
```

- IIS kullanıyorsanız .NET 10 Hosting Bundle kurun ve siteyi yayın klasörüne yöneltin. Uygulama havuzunda "Disable Overlapped Recycle" ayarını açın.
- IIS olmadan çalıştırmak için yayın klasöründe `.\ReelManager.exe serve --urls http://127.0.0.1:5080` yazın.
- Siteyi yalnızca HTTPS ile yayınlayın.
- Kurulum ve güncelleme için SQL hesabı `db_owner` olmalıdır. Veritabanını sihirbaz oluşturacaksa `dbcreator` da gerekir.

IIS ve Linux üzerinde henüz denenmedi.

**Yedek**

Yedek alma, zamanlama ve geri yükleme **Yedekleme ve geri yükleme** sayfasındadır. `keys` klasörünü de yedekleyin ve veritabanı yedeğinden ayrı yerde tutun.

**Güncelleme**

1. Panelden yedek alın ve uygulamayı durdurun.
2. Dosyaları değiştirin. `appsettings.json` ile `keys` klasörünü koruyun.
3. Uygulamayı açın, **Sistem sağlığı** sayfasında **Veritabanını güncelle** düğmesine basın.

</details>

<details>
<summary><b>Masaüstü uygulaması</b></summary>

<br>

Windows için kurulum, MSI ve taşınabilir paket vardır. İki şekilde çalışır:

- **Bu bilgisayarda çalış:** SQL Server Express veya LocalDB kullanan, yalnızca bu bilgisayardan erişilen bir sunucu başlatır. Uygulama kapanınca sunucu da durur.
- **Sunucuya bağlan:** Kurumunuzun sunucusuna HTTPS ile bağlanır.

Paketler imzasızdır, Windows ilk açılışta uyarı gösterir. Çevrimdışı çalışma yoktur.

</details>

## Özellikler

| Bölüm | Yapabildikleriniz |
|---|---|
| **Komponentler** | Parça numarası, kılıf, değer, datasheet ve muadil kaydı. `100 nF` araması `0,1 uF` yazılmış parçayı da bulur |
| **Makaralar** | Makara, kesik bant, tepsi, tüp ve torba takibi. Bölme, taşıma, lot, tarih kodu ve bölünme geçmişi |
| **Nem ve ömür** | MSL seviyesi, açık kalma süresi, kurutma ve son kullanma tarihi. Süresi dolan malzeme üretime verilmez |
| **Depo** | Bölge, raf, göz ağacı, giriş, çıkış, rezervasyon ve sayım |
| **BOM** | Revizyon, revizyon karşılaştırma, malzeme ihtiyacı, eksik ve muadil listesi, CSV aktarma |
| **Üretim** | Malzemeyi tek seferde ayırma, toplama listesi, tüketim, fire ve gerçek maliyet |
| **Satın alma** | Tedarikçi, sipariş, kısmi mal kabul. Kabul edilen ürün için makara kendiliğinden açılır |
| **Etiket ve barkod** | Zebra uyumlu ZPL şablonları, QR kod, barkod okuyucuyla arama |
| **Raporlar** | Stok değeri, düşük stok, hareketler. CSV ve Excel |
| **Webhook** | İmzalı olaylar, yeniden deneme, teslimat geçmişi |
| **Yönetim** | Kullanıcı, rol, API anahtarı, yedek, geri yükleme, denetim kaydı, sistem sağlığı |

Arayüz Türkçe ve İngilizcedir, açık ve koyu tema vardır.

### Aynı stok iki kez düşmez

Bağlantı koparsa işlemin yapılıp yapılmadığı belli olmaz. Aynı işlem anahtarıyla gelen ikinci istek stoku değiştirmez, ilk sonucu döndürür.

```mermaid
flowchart LR
    A[Stok çıkışı] --> B{Bu anahtar daha önce geldi mi?}
    B -- Evet --> C[İlk hareket döner, stok değişmez]
    B -- Hayır --> D{Kullanılabilir stok yeterli mi?}
    D -- Hayır --> E[RM-STOCK-0001, hiçbir şey yazılmaz]
    D -- Evet --> F[Süresi en yakın makara seçilir]
    F --> G[Bakiye ve hareket birlikte yazılır]
```

## API örneği

Panelde **API anahtarları** sayfasından `components.view` ve `inventory.operate` izinli bir anahtar oluşturun.

```powershell
$base = "https://reels.example.com"
$headers = @{ "X-Api-Key" = $env:RM_API_KEY }

$part = (Invoke-RestMethod "$base/api/components?search=0.1 uF" -Headers $headers).data.items[0]

$body = @{ componentId = $part.id; warehouseId = 1; quantity = 25; idempotencyKey = "siparis-1042-satir-3" } | ConvertTo-Json
Invoke-RestMethod "$base/api/stock/out" -Method Post -Headers $headers -ContentType "application/json" -Body $body
```

İsteği aynen yinelerseniz `deduplicated: true` döner ve stok ikinci kez düşmez. Bütün uçlar çalışan uygulamada `/api/docs` adresinde.

<details>
<summary><b>Webhook imzasını doğrulama</b></summary>

<br>

Her istek `X-ReelManager-Signature: t=<zaman>,v1=<imza>` başlığını taşır.

```csharp
using System.Security.Cryptography;
using System.Text;

static bool IsGenuine(string header, string body, string secret)
{
    var parts = header.Split(',').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
    var sent = DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts["t"]));
    if ((DateTimeOffset.UtcNow - sent).Duration() > TimeSpan.FromMinutes(5)) return false;

    var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{parts["t"]}.{body}"));
    return CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(parts["v1"]));
}
```

Yeniden denemelerde `X-ReelManager-Delivery` değeri aynı kalır.

</details>

<details>
<summary><b>Komut satırı</b></summary>

<br>

`dotnet publish` çıktısının bulunduğu klasörde:

```powershell
.\ReelManager.exe doctor
.\ReelManager.exe database status
.\ReelManager.exe database migrate
.\ReelManager.exe backup create
.\ReelManager.exe component search --q "100 nF" --server https://reels.example.com --api-key-env RM_API_KEY
```

`--json` tek bir JSON belgesi yazar. Çıkış kodları: 0 başarılı, 1 başarısız, 2 hatalı komut.

</details>

## Ekranlar

<table>
  <tr>
    <td width="50%"><img src="assets/readme/dashboard-tr.png" alt="Kontrol paneli"><br><b>Kontrol paneli</b></td>
    <td width="50%"><img src="assets/readme/reels-tr.png" alt="Makaralar"><br><b>Makaralar</b></td>
  </tr>
  <tr>
    <td><img src="assets/readme/bom-tr.png" alt="Malzeme ihtiyacı"><br><b>Malzeme ihtiyacı</b></td>
    <td><img src="assets/readme/production-tr.png" alt="Üretim emirleri"><br><b>Üretim emirleri</b></td>
  </tr>
  <tr>
    <td><img src="assets/readme/health-tr.png" alt="Sistem sağlığı"><br><b>Sistem sağlığı</b></td>
    <td><img src="assets/readme/errors-tr.png" alt="Hata kodları"><br><b>Hata kodları</b></td>
  </tr>
</table>

Ekranlardaki veriler örnektir.

## Güvenlik

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/readme/flow-tr-dark.svg">
  <img src="assets/readme/flow-tr-light.svg" alt="Web, masaüstü ve komut satırı aynı sunucuyu kullanır, stok kuralları yalnız sunucuda işler" width="100%">
</picture>

- Her uç yetkiyi sunucuda denetler. Rolü değişen veya kapatılan kullanıcının oturumu hemen biter.
- 5 yanlış parola hesabı 15 dakika kilitler. İki adımlı doğrulama açılabilir.
- Stok hareketi değiştirilemez ve silinemez, düzeltme yeni hareket olarak yazılır.
- API anahtarı yalnızca seçilen izinlerle çalışır ve bir kez gösterilir.
- Webhook iç ağ adreslerine gönderilmez.
- Geri yükleme parola ve onay ister, önce güvenlik kopyası alır.
- Reddedilen işlemler de denetim kaydına yazılır.

Açık bildirmek için [SECURITY.md](SECURITY.md) dosyasına bakın.

<details>
<summary><b>Roller</b></summary>

<br>

| Rol | Yetki |
|---|---|
| `SuperAdmin` | Bütün işlemler, geri yükleme ve veritabanı güncelleme |
| `Admin` | Sistem ve günlük işlemlerin yönetimi |
| `Engineer` | Komponent, BOM, proje ve üretim planlama |
| `Operator` | Makara, stok, mal kabul ve etiket |
| `Viewer` | Yalnızca görüntüleme |

Kendi rolünüzü izin izin oluşturabilirsiniz.

</details>

## Sorun giderme

Her hata `RM-` ile başlayan bir numarayla gelir. En sık karşılaşılanlar:

| Kod | Anlamı | Çözüm |
|---|---|---|
| `RM-INSTALL-0003` | Kurulum anahtarı yanlış veya süresi dolmuş | Uygulamayı yeniden başlatıp `keys/setup.token` dosyasındaki yeni anahtarı girin |
| `RM-DB-0004` | Kurulumda SQL Server'a bağlanılamadı | Sunucu adını, hesabı ve sertifika seçeneğini kontrol edin |
| `RM-DB-0008` | SQL Server yanıt vermiyor | Hizmetin çalıştığını kontrol edin, uygulama kendiliğinden devam eder |
| `RM-MIG-0005` | Program güncel, veritabanı değil | **Sistem sağlığı** sayfasından veritabanını güncelleyin |
| `RM-AUTH-0003` | Hesap kilitli | 15 dakika bekleyin veya yöneticiden kilidi açmasını isteyin |
| `RM-STOCK-0001` | Kullanılabilir stok yetersiz | Rezerve, karantinada veya süresi dolmuş miktara bakın |
| `RM-LOT-0001` | Ayrılan malzemenin süresi dolmuş | Emri iptal edip yeniden başlatın veya makarayı kurutun |
| `RM-IMP-0002` | Dosyada hatalı satır var | İletideki satırı düzeltin, dosyanın hiçbir satırı kaydedilmedi |

114 kodun tamamı [Erorr_Code.md](Erorr_Code.md) dosyasında ve paneldeki **Hata kodları** sayfasında.

Sayfa **Invalid Hostname** diyorsa kullandığınız adresi `AllowedHosts` ayarına ekleyin.

Hata bildirmek için [yeni kayıt açın](https://github.com/hamzadenizyilmaz/ReelManager/issues/new/choose). Parola, bağlantı dizesi veya API anahtarı yazmayın.

<details>
<summary><b>Klasörler</b></summary>

<br>

| Klasör | İçerik |
|---|---|
| `ReelManager/ReelManager/Controllers` | API uçları ve izinler |
| `ReelManager/ReelManager/Services` | Stok, üretim, satın alma ve yönetim kuralları |
| `ReelManager/ReelManager/DAL` | SQL betikleri, bağlantı ve işlem yönetimi. Entity Framework kullanılmaz |
| `ReelManager/ReelManager/ClientApp` | React arayüzü |

</details>

## Geliştiriciler

[Hamza Deniz Yılmaz](https://github.com/hamzadenizyilmaz). [Bilhost](https://www.bilhost.com/panel/aff.php?aff=37) destekler.

[Değişiklikler](CHANGELOG.md) | [Katkıda bulunma](CONTRIBUTING.md) | [Davranış kuralları](CODE_OF_CONDUCT.md) | [Üçüncü taraf lisansları](THIRD_PARTY_NOTICES.md) | [AGPL-3.0 lisansı](LICENSE)
