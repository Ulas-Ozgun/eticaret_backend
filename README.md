# ÖZGÜN SHOP API

ÖZGÜN SHOP bitirme projesinin ASP.NET Core 8 API'sidir. Ürün, sepet, sipariş, favori, yorum, satıcı onayı, admin işlemleri ve görsel aramayı yönetir.

Canlı demo: [https://ozgunshop.com](https://ozgunshop.com)

Arayüz: [eticaret_frontend](https://github.com/Ulas-Ozgun/eticaret_frontend)

Site demo amaçlıdır. Kart tahsilatı ve gerçek kargo yoktur.

## Ne yapar

- Onaylı ürünleri listeler, arar, sıralar ve sayfalar.
- Kategori, alt kategori, beden ve numara bilgisini verir.
- Kayıt, giriş, profil, şifre değiştirme ve şifre sıfırlama yapar.
- Sepeti kullanıcıya özel tutar ve demo sipariş oluşturur.
- Sipariş durumunu kurallı şekilde ilerletir, iptalde stoğu geri koyar.
- Favori, son bakılanlar ve satın alma sonrası yorumu yönetir.
- Satıcı başvurusunu admin onayına düşürür.
- Satıcının eklediği veya düzenlediği ürünü admin onayına düşürür.
- Fotoğrafı CLIP vektörüne çevirip pgvector ile benzer ürünleri bulur.
- Yorum metninden Gemini ile özet üretebilir.
- İletişim mesajını kaydeder ve yapılandırılmış adrese mail atar.

Ayrıntılı kullanım ve özellik anlatımı arayüz README'sindedir.

## Satıcı ve ürün onayı

Satıcı ürün eklediğinde kayıt `IsApproved = false` olur. Bu ürün mağazada, görsel aramada ve satın almada yer almaz.

Admin bekleyen ürünü onaylar veya reddeder. Satıcı kendi ürününü güncellerse onay yeniden kalkar. Admin'in eklediği ürün doğrudan onaylı olabilir.

Satıcı başvurusu da aynı şekildedir: kullanıcı başvurur, admin onaylarsa rol `Satıcı` olur.

## Güvenlik

- Şifreler BCrypt ile hashlenir.
- JWT, `HttpOnly` çerezde tutulur. Canlıda çerez güvenli işaretlenir.
- Rol kontrolü API tarafındadır. Satıcı yalnızca kendi ürününü ve kendi siparişini değiştirir.
- Kullanıcı yalnızca kendi sepetini, siparişini ve profilini görür.
- Kullanıcı listesi, iletişim mesajları ve onay işlemleri admin rolüne kapalıdır.
- Kayıtta doğrulama sorusu ve gizli alan kontrolü vardır.
- Giriş, kayıt, iletişim ve görsel arama istek sınırına bağlıdır.
- Görsel yüklemede tür ve 5 MB sınırı vardır.
- Şifre sıfırlama jetonu hashlenir ve 30 dakika sonra geçersiz olur.
- Production ortamında örnek JWT, boş SMTP, boş CORS veya yer tutucu veritabanı şifresi ile uygulama açılmaz.
- Swagger yalnızca Development ortamında açıktır.
- Gizli değerler `appsettings.json` içine yazılmaz. Yerelde user-secrets, canlıda ortam değişkeni kullanılır.

`appsettings.json` içindeki değerler yer tutucudur. Gerçek şifre, API anahtarı ve kurulum anahtarı repoya eklenmez.

## Yerel kurulum

Gerekenler: .NET 8 SDK, PostgreSQL, pgvector. Görsel arama için Python 3 ve `ai_service` bağımlılıkları gerekir.

1. PostgreSQL'de `bitirme_projesi` veritabanını oluştur ve pgvector eklentisini aç.
2. Yerel sırları user-secrets ile ver. En azından bağlantı dizesi ve JWT anahtarı gerekir.

```powershell
cd bitirme_projesi
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=bitirme_projesi;Username=postgres;Password=YEREL_SIFRE"
dotnet user-secrets set "Jwt:Key" "en-az-32-karakterlik-yerel-jwt-anahtari"
dotnet run --launch-profile http
```

API varsayılan olarak `http://localhost:5103` üzerinde açılır. Şema uygulama başlarken kontrol edilir.

Görsel arama için:

```powershell
cd bitirme_projesi\ai_service
python -m venv .venv
.\.venv\Scripts\pip install -r requirements.txt
$env:EMBED_KEY = "yerel-embed-anahtari"
python main.py
```

API'deki `Embed:Key` ile CLIP servisindeki `EMBED_KEY` aynı olmalıdır. Gemini özeti için `Gemini:ApiKey` gerekir. Bu anahtar yoksa mağaza çalışır, özet üretilmez.

Şifre sıfırlama ve sipariş mailleri için SMTP gerekir. Yerelde SMTP yoksa geliştirme ortamı postayı yerel klasöre yazabilir. Canlıda SMTP zorunludur.

## Test

```powershell
dotnet test bitirme_projesi\bitirme_projesi.Tests\bitirme_projesi.Tests.csproj
```

Testler production korumasının zayıf ayarları reddettiğini kontrol eder.

## Önemli uçlar

| Uç | Kim | Ne yapar |
| --- | --- | --- |
| `GET /api/auth/register-challenge` | herkes | Kayıt sorusu üretir |
| `POST /api/auth/register` | herkes | Kullanıcı kaydı |
| `POST /api/auth/login` | herkes | Giriş |
| `POST /api/auth/seller-request` | giriş yapmış kullanıcı | Satıcı başvurusu |
| `POST /api/auth/seller-requests/{id}/approve` | admin | Satıcıyı onaylar |
| `GET /api/Product/paginated` | herkes | Onaylı ürün listesi |
| `POST /api/Product/add-with-image` | admin, satıcı | Ürün ekler. Satıcıda onay bekler |
| `GET /api/Product/pending` | admin | Onay bekleyen ürünler |
| `POST /api/Product/{id}/approve` | admin | Ürünü yayına alır |
| `POST /api/Product/search-by-image` | giriş yapmış kullanıcı | Görsel arama |
| `POST /api/Cart/purchase/{userId}` | sepet sahibi | Demo sipariş |
| `POST /api/Order/{id}/cancel` | sipariş sahibi veya admin | Bekleyen siparişi iptal eder |
| `GET /api/contact` | admin | İletişim mesajları |
| `GET /health` | herkes | Sağlık kontrolü |

## Canlı yayın

Canlıda API Docker içinde çalışır. Ayarlar ortam değişkeninden gelir: bağlantı dizesi, JWT, admin kurulum anahtarı, görsel arama anahtarı, CORS, SMTP ve site adresi. Bu değerler sunucudaki `.env` dosyasındadır ve git'e girmez.

Görseller konteyner içine gömülmek zorunda değildir. Yayın ortamında medya klasörü dışarıdan bağlanır.
