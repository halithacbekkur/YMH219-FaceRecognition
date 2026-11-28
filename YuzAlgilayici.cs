using System;
using System.Collections.Generic;
using System.IO;
using OpenCvSharp;

namespace YMH219_FaceRecognition
{
    /// <summary>
    /// Haar Cascade kullanarak görüntüde yüz ve göz algılar.
    /// </summary>
    public sealed class YuzAlgilayici : IDisposable
    {
        private CascadeClassifier? _yuzCascade;
        private CascadeClassifier? _gozCascade;

        public bool Hazir => _yuzCascade != null;

        /// <summary>Cascade XML dosyalarını yükler.</summary>
        public void Yukle(string yuzXml, string? gozXml = null)
        {
            if (!File.Exists(yuzXml))
                throw new FileNotFoundException("Yüz cascade dosyası bulunamadı.", yuzXml);

            _yuzCascade = new CascadeClassifier(yuzXml);
            if (_yuzCascade.Empty())
                throw new InvalidDataException("Yüz cascade dosyası geçersiz.");

            if (gozXml != null && File.Exists(gozXml))
            {
                _gozCascade = new CascadeClassifier(gozXml);
                if (_gozCascade.Empty()) _gozCascade = null;
            }
        }

        /// <summary>
        /// Görüntüdeki yüzleri algılar.
        /// </summary>
        public Rect[] YuzBul(Mat goruntu, double olcek = 1.1, int minKomsu = 5, int minBoyut = 30)
        {
            if (_yuzCascade == null) throw new InvalidOperationException("Cascade yüklenmedi.");
            using var gri = new Mat();
            if (goruntu.Channels() > 1)
                Cv2.CvtColor(goruntu, gri, ColorConversionCodes.BGR2GRAY);
            else
                goruntu.CopyTo(gri);
            Cv2.EqualizeHist(gri, gri);

            return _yuzCascade.DetectMultiScale(
                gri, olcek, minKomsu,
                HaarDetectionTypes.ScaleImage,
                new OpenCvSharp.Size(minBoyut, minBoyut));
        }

        /// <summary>Yüz bölgesi içindeki gözleri algılar.</summary>
        public Rect[] GozBul(Mat yuzBolgesi)
        {
            if (_gozCascade == null) return Array.Empty<Rect>();
            using var gri = new Mat();
            if (yuzBolgesi.Channels() > 1)
                Cv2.CvtColor(yuzBolgesi, gri, ColorConversionCodes.BGR2GRAY);
            else
                yuzBolgesi.CopyTo(gri);
            return _gozCascade.DetectMultiScale(gri, 1.1, 3, HaarDetectionTypes.ScaleImage, new OpenCvSharp.Size(20, 20));
        }

        /// <summary>
        /// Görüntü üzerinde yüzlerin etrafına dikdörtgen, gözlerin etrafına daire çizer.
        /// </summary>
        public List<Rect> IsaretleVeCiz(Mat goruntu, Scalar yuzRenk, Scalar gozRenk, int kalinlik = 2)
        {
            var yuzler = YuzBul(goruntu);
            foreach (var y in yuzler)
            {
                Cv2.Rectangle(goruntu, y, yuzRenk, kalinlik);
                if (_gozCascade != null)
                {
                    using var yuzBolgesi = new Mat(goruntu, y);
                    var gozler = GozBul(yuzBolgesi);
                    foreach (var g in gozler)
                    {
                        var merkez = new OpenCvSharp.Point(y.X + g.X + g.Width / 2, y.Y + g.Y + g.Height / 2);
                        Cv2.Circle(goruntu, merkez, g.Width / 3, gozRenk, kalinlik);
                    }
                }
            }
            return new List<Rect>(yuzler);
        }

        /// <summary>Yüz bölgesini gri tonlu ve yeniden boyutlandırılmış olarak döndürür (tanıma için).</summary>
        public static Mat YuzHazirla(Mat goruntu, Rect yuz, int boyut = 200)
        {
            using var gri = new Mat();
            if (goruntu.Channels() > 1)
                Cv2.CvtColor(goruntu, gri, ColorConversionCodes.BGR2GRAY);
            else
                goruntu.CopyTo(gri);
            using var kesim = new Mat(gri, yuz);
            var sonuc = new Mat();
            Cv2.Resize(kesim, sonuc, new OpenCvSharp.Size(boyut, boyut));
            Cv2.EqualizeHist(sonuc, sonuc);
            return sonuc;
        }

        public void Dispose()
        {
            _yuzCascade?.Dispose();
            _gozCascade?.Dispose();
        }
    }
}
