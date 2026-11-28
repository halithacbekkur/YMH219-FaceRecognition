using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenCvSharp;

namespace YMH219_FaceRecognition
{
    /// <summary>
    /// Histogram tabanlı yüz tanıyıcı.
    /// Her kişinin yüz örneklerinin LBP histogramlarını saklar,
    /// tanıma sırasında en yakın histogramı bulur.
    /// OpenCvSharp4'ün yeni sürümlerinde FaceRecognizer contrib modülü 
    /// ayrı paket olarak dağıtılmadığı için kendi implementasyonumuzu kullanıyoruz.
    /// </summary>
    public sealed class YuzTaniyici : IDisposable
    {
        private readonly Dictionary<int, string> _etiketler = new();
        private readonly List<(int Id, Mat Histogram)> _ornekler = new();
        private int _sonrakiId = 0;
        private bool _egitildi = false;

        /// <summary>Kayıtlı kişi sayısı.</summary>
        public int KisiSayisi => _etiketler.Count;
        /// <summary>Toplam yüz örneği sayısı.</summary>
        public int OrnekSayisi => _ornekler.Count;
        public bool Egitildi => _egitildi;

        /// <summary>Kayıtlı kişi adlarını döndürür.</summary>
        public IReadOnlyList<string> Kisiler => _etiketler.Values.OrderBy(x => x).ToList();

        // ── LBP Parametreleri ───────────────────────────────────────
        private const int GridX = 8;
        private const int GridY = 8;
        private const int HistBins = 256;   // 8 komşu → 2^8 = 256 olası LBP değeri

        /// <summary>Yeni bir kişi ekler ve id'sini döndürür.</summary>
        public int KisiEkle(string ad)
        {
            ad = ad.Trim();
            if (string.IsNullOrEmpty(ad)) throw new ArgumentException("Kişi adı boş olamaz.");
            var mevcut = _etiketler.FirstOrDefault(x => x.Value.Equals(ad, StringComparison.OrdinalIgnoreCase));
            if (mevcut.Value != null) return mevcut.Key;
            int id = _sonrakiId++;
            _etiketler[id] = ad;
            return id;
        }

        /// <summary>Kişiye ait yüz örneği ekler. Mat 200x200 gri tonlu olmalı.</summary>
        public void OrnekEkle(int kisiId, Mat yuz)
        {
            if (!_etiketler.ContainsKey(kisiId))
                throw new ArgumentException($"Kişi ID {kisiId} bulunamadı.");
            var hist = LbpHistogramHesapla(yuz);
            _ornekler.Add((kisiId, hist));
            _egitildi = false;
        }

        /// <summary>Toplu ekleme.</summary>
        public void TopluEkle(string ad, IEnumerable<Mat> yuzler)
        {
            int id = KisiEkle(ad);
            foreach (var y in yuzler) OrnekEkle(id, y);
        }

        /// <summary>En az 2 farklı kişi gerektirir.</summary>
        public void Egit()
        {
            if (_etiketler.Count < 2)
                throw new InvalidOperationException("Tanıma için en az 2 farklı kişi gerekir.");
            if (_ornekler.Count < 2)
                throw new InvalidOperationException("Tanıma için en az 2 yüz örneği gerekir.");
            _egitildi = true;
        }

        /// <summary>
        /// Verilen yüzü tanır. Düşük mesafe = daha iyi eşleşme.
        /// </summary>
        public (string Ad, double Guven) Tani(Mat yuz)
        {
            if (!_egitildi) throw new InvalidOperationException("Tanıyıcı henüz eğitilmedi.");
            var sorgu = LbpHistogramHesapla(yuz);

            double enIyiMesafe = double.MaxValue;
            int enIyiId = -1;

            foreach (var (id, hist) in _ornekler)
            {
                double mesafe = Cv2.CompareHist(sorgu, hist, HistCompMethods.Correl);
                // Correl: 1.0 = mükemmel eşleşme, 0 veya negatif = farklı
                double uzaklik = 1.0 - mesafe;   // 0'a yakın = çok benzer
                if (uzaklik < enIyiMesafe)
                {
                    enIyiMesafe = uzaklik;
                    enIyiId = id;
                }
            }

            sorgu.Dispose();
            string ad = _etiketler.TryGetValue(enIyiId, out var isim) ? isim : "Bilinmiyor";
            double guvenSkor = enIyiMesafe * 100;   // 0 = mükemmel eşleşme
            if (guvenSkor > 60) ad = "Bilinmiyor";
            return (ad, guvenSkor);
        }

        /// <summary>Tüm verileri temizler.</summary>
        public void Sifirla()
        {
            foreach (var (_, h) in _ornekler) h.Dispose();
            _ornekler.Clear();
            _etiketler.Clear();
            _sonrakiId = 0;
            _egitildi = false;
        }

