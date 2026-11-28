using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace YMH219_FaceRecognition
{
    public partial class Form1 : Form
    {
        // ── Mantık ──────────────────────────────────────────────────
        private readonly YuzAlgilayici _algilayici = new();
        private readonly YuzTaniyici _taniyici = new();
        private VideoCapture? _kamera;
        private CancellationTokenSource? _iptal;
        private bool _kameraAcik;

        // ── Renkler ─────────────────────────────────────────────────
        static readonly Color Arka   = Color.FromArgb(17, 17, 23);
        static readonly Color Pan    = Color.FromArgb(24, 24, 32);
        static readonly Color Kutu   = Color.FromArgb(36, 36, 48);
        static readonly Color Vurgu  = Color.FromArgb(99, 102, 241);
        static readonly Color Yesil  = Color.FromArgb(52, 211, 153);
        static readonly Color Kirmizi= Color.FromArgb(248, 113, 113);
        static readonly Color Sari   = Color.FromArgb(251, 191, 36);
        static readonly Color Yazi   = Color.FromArgb(235, 235, 250);
        static readonly Color Soluk  = Color.FromArgb(130, 130, 160);

        // ── Kontroller ──────────────────────────────────────────────
        private PictureBox _goruntu = null!;
        private Button _kameraBtn = null!, _resimBtn = null!, _kaydetBtn = null!, _egitBtn = null!;
        private TextBox _isimTxt = null!;
        private ListBox _kisiListesi = null!;
        private Label _durumLbl = null!, _bilgiLbl = null!, _baslik = null!;
        private Label _cevrimiciBaslik = null!;

        // ── Cascade yolları ─────────────────────────────────────────
        private string CascadeKlasoru => Path.Combine(AppContext.BaseDirectory, "cascades");
        private string YuzXml => Path.Combine(CascadeKlasoru, "haarcascade_frontalface_default.xml");
        private string GozXml => Path.Combine(CascadeKlasoru, "haarcascade_eye.xml");
        private string ModelKlasoru => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YMH219-FaceRecognition");

        public Form1()
        {
            InitUI();
            CascadeYukle();
        }

        // ════════════════════════════════════════════════════════════
        //  ARAYÜZ
        // ════════════════════════════════════════════════════════════
        private void InitUI()
        {
            Text = "Yüz Algılama ve Tanıma — YMH219";
            Size = new System.Drawing.Size(1060, 720);
            MinimumSize = new System.Drawing.Size(860, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Arka;
            ForeColor = Yazi;
            Font = new Font("Segoe UI", 9.5f);

            // ── Üst başlık ──────────────────────────────────────────
            var header = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 56, BackColor = Pan };
            _baslik = new Label
            {
                Text = "👤  Yüz Algılama ve Tanıma", Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Yazi, AutoSize = true, Location = new System.Drawing.Point(18, 12)
            };
            header.Controls.Add(_baslik);
            header.Controls.Add(new Label
            {
                Text = "Halid Hacbekkur · 250541608", ForeColor = Soluk, AutoSize = true,
                Location = new System.Drawing.Point(380, 20), Font = new Font("Segoe UI", 8.5f)
            });

            // ── SAĞ PANEL: kontroller ───────────────────────────────
            var sag = new System.Windows.Forms.Panel { Dock = DockStyle.Right, Width = 260, BackColor = Pan, Padding = new Padding(16) };

            var kaynak = AlanEtiketi("KAYNAK", 0);
            _kameraBtn = AnaBtn("📷 Kamerayı Başlat", Vurgu, Color.White, new System.Drawing.Point(0, 20));
            _kameraBtn.Click += (_, _) => KameraToggle();
            _resimBtn = AnaBtn("🖼 Resim Yükle", Kutu, Soluk, new System.Drawing.Point(0, 64));
            _resimBtn.Click += (_, _) => ResimYukle();

            var kayitBaslik = AlanEtiketi("YÜZ KAYIT", 114);
            var isimEtiket = AlanEtiketi("Kişi Adı:", 136);
            _isimTxt = new TextBox
            {
                Location = new System.Drawing.Point(0, 156), Width = 228, BackColor = Kutu, ForeColor = Yazi,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f)
            };
            _kaydetBtn = AnaBtn("📸 Yüzü Kaydet", Yesil, Color.White, new System.Drawing.Point(0, 192));
            _kaydetBtn.Click += (_, _) => YuzKaydet();
            _egitBtn = AnaBtn("🧠 Modeli Eğit", Sari, Arka, new System.Drawing.Point(0, 236));
            _egitBtn.Click += (_, _) => ModeliEgit();

            _cevrimiciBaslik = AlanEtiketi("KAYITLI KİŞİLER — 0", 286);
            _kisiListesi = new ListBox
            {
                Location = new System.Drawing.Point(0, 306), Size = new System.Drawing.Size(228, 200),
                BackColor = Kutu, ForeColor = Yazi, BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10f)
            };

            sag.Controls.AddRange(new Control[] { kaynak, _kameraBtn, _resimBtn, kayitBaslik, isimEtiket,
                _isimTxt, _kaydetBtn, _egitBtn, _cevrimiciBaslik, _kisiListesi });

            // ── ORTA: görüntü ───────────────────────────────────────
            var ortaPanel = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, BackColor = Arka, Padding = new Padding(12) };
            _goruntu = new PictureBox
            {
                Dock = DockStyle.Fill, BackColor = Color.FromArgb(10, 10, 16),
                SizeMode = PictureBoxSizeMode.Zoom
            };
            ortaPanel.Controls.Add(_goruntu);

            // ── Alt durum çubuğu ────────────────────────────────────
            var alt = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 32, BackColor = Color.FromArgb(10, 10, 16) };
            _durumLbl = new Label { Text = "Hazır", ForeColor = Yesil, AutoSize = true, Location = new System.Drawing.Point(12, 7), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            _bilgiLbl = new Label { Text = "", ForeColor = Soluk, AutoSize = true, Location = new System.Drawing.Point(200, 7), Font = new Font("Segoe UI", 8.5f) };
            alt.Controls.AddRange(new Control[] { _durumLbl, _bilgiLbl });

            Controls.Add(ortaPanel);
            Controls.Add(sag);
            Controls.Add(header);
            Controls.Add(alt);

            FormClosing += (_, _) => KameraDurdur();
        }

        static Label AlanEtiketi(string t, int y) => new()
        {
            Text = t, ForeColor = Soluk, AutoSize = true, Location = new System.Drawing.Point(0, y),
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
        };
        static Button AnaBtn(string t, Color bg, Color fg, System.Drawing.Point p)
        {
            var b = new Button
            {
                Text = t, Location = p, Size = new System.Drawing.Size(228, 36), BackColor = bg, ForeColor = fg,
                FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        // ════════════════════════════════════════════════════════════
        //  CASCADE YÜKLEME
        // ════════════════════════════════════════════════════════════
        private void CascadeYukle()
        {
            try
            {
                _algilayici.Yukle(YuzXml, GozXml);
                _durumLbl.Text = "Cascade yüklendi"; _durumLbl.ForeColor = Yesil;
            }
            catch (Exception ex)
            {
                _durumLbl.Text = "Cascade hatası"; _durumLbl.ForeColor = Kirmizi;
                MessageBox.Show($"Yüz algılama modeli yüklenemedi:\n{ex.Message}\n\nCascade dosyalarının 'cascades/' klasöründe olduğundan emin olun.",
                    "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            // Daha önce kaydedilmiş model varsa yükle
            try
            {
                if (File.Exists(Path.Combine(ModelKlasoru, "model.yml")))
                {
                    _taniyici.Yukle(ModelKlasoru);
                    KisiListesiGuncelle();
                    _durumLbl.Text = $"Model yüklendi ({_taniyici.KisiSayisi} kişi)";
                }
            }
            catch { /* ilk açılışta normal */ }
        }

        // ════════════════════════════════════════════════════════════
        //  KAMERA
        // ════════════════════════════════════════════════════════════
        private void KameraToggle()
        {
            if (_kameraAcik) KameraDurdur();
            else KameraBaslat();
        }

        private void KameraBaslat()
        {
            if (!_algilayici.Hazir) { Hata("Yüz algılama modeli yüklenmedi."); return; }
            try
            {
                _kamera = new VideoCapture(0);
                if (!_kamera.IsOpened()) { Hata("Kamera açılamadı. Başka bir uygulama kullanıyor olabilir."); return; }
                _kamera.Set(VideoCaptureProperties.FrameWidth, 640);
                _kamera.Set(VideoCaptureProperties.FrameHeight, 480);
            }
            catch (Exception ex) { Hata($"Kamera hatası: {ex.Message}"); return; }

            _kameraAcik = true;
            _kameraBtn.Text = "⏹ Kamerayı Durdur";
            _kameraBtn.BackColor = Kirmizi;
            _durumLbl.Text = "Kamera açık"; _durumLbl.ForeColor = Yesil;
            _iptal = new CancellationTokenSource();
            _ = KameraDongusuAsync(_iptal.Token);
        }

        private void KameraDurdur()
        {
            if (!_kameraAcik) return;
            _kameraAcik = false;
            _iptal?.Cancel();
            _kamera?.Release();
            _kamera?.Dispose();
            _kamera = null;
            _kameraBtn.Text = "📷 Kamerayı Başlat";
            _kameraBtn.BackColor = Vurgu;
            _durumLbl.Text = "Kamera kapatıldı"; _durumLbl.ForeColor = Soluk;
        }

        private Mat? _sonKare;

        private async Task KameraDongusuAsync(CancellationToken ct)
        {
            var yuzRenk = new Scalar(99, 102, 241);   // mor (BGR)
            var gozRenk = new Scalar(153, 211, 52);    // yeşil
            var bilinmeyenRenk = new Scalar(113, 113, 248);  // kırmızı

            while (!ct.IsCancellationRequested && _kamera != null && _kamera.IsOpened())
            {
                using var kare = new Mat();
                if (!_kamera.Read(kare) || kare.Empty()) { await Task.Delay(10, ct); continue; }
                Cv2.Flip(kare, kare, FlipMode.Y);   // ayna

                var yuzler = _algilayici.YuzBul(kare);
                int taninan = 0;
                foreach (var y in yuzler)
                {
                    string etiket = "?";
                    double guven = 0;
                    Scalar renk = yuzRenk;

                    if (_taniyici.Egitildi)
                    {
                        using var hazir = YuzAlgilayici.YuzHazirla(kare, y);
                        (etiket, guven) = _taniyici.Tani(hazir);
                        renk = etiket == "Bilinmiyor" ? bilinmeyenRenk : yuzRenk;
                        if (etiket != "Bilinmiyor") taninan++;
                    }

                    Cv2.Rectangle(kare, y, renk, 2);
                    string metin = _taniyici.Egitildi ? $"{etiket} ({guven:0.0})" : "Yuz";
                    Cv2.PutText(kare, metin, new OpenCvSharp.Point(y.X, y.Y - 8),
                        HersheyFonts.HersheySimplex, 0.7, renk, 2);

                    // Göz algılama
                    using var yuzBolgesi = new Mat(kare, y);
                    var gozler = _algilayici.GozBul(yuzBolgesi);
                    foreach (var g in gozler)
                    {
                        var merkez = new OpenCvSharp.Point(y.X + g.X + g.Width / 2, y.Y + g.Y + g.Height / 2);
                        Cv2.Circle(kare, merkez, g.Width / 3, gozRenk, 2);
                    }
                }

                _sonKare?.Dispose();
                _sonKare = kare.Clone();

                var bmp = BitmapConverter.ToBitmap(kare);
                if (!ct.IsCancellationRequested)
                {
                    BeginInvoke(() =>
                    {
                        var eski = _goruntu.Image;
                        _goruntu.Image = bmp;
                        eski?.Dispose();
                        _bilgiLbl.Text = $"Yüz: {yuzler.Length}  |  Tanınan: {taninan}";
                    });
                }
                else bmp.Dispose();

                await Task.Delay(30, CancellationToken.None);  // ~30 FPS
            }
        }

        // ════════════════════════════════════════════════════════════
        //  RESİM YÜKLEME
        // ════════════════════════════════════════════════════════════
        private void ResimYukle()
        {
            if (!_algilayici.Hazir) { Hata("Yüz algılama modeli yüklenmedi."); return; }
            KameraDurdur();

            using var dlg = new OpenFileDialog
            {
                Title = "Resim Seç", Filter = "Resim Dosyaları|*.jpg;*.jpeg;*.png;*.bmp|Tümü|*.*"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                using var img = Cv2.ImRead(dlg.FileName);
                if (img.Empty()) { Hata("Resim okunamadı."); return; }

                // Çok büyükse küçült
                if (img.Width > 1200)
                {
                    double oran = 1200.0 / img.Width;
                    Cv2.Resize(img, img, new OpenCvSharp.Size(1200, (int)(img.Height * oran)));
                }

                var yuzRenk = new Scalar(99, 102, 241);
                var gozRenk = new Scalar(153, 211, 52);
                var bilinmeyenRenk = new Scalar(113, 113, 248);

                var yuzler = _algilayici.YuzBul(img);
                int taninan = 0;
                foreach (var y in yuzler)
                {
                    string etiket = "Yuz";
                    double guven = 0;
                    Scalar renk = yuzRenk;

                    if (_taniyici.Egitildi)
                    {
                        using var hazir = YuzAlgilayici.YuzHazirla(img, y);
                        (etiket, guven) = _taniyici.Tani(hazir);
                        renk = etiket == "Bilinmiyor" ? bilinmeyenRenk : yuzRenk;
                        if (etiket != "Bilinmiyor") taninan++;
                    }

                    Cv2.Rectangle(img, y, renk, 2);
                    Cv2.PutText(img, _taniyici.Egitildi ? $"{etiket} ({guven:0.0})" : "Yuz",
                        new OpenCvSharp.Point(y.X, y.Y - 8), HersheyFonts.HersheySimplex, 0.7, renk, 2);

                    using var yuzBolgesi = new Mat(img, y);
                    var gozler = _algilayici.GozBul(yuzBolgesi);
                    foreach (var g in gozler)
                    {
                        var merkez = new OpenCvSharp.Point(y.X + g.X + g.Width / 2, y.Y + g.Y + g.Height / 2);
                        Cv2.Circle(img, merkez, g.Width / 3, gozRenk, 2);
                    }
                }

                _sonKare?.Dispose();
                _sonKare = img.Clone();

                var bmp = BitmapConverter.ToBitmap(img);
                var eski = _goruntu.Image; _goruntu.Image = bmp; eski?.Dispose();
                _bilgiLbl.Text = $"Yüz: {yuzler.Length}  |  Tanınan: {taninan}";
                _durumLbl.Text = $"Resim yüklendi — {yuzler.Length} yüz bulundu";
                _durumLbl.ForeColor = yuzler.Length > 0 ? Yesil : Sari;
            }
            catch (Exception ex) { Hata($"Resim yükleme hatası: {ex.Message}"); }
        }

        // ════════════════════════════════════════════════════════════
        //  YÜZ KAYDETME & EĞİTME
        // ════════════════════════════════════════════════════════════
        private void YuzKaydet()
        {
            string ad = _isimTxt.Text.Trim();
            if (ad.Length == 0) { Hata("Lütfen kişi adı girin."); _isimTxt.Focus(); return; }
            if (_sonKare == null) { Hata("Önce kamera açın veya resim yükleyin."); return; }

            var yuzler = _algilayici.YuzBul(_sonKare);
            if (yuzler.Length == 0) { Hata("Görüntüde yüz bulunamadı. Yüzünüzü kameraya doğru tutun."); return; }

            int id = _taniyici.KisiEkle(ad);
            int eklenen = 0;
            foreach (var y in yuzler)
            {
                using var hazir = YuzAlgilayici.YuzHazirla(_sonKare, y);
                _taniyici.OrnekEkle(id, hazir);
                eklenen++;
            }

            KisiListesiGuncelle();
            _durumLbl.Text = $"'{ad}' için {eklenen} yüz kaydedildi (toplam {_taniyici.OrnekSayisi} örnek)";
            _durumLbl.ForeColor = Yesil;
        }

        private void ModeliEgit()
        {
            try
            {
                _taniyici.Egit();
                _taniyici.Kaydet(ModelKlasoru);
                _durumLbl.Text = $"Model eğitildi! {_taniyici.KisiSayisi} kişi, {_taniyici.OrnekSayisi} örnek";
                _durumLbl.ForeColor = Yesil;
                MessageBox.Show($"Model başarıyla eğitildi.\n\n{_taniyici.KisiSayisi} kişi, {_taniyici.OrnekSayisi} yüz örneği.\nModel kaydedildi: {ModelKlasoru}",
                    "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Hata(ex.Message); }
        }

        private void KisiListesiGuncelle()
        {
            _kisiListesi.Items.Clear();
            foreach (var k in _taniyici.Kisiler) _kisiListesi.Items.Add($"👤 {k}");
            _cevrimiciBaslik.Text = $"KAYITLI KİŞİLER — {_taniyici.KisiSayisi}";
        }

        static void Hata(string m) => MessageBox.Show(m, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
