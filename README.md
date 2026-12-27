<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/reelmanager-logo-dark.svg">
  <img src="assets/branding/reelmanager-logo.svg" alt="ReelManager" height="64">
</picture>

[English](README.en.md)

ReelManager, elektronik komponent stokunu makara makara takip eder. Hangi makaranın hangi rafta olduğunu, içinde kaç parça kaldığını ve hangi üretimde kullanıldığını gösterir. Kendi sunucunuzda çalışır, verileri SQL Server'da tutar.

![Kontrol paneli](assets/screens/dashboard-tr.png)

## Neler yapar

- Makarayı böler, taşır, lot ve tarih kodunu saklar. Bölünen makaranın nereden geldiği kaybolmaz.
- `100 nF` diye aradığınızda `0,1 uF` olarak girilmiş parçayı da bulur.
- BOM için kaç parça gerektiğini, neyin eksik olduğunu ve maliyeti hesaplar.
- Üretim emri başlayınca malzemeyi ayırır, bitince tüketimi ve fireyi düşer.
- Kısmi mal kabul alır ve gelen ürün için makara kaydını açar.
- Son kullanma tarihi veya nem ömrü (MSL) dolmuş malzemeyi üretime vermez.
- Zebra uyumlu yazıcılar için etiket üretir, barkod okuyucuyla arama yapar.
- CSV ve Excel dosyası alır ve verir.

Arayüz Türkçe ve İngilizcedir.

![Makaralar](assets/screens/reels-tr.png)

![Bir BOM için malzeme ihtiyacı](assets/screens/bom-tr.png)

## Kurulum

[.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) ve SQL Server 2022 veya üzeri gerekir. Denemek için [LocalDB](https://learn.microsoft.com/tr-tr/sql/database-engine/configure-windows/sql-server-express-localdb) yeterlidir.

```powershell
git clone https://github.com/hamzadenizyilmaz/ReelManager.git
cd ReelManager
dotnet run --project ReelManager/ReelManager
```

1. `http://localhost:5080` adresini açın.
2. Kurulum anahtarını `ReelManager/ReelManager/keys/setup.token` dosyasından alın. 24 saat geçerlidir.
3. SQL Server bilgilerini girin. LocalDB için sunucu adı `(localdb)\MSSQLLocalDB`.
4. Yönetici hesabını oluşturun.

Kurulum veritabanı parolasını `appsettings.json` dosyasına yazar. Bu dosyayı depoya göndermeyin.

## Sunucuda çalıştırma

```powershell
dotnet publish ReelManager/ReelManager -c Release -o yayin
cd yayin
.\ReelManager.exe serve --urls http://127.0.0.1:5080
```

Dışarıya HTTPS ile açın. IIS için .NET 10 Hosting Bundle kurup siteyi yayın klasörüne yöneltin, uygulama havuzunda "Disable Overlapped Recycle" ayarını açın. IIS ve Linux üzerinde henüz denenmedi.

Uygulama yalnızca `AllowedHosts` ayarındaki adreslere yanıt verir. Sayfa "Invalid Hostname" diyorsa adresinizi oraya ekleyin.

Kurulum ve güncelleme için SQL hesabının `db_owner` olması gerekir. Veritabanını da kurulum oluşturacaksa `dbcreator` ekleyin.

## Yedek ve güncelleme

Yedek alma, zamanlama ve geri yükleme **Yedekleme ve geri yükleme** sayfasındadır. Geri yükleme parolanızı ister ve önce mevcut veritabanının kopyasını alır. `keys` klasörünü de yedekleyin, veritabanı yedeğiyle aynı yerde tutmayın.

Yeni sürüme geçerken yedek alın, uygulamayı durdurun, dosyaları değiştirin ve yeniden başlatın. `appsettings.json` ile `keys` klasörü yerinde kalsın. Ardından **Sistem sağlığı** sayfasında **Veritabanını güncelle** düğmesine basın.

## Masaüstü uygulaması

`ReelManagerDeskop` klasöründeki Windows uygulaması ya bu bilgisayarda yerel sunucu başlatır ya da var olan sunucuya HTTPS ile bağlanır. İnternetsiz eşitleme yapmaz. Kurulum paketleri imzasız olduğu için Windows uyarı gösterir.

## API

**API anahtarları** sayfasından anahtar oluşturun. Aşağıdaki örnek `components.view` ve `inventory.operate` izinlerini kullanır.

```powershell
$base = "https://reels.example.com"
$headers = @{ "X-Api-Key" = $env:RM_API_KEY }

$part = (Invoke-RestMethod "$base/api/components?search=0.1 uF" -Headers $headers).data.items[0]

$body = @{ componentId = $part.id; warehouseId = 1; quantity = 25; idempotencyKey = "siparis-1042-3" } | ConvertTo-Json
Invoke-RestMethod "$base/api/stock/out" -Method Post -Headers $headers -ContentType "application/json" -Body $body
```

`idempotencyKey` aynı kaldıkça istek kaç kez gelirse gelsin stok bir kez düşer. Bütün adresler çalışan uygulamada `/api/docs` sayfasındadır.

## Hata kodları

Her hata `RM-STOCK-0001` gibi bir numarayla gelir. Nedeni ve çözümü [Erorr_Code.md](Erorr_Code.md) dosyasında ve uygulamadaki **Hata kodları** sayfasında yazar.

Sorun bildirmek için [kayıt açın](https://github.com/hamzadenizyilmaz/ReelManager/issues). Güvenlik açıklarını [SECURITY.md](SECURITY.md) dosyasındaki yoldan bildirin.

## Geliştirme

Sunucu ASP.NET Core ve Dapper, arayüz React, masaüstü Electron ile yazıldı. Arayüzü değiştirmek için Node.js 22 gerekir:

```powershell
cd ReelManager/ReelManager/ClientApp
npm ci
npm run build
```

Testler ve kurallar [CONTRIBUTING.md](CONTRIBUTING.md) dosyasında, sürüm notları [CHANGELOG.md](CHANGELOG.md) dosyasında.

## Lisans

[AGPL-3.0](LICENSE). Kullanılan paketler [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) dosyasında.

[Hamza Deniz Yılmaz](https://github.com/hamzadenizyilmaz) geliştiriyor, [Bilhost](https://www.bilhost.com/panel/aff.php?aff=37) destekliyor. [reelmanager.com.tr](https://reelmanager.com.tr)
