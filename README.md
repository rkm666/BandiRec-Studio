# BandiRec Studio PRO (v1.2)

Harici kütüphane ve Visual Studio gerektirmeyen, saf **C# (.NET Framework 4)** ile geliştirilmiş hafif ve donanım hızlandırmalı Windows ekran kaydedici.

Üzerine ekleme yapmak veya kendi ihtiyaçlarına göre özelleştirmek isteyen geliştiriciler için açık kaynak olarak paylaşılmıştır.

## Öne Çıkan Özellikler

- **GPU (DXGI) Ekran Yakalama:** Yüksek performanslı DirectX tabanlı yakalama (`DxgiCapture.cs`) + GDI yedek desteği.
- **Donanım Hızlandırmalı H.264 MP4 Kayıt:** Windows Media Foundation ile doğrudan MP4 çıktı (`Mp4HardwareWriter.cs`).
- **3 Farklı Yakalama Modu:** Tam ekran (çoklu monitör destekli), bölge seçimi (Region) ve belirli pencere yakalama.
- **Çift Ses Motoru:** Masaüstü (sistem) sesi ve mikrofon sesini ayrı ses seviyesi kontrolleriyle eşzamanlı kaydetme.
- **Webcam Overlay:** Köşe seçilebilir canlı kamera katmanı (`Webcam.cs`).
- **Stüdyo Araçları (`StudioOverlays.cs`):**
  - **Dinamik Zoom (`F8`):** Loom / Camtasia tarzı yumuşak yakınlaştırma ve takip.
  - **KeyCast (`F7`):** Ekranda canlı tuş basımı gösterimi.
  - **Ekran Üzerine Çizim (`F9`):** Kayıt sırasında canlı çizim katmanı.
  - **İmleç Vurgulama & Tıklama Efektleri:** Sağ/sol tıklama dalga efektleri.
  - **Yüzen Kontrol Paneli (Floating HUD)** ve geri sayım.
  - **Filigran (Watermark)** ve kendini kayıttan gizleme (`WDA_EXCLUDEFROMCAPTURE`).
- **Sistem Tepsisi & Otomatik Durdurma:** Arka planda çalışma ve süre bazlı otomatik durdurma.
- **Koyu / Açık Tema** ve kalıcı ayarlar.

## Varsayılan Kısayollar

| Kısayol | İşlev |
| --- | --- |
| `F12` | Kayıt Başlat / Durdur |
| `F10` | Kaydı Duraklat / Devam Ettir |
| `F11` | Ekran Görüntüsü Al |
| `F9` | Ekran Üzerine Çizim |
| `F8` | Dinamik Zoom |
| `F7` | KeyCast (Canlı Tuş Gösterimi) |

## Derleme ve Çalıştırma

Herhangi bir IDE (Visual Studio vb.) veya NuGet paketi gerekmez; Windows üzerinde hazır bulunan `.NET Framework 4` derleyicisi (`csc.exe`) ile tek tıkla derlenir:

- **Derle ve Çalıştır:** `Derle_ve_Calistir.bat` dosyasını çalıştırın (`BandiRec.exe` oluşturur ve başlatır).
- **Tek Dosya Kurulum Oluştur:** `Setup_Olustur.bat` dosyasını çalıştırın (`BandiRec_Setup.exe` oluşturur).

## Proje Yapısı

- `MainForm.cs` / `MainForm.UI.cs` — Ana arayüz, ayarlar, kısayollar ve kayıt akışı
- `RecorderEngine.cs` — Yakalama motoru, çift ses motoru ve Win32 API sarmalayıcıları
- `DxgiCapture.cs` — DXGI GPU tabanlı ekran yakalama
- `Mp4HardwareWriter.cs` — Donanım hızlandırmalı H.264 MP4 yazıcı
- `StudioOverlays.cs` — Çizim, KeyCast, yüzen HUD ve bölge seçimi katmanları
- `Webcam.cs` — VFW tabanlı webcam yakalama
- `UiKit.cs` / `ProControls.cs` / `ShellThumbs.cs` — Özel tema, kontroller ve küçük resim araçları
- `InstallerApp.cs` — Tek dosyalık kurulum uygulaması
- `AppLog.cs` — Günlükleme (log) yardımcısı