        /// <summary>Model ve etiketleri dosyaya kaydeder.</summary>
        public void Kaydet(string klasor)
        {
            if (!_egitildi) throw new InvalidOperationException("Önce eğitilmeli.");
            Directory.CreateDirectory(klasor);
            // Etiketler
            File.WriteAllText(Path.Combine(klasor, "etiketler.json"),
                JsonSerializer.Serialize(_etiketler));
            // Histogramlar
            var veri = _ornekler.Select(o =>
            {
                var arr = new float[o.Histogram.Rows * o.Histogram.Cols];
                System.Runtime.InteropServices.Marshal.Copy(o.Histogram.Data, arr, 0, arr.Length);
                return new { Id = o.Id, Hist = arr };
            }).ToList();
            File.WriteAllText(Path.Combine(klasor, "histogramlar.json"),
                JsonSerializer.Serialize(veri));
        }

        /// <summary>Daha önce kaydedilmiş modeli yükler.</summary>
        public void Yukle(string klasor)
        {
            string etiketYol = Path.Combine(klasor, "etiketler.json");
            string histYol = Path.Combine(klasor, "histogramlar.json");
            if (!File.Exists(etiketYol) || !File.Exists(histYol))
                throw new FileNotFoundException("Model dosyaları bulunamadı.", klasor);

            _etiketler.Clear();
            foreach (var (_, h) in _ornekler) h.Dispose();
            _ornekler.Clear();

            var etiketler = JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllText(etiketYol));
            if (etiketler != null) foreach (var kv in etiketler) _etiketler[kv.Key] = kv.Value;
            _sonrakiId = _etiketler.Count > 0 ? _etiketler.Keys.Max() + 1 : 0;

            using var doc = JsonDocument.Parse(File.ReadAllText(histYol));
            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                int id = elem.GetProperty("Id").GetInt32();
                var arr = elem.GetProperty("Hist").EnumerateArray().Select(x => x.GetSingle()).ToArray();
                var mat = new Mat(arr.Length, 1, MatType.CV_32F);
                System.Runtime.InteropServices.Marshal.Copy(arr, 0, mat.Data, arr.Length);
                _ornekler.Add((id, mat));
            }
            _egitildi = true;
        }

        // ════════════════════════════════════════════════════════════
        //  LBP HISTOGRAM HESAPLAMA
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Görüntünün LBP (Local Binary Pattern) histogramını hesaplar.
        /// Görüntü GridX × GridY hücreye bölünür, her hücre için 256 bin'lik histogram
        /// hesaplanır ve birleştirilir.
        /// </summary>
        private static Mat LbpHistogramHesapla(Mat gri)
        {
            // LBP görüntüsü oluştur
            int h = gri.Rows, w = gri.Cols;
            var lbp = new Mat(h, w, MatType.CV_8UC1, Scalar.All(0));

            unsafe
            {
                byte* src = (byte*)gri.Data;
                byte* dst = (byte*)lbp.Data;
                int step = (int)gri.Step();
                int dstStep = (int)lbp.Step();

                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        byte merkez = src[y * step + x];
                        byte kod = 0;
                        if (src[(y - 1) * step + (x - 1)] >= merkez) kod |= 1;
                        if (src[(y - 1) * step + x]       >= merkez) kod |= 2;
                        if (src[(y - 1) * step + (x + 1)] >= merkez) kod |= 4;
                        if (src[y * step + (x + 1)]       >= merkez) kod |= 8;
                        if (src[(y + 1) * step + (x + 1)] >= merkez) kod |= 16;
                        if (src[(y + 1) * step + x]       >= merkez) kod |= 32;
                        if (src[(y + 1) * step + (x - 1)] >= merkez) kod |= 64;
                        if (src[y * step + (x - 1)]       >= merkez) kod |= 128;
                        dst[y * dstStep + x] = kod;
                    }
                }
            }

            // Hücre bazlı histogram
            int hucreH = h / GridY, hucreW = w / GridX;
            int toplamBin = GridX * GridY * HistBins;
            var sonuc = new Mat(toplamBin, 1, MatType.CV_32F, Scalar.All(0));

            unsafe
            {
                float* hist = (float*)sonuc.Data;
                byte* lbpPtr = (byte*)lbp.Data;
                int lbpStep = (int)lbp.Step();
                int idx = 0;

                for (int gy = 0; gy < GridY; gy++)
                {
                    for (int gx = 0; gx < GridX; gx++)
                    {
                        int baslangicIdx = idx * HistBins;
                        int sy = gy * hucreH, sx = gx * hucreW;
                        int ey = Math.Min(sy + hucreH, h), ex = Math.Min(sx + hucreW, w);
                        int piksel = 0;

                        for (int y = sy; y < ey; y++)
                            for (int x = sx; x < ex; x++)
                            {
                                hist[baslangicIdx + lbpPtr[y * lbpStep + x]]++;
                                piksel++;
                            }

                        // Normalize
                        if (piksel > 0)
                            for (int b = 0; b < HistBins; b++)
                                hist[baslangicIdx + b] /= piksel;

                        idx++;
                    }
                }
            }

            lbp.Dispose();
            return sonuc;
        }

        public void Dispose()
        {
            foreach (var (_, h) in _ornekler) h.Dispose();
        }
    }
}
