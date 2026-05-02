# Emanet

Minimal, kendi sunucunuzda çalışan pastebin ve dosya paylaşım servisi. Metin ya da
dosya yükleyin, kısa bir URL alın, paylaşın. Rust'taki
[rustypaste](https://github.com/orhun/rustypaste) projesinin .NET 10 karşılığı.

> *Emanet*: birinin korumasına bırakılan şey. Tek binary, basit konfigürasyon,
> minimum bağımlılık.

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](#lisans)

---

## Özellikler

- Raw body veya multipart form ile yükleme
- Her yükleme için kısa, karışmayacak ID (varsayılan 8 karakter, 32'lik alfabe)
- TTL: süresi dolan içerikler arka plan worker'ı tarafından otomatik silinir
- İsteğe bağlı `X-Api-Key` doğrulaması (upload ve admin için ayrı anahtarlar)
- IP başına yazma istekleri için rate limit
- SQLite tek dosya metadata, dosya içerikleri disk üzerinde
- Serilog ile yapılandırılmış log (konsol + günlük rotasyonlu dosya)
- Tek dosya self-contained binary veya Docker image olarak çalıştırılabilir

## Hızlı Başlangıç

### Docker

```bash
docker build -t emanet -f docker/Dockerfile .
docker run -d -p 8080:8080 -v emanet-data:/data --name emanet emanet
```

### Geliştirme

```bash
dotnet run --project src/Emanet.Api
```

Servis varsayılan olarak `http://localhost:5000` üzerinden ayağa kalkar.

### Hızlı kullanım

```bash
# Metin yükle
echo "merhaba dünya" | curl --data-binary @- http://localhost:8080/
# http://localhost:8080/a3k9xm2p

# Dosya yükle (multipart)
curl -F "file=@notlar.txt" http://localhost:8080/api/upload

# İçeriği getir
curl http://localhost:8080/a3k9xm2p

# 1 saatlik TTL ile yükle
curl -H "X-Expires-In: 01:00:00" --data-binary "geçici" http://localhost:8080/

# Süresiz (TTL kapalı)
curl -H "X-Expires-In: never" --data-binary "kalıcı" http://localhost:8080/
```

## API

| Method   | Route          | Açıklama                                              |
| -------- | -------------- | ----------------------------------------------------- |
| `POST`   | `/`            | Raw body upload, `Content-Type` orijinalden saklanır  |
| `POST`   | `/api/upload`  | Multipart form upload (`file` alanı)                  |
| `GET`    | `/{id}`        | İçeriği getir, orijinal MIME ile servis et            |
| `GET`    | `/{id}/raw`    | İçeriği `text/plain` olarak servis et                 |
| `DELETE` | `/{id}`        | Sil, `X-Api-Key` admin anahtarı gerekli               |
| `GET`    | `/stats`       | Toplam paste sayısı, admin anahtarı gerekli           |
| `GET`    | `/health`      | Liveness probe                                        |

### İstek başlıkları

- `X-Expires-In`: TTL süresi (`HH:MM:SS`, `D.HH:MM:SS` ya da `never`). Boşsa
  varsayılan TTL uygulanır, `Expiration:Max` üzerini kapaktan keser.
- `X-Api-Key`: API key gerektiren endpoint'ler için.

### Cevap

Başarılı upload'lar düz metin olarak tek satır URL döner:

```
http://localhost:8080/a3k9xm2p
```

Hatalar [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) Problem Details
formatında döner.

## Konfigürasyon

`appsettings.json` veya environment variable ile (çift alt çizgi
section ayracı):

```json
{
  "Emanet": {
    "Storage": {
      "Path": "./data/uploads",
      "MaxFileSizeBytes": 10485760
    },
    "Expiration": {
      "Default": "7.00:00:00",
      "Max": "30.00:00:00",
      "CleanupInterval": "00:15:00"
    },
    "Auth": {
      "UploadRequiresKey": false,
      "UploadKeys": [],
      "AdminKeys": []
    },
    "Id": {
      "Length": 8,
      "Alphabet": "abcdefghijkmnpqrstuvwxyz23456789"
    },
    "RateLimit": {
      "UploadsPerMinutePerIp": 10
    }
  }
}
```

Örnek environment override:

```bash
export Emanet__Storage__Path=/var/emanet/data
export Emanet__Auth__UploadRequiresKey=true
export Emanet__Auth__UploadKeys__0=your-secret-key
```

ID alfabesi varsayılan olarak karışabilecek karakterleri (`0`, `O`, `l`, `1`)
içermez. `32^8 ≈ 1` trilyon kombinasyon; pratikte çakışma olmaz, yine de DB
seviyesinde retry mantığı vardır.

## Build

```bash
# Test
dotnet test

# Release
dotnet publish src/Emanet.Api -c Release -o out

# Linux x64 self-contained tek dosya
dotnet publish src/Emanet.Api -c Release \
    -r linux-x64 --self-contained \
    -p:PublishSingleFile=true -p:PublishTrimmed=true

# NativeAOT (en küçük binary, en hızlı startup)
dotnet publish src/Emanet.Api -c Release \
    -r linux-x64 -p:PublishAot=true
```

## Mimari

```
┌─────────────┐      ┌──────────────┐      ┌──────────────┐
│ HTTP Client │─────▶│  Endpoints   │─────▶│  IFileStore  │
└─────────────┘      └──────┬───────┘      └──────┬───────┘
                            │                     │
                            ▼                     ▼
                     ┌──────────────┐      ┌──────────────┐
                     │ IMetadataRepo│      │  Filesystem  │
                     └──────┬───────┘      └──────────────┘
                            │
                            ▼
                     ┌──────────────┐
                     │ SQLite (.db) │
                     └──────────────┘
```

`IFileStore` ve `IMetadataRepository` soyutlamaları sayesinde ileride S3,
Azure Blob ya da başka bir backend eklenebilir.

```
src/
├── Emanet.Api/        ASP.NET Core host, endpoints, middleware, worker
└── Emanet.Core/       Framework'ten bağımsız iş mantığı, storage, data, ID üretimi
tests/
├── Emanet.Api.Tests/  Integration (WebApplicationFactory)
└── Emanet.Core.Tests/ Unit
docker/Dockerfile
```

## Roadmap

- [x] Temel upload/download + SQLite metadata
- [x] TTL + cleanup worker
- [x] API key auth
- [x] Rate limiting
- [x] Docker image
- [ ] S3 uyumlu backend (`IFileStore` implementasyonu)
- [ ] Web arayüzü (basit HTML, drag-drop)
- [ ] Syntax highlighting

## Lisans

MIT.
