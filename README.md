# YMH219 - Yüz Tanıma Uygulaması (Face Recognition App)

**Halid Hacbekkur — 250541608**  
YMH219 Nesne Tabanlı Programlama Dersi Projesi

---

## 📋 Proje Açıklaması

OpenCvSharp4 kütüphanesi kullanarak geliştirilmiş, gerçek zamanlı yüz algılama ve tanıma yapabilen bir Windows Forms masaüstü uygulamasıdır.

### Temel Özellikler

- 🎥 **Canlı Kamera Görüntüsü** — Bilgisayar kamerasından 640×480 çözünürlükte, ~30 FPS canlı görüntü akışı
- 👤 **Yüz Algılama** — Haar Cascade sınıflandırıcı ile gerçek zamanlı yüz tespiti
- 👁 **Göz Algılama** — Tespit edilen yüz bölgesinde göz tespiti
- 📸 **Yüz Kayıt** — Algılanan yüzleri isimle birlikte sisteme kaydetme
- 🧠 **LBP Histogram Tanıma** — Özel yazılmış Local Binary Pattern (LBP) tabanlı yüz tanıma algoritması
- 💾 **Model Kayıt/Yükleme** — Eğitilen modeli JSON formatında diske kaydetme ve geri yükleme
- 🖼 **Resim Yükleme** — Dosyadan resim yükleyerek yüz algılama/tanıma yapma

---

## 📸 Ekran Görüntüleri

### Ana Ekran
![Ana Ekran](screenshots/01_ana_ekran.png)

### Yüz Algılama
![Yüz Algılama](screenshots/02_yuz_algilama.png)

### Yüz Tanıma
![Yüz Tanıma](screenshots/03_yuz_tanima.png)

---

## 🏗 Mimari

| Dosya | Açıklama |
|-------|----------|
| `Form1.cs` | Ana form — kamera yönetimi, UI kontrolleri, olay işleyicileri |
| `Form1.Designer.cs` | Form tasarımcı partial sınıfı |
| `YuzAlgilayici.cs` | Haar Cascade tabanlı yüz ve göz algılama sınıfı |
| `YuzTaniyici.cs` | Özel LBP histogram tabanlı yüz tanıma sınıfı |
| `cascades/` | Haar Cascade XML dosyaları (OpenCV'den) |

### Sınıf Diyagramı

```
Form1 (Windows Form)
 ├── YuzAlgilayici  →  Haar Cascade (yüz + göz tespiti)
 └── YuzTaniyici    →  LBP Histogram (eğitim + tahmin)
```

---

## 🔧 Kurulum ve Çalıştırma

### Gereksinimler
- .NET 10 SDK
- Windows 10/11 (x64)
- Web kamerası (isteğe bağlı — resim yükleme ile de çalışır)

### Derleme ve Çalıştırma
```bash
dotnet restore
dotnet build -c Release
dotnet run -c Release
```

### NuGet Paketleri
| Paket | Versiyon |
|-------|----------|
| OpenCvSharp4 | 4.14.0.20261127 |
| OpenCvSharp4.Extensions | 4.14.0.20261127 |
| OpenCvSharp4.runtime.win | 4.14.0.20261127 |

---

## 🧠 Algoritma Detayları

### Yüz Algılama (Haar Cascade)
- `haarcascade_frontalface_default.xml` ile yüz tespiti
- `haarcascade_eye.xml` ile göz tespiti
- Histogram eşitleme ön işlemi ile doğruluk artırma
- Parametreler: scaleFactor=1.1, minNeighbors=5, minSize=80×80

### Yüz Tanıma (LBP Histogram)
- **Local Binary Pattern (LBP):** Her piksel için 8 komşu karşılaştırması ile 256 farklı doku deseni
- **Grid tabanlı histogram:** Yüz bölgesi 8×8 hücreye bölünür, her hücre için 256 bin'lik histogram
- **Toplam özellik vektörü:** 8 × 8 × 256 = 16.384 boyutlu
- **Karşılaştırma:** Histogram korelasyonu (Cv2.CompareHist, Correl metodu)
- **Eşik değeri:** 0.3 altı güven → "Bilinmiyor" etiketi
- **Unsafe kod** ile yüksek performanslı piksel erişimi

---

## ✅ Test Sonuçları

```
═══ 1. Cascade Dosya Testleri ═══
  ✓ haarcascade_frontalface_default.xml mevcut
  ✓ haarcascade_eye.xml mevcut

═══ 2. CascadeClassifier Yükleme ═══
  ✓ Yüz cascade yüklendi
  ✓ Göz cascade yüklendi

═══ 4. Boş Görüntü Testi ═══
  ✓ Siyah görüntüde yüz bulunamadı

═══ 5. LBP Histogram Hesaplama ═══
  ✓ Histogram boyutu doğru (16384)
  ✓ Aynı görüntü korelasyonu ≈ 1.0 (=1.0000)
  ✓ Farklı görüntü korelasyonu < 0.95 (=0.8392)

═══ 6. OpenCV Temel İşlemler ═══
  ✓ BGR→Gray dönüşüm başarılı
  ✓ Boyut korundu
  ✓ Resize başarılı (200→100)
  ✓ EqualizeHist başarılı

  TOPLAM: 12 test | ✓ 12 geçti | ✗ 0 başarısız
```

---

## ⚠ Bilinen Kısıtlamalar

- Haar Cascade cepheden olmayan yüzleri algılayamaz
- LBP tanıma doğruluğu kişi başına en az 5-10 örnek ile artar
- Işık koşullarındaki büyük değişiklikler tanıma doğruluğunu düşürebilir
- OpenCvSharp4 v4.14'te `FaceRecognizer` contrib modülü bulunmadığından özel LBP implementasyonu kullanılmıştır

---

## 📄 Lisans

Bu proje YMH219 dersi kapsamında eğitim amaçlı geliştirilmiştir.
