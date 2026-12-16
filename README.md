<div align="center">

<img src="logo.png" alt="Dizgin Logo" width="96" />

# Dizgin

**Windows 10 / 11 için sade, güvenli ve tamamen yerel İşlemci Turbo Boost yönetim aracı.**

*[Eren Teknoloji](https://linktr.ee/erennkun) tarafından geliştirilmiştir.*

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-1c1c1e?style=flat-square&logo=windows&logoColor=2dd4bf)
![Altyapı](https://img.shields.io/badge/Altyapı-.NET%20Framework%204%20(WPF)-1c1c1e?style=flat-square)
![Motor](https://img.shields.io/badge/Motor-powercfg.exe-1c1c1e?style=flat-square)
![Sürücü](https://img.shields.io/badge/Kernel%20Sürücüsü-Yok-2dd4bf?style=flat-square)
[![Linktree](https://img.shields.io/badge/Linktree-erennkun-43E55E?style=flat-square&logo=linktree&logoColor=white)](https://linktr.ee/erennkun)

</div>

---

## Nedir ve Neden Kullanılır?

Dizüstü ve masaüstü sistemlerde işlemci sıcaklığını düşürmek için kullanılan eski **En Yüksek İşlemci Durumu = %99** yöntemi işlemciyi temel frekansın da altına sabitleyebilir. **Dizgin**, bunun yerine doğrudan Windows'un kendi **İşlemci performansını artırma modu** (*Processor Performance Boost Mode*) ayarını tek tıkla yönetmenizi sağlar.

### Başlıca Faydaları
- **Örnek Sıcaklık Kazancı:** Ağır işlemci yükü ve FPS oyunlarında Turbo Boost sürekli tavan frekansa çıktığında işlemci sıcaklığı **~80–85°C** seviyelerine ulaşabilir. Boost'u **`Devre Dışı`** konumuna almak (donanım ve soğutma yapısına bağlı olarak) sıcaklığı **~57°C** bandına kadar düşürüp fan gürültüsünü ciddi ölçüde azaltmaya yardımcı olur.
- **Termal ve Hall Sensörü Koruması:** Özellikle dizüstü bilgisayarlarda yüksek kasa içi ısı kaynaklı **Hall sensörü** tetiklenmesi (ekranın kapanması / uyku moduna geçmesi) veya termal kısma (*thermal throttling*) gibi sorunların azaltılmasına yardımcı olur.
- **İhtiyaca Göre Esnek Geçiş:** Oyunlarda serinlik (`Devre Dışı`), günlük tarayıcı/ofis işlerinde dengeli tepki (`Verimli Etkin`), render ve derleme gibi yoğun işlerde ise tam güç (`Agresif`) arasında saniyeler içinde geçiş yapabilirsiniz.
- **Üçüncü Parti Sürücü Yok:** Çekirdek (kernel) sürücüsü yüklemez; voltaj (undervolt) veya saat hızı aşırtma (overclock) müdahalesi yapmaz. Tüm işlemleri Windows'un resmi `powercfg.exe` altyapısıyla uygular ve her işlemden sonra gerçek değeri yeniden okuyarak doğrular.

---

## Ekran Görüntüleri

<table>
  <tr>
    <td align="center" width="50%">
      <strong>Kontrol Sekmesi</strong><br/>
      <sub>Canlı CPU telemetrisi, hızlı profiller ve 7 Boost modu</sub><br/><br/>
      <img src="assets/kontrol.png" alt="Dizgin Kontrol Ekranı" width="420" />
    </td>
    <td align="center" width="50%">
      <strong>Ayarlar ve Kurulum</strong><br/>
      <sub>Sistem ayarları, UAC'siz başlangıç ve görünürlük kontrolleri</sub><br/><br/>
      <img src="assets/ayarlar.png" alt="Dizgin Ayarlar Ekranı" width="420" />
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <strong>Mod Bilgi Kutucukları (<code>?</code>)</strong><br/>
      <sub>Her mod için teknik özet, ısı/hız notu ve kullanım senaryosu</sub><br/><br/>
      <img src="assets/bilgi-kutusu.png" alt="Dizgin Mod Bilgi Kutusu" width="460" />
    </td>
    <td align="center" width="50%">
      <strong>Sistem Tepsisi Menüsü</strong><br/>
      <sub>Pencereyi açmadan hızlı profil ve mod geçişi</sub><br/><br/>
      <img src="assets/tepsi-menu.png" alt="Dizgin Sistem Tepsisi Menüsü" width="260" />
    </td>
  </tr>
</table>

---

## Özellikler

### 1. Hızlı Profiller ve 7 Windows Boost Modu
Ana ekranda tek tıkla seçilebilen 3 hazır profil (**Oyun / Serin**, **Günlük**, **Render / Güç**) ve Windows güç alt sistemindeki tüm 7 Boost modu yer alır:

| Mod | Kısa Etiket | Davranış Özeti | Önerilen Kullanım |
| :--- | :--- | :--- | :--- |
| **Devre Dışı** (`0`) | En Serin | Turbo Boost kapalı; temel saat hızının üzerine çıkmaz | Oyunlar, sessiz kullanım, düşük sıcaklık |
| **Verimli Etkin** (`3`) | Günlük | Yalnızca verimli olduğunda Boost açar | Tarayıcı, ofis, günlük masaüstü |
| **Agresif** (`2`) | Tam Güç | Mümkün olan en yüksek Boost frekansını hedefler | CPU render, video dışa aktarma, kod derleme |
| **Etkin** (`1`) | Kademeli | Koşullar elverdiğinde kademeli Boost uygular | Dengeli performans isteyen genel işler |
| **Verimli Israrlı** (`4`) | Sık Boost | Verimli olduğu sürece yüksek Boost seçer | Tepki süresi kritik yoğun masaüstü işleri |
| **Garanti Edilene Karşı Agresif** (`5`) | Sunucu | Garanti edilen temel frekans üstünde tavan hedefler | İş istasyonu / sunucu güç profilleri |
| **Garanti Edilene Karşı Verimli Agresif** (`6`) | Özel | Verimlilik koşuluyla garanti edilen frekans üstü Boost | Özel / kurumsal güç planları |

### 2. Priz ve Pil İçin Ayrı veya Birlikte Yönetim
- **Priz & Pil Birlikte** seçiliyse değişiklikler hem priz (AC) hem pil (DC) profiline aynı anda uygulanır.
- İşareti kaldırdığınızda yalnızca **Priz** veya yalnızca **Pil** için ayrı Boost modu belirleyebilirsiniz.

### 3. Canlı Telemetri, Tepsi Simgesi ve Akıllı Başlangıç
- **Canlı İzleme:** `GetSystemTimes` ve `CallNtPowerInformation` (uyumlu sistemlerde performans sayacı ile) canlı CPU kullanım yüzdesi ve anlık frekans (`GHz`) gösterilir.
- **Sistem Tepsisi:** Tepsi simgesi üzerindeki durum noktası aktif Boost modunun rengine göre değişir; sol tık pencereyi açar/gizler, sağ tık hızlı profil/mod menüsünü açar.
- **UAC'siz Otomatik Başlangıç:** Tek seferlik Görev Zamanlayıcı kaydı (`Dizgin_AutoStart`) kurulduğunda hem Windows açılışında hem de masaüstü kısayolundan / `Dizgin.exe`'den elle başlatıldığında UAC onayı sormadan yönetici yetkisiyle çalışır.

---

## İndirme ve Kurulum Seçenekleri

Hazır derlenmiş sürümler [**Releases**](https://github.com/ErenKun/Dizgin/releases) sayfasında iki seçenek halinde sunulur:

### Seçenek 1: Setup (Kurulumlu) — `Dizgin-v1.0.0-Setup.exe` *(Önerilen)*
Standart kullanıcılar ve kalıcı kurulum isteyenler için:
1. [Releases](https://github.com/ErenKun/Dizgin/releases) sayfasından `Dizgin-v1.0.0-Setup.exe` dosyasını indirin ve çalıştırın.
2. Uygulamayı `Program Files\Dizgin` altına kurar; isteğe bağlı olarak **Masaüstü kısayolu** ve **Windows açılışında UAC'siz sistem tepsisi başlangıcı** seçeneklerini otomatik ayarlar.
3. Kaldırmak istediğinizde Windows **Ayarlar > Uygulamalar** (*Program Ekle/Kaldır*) üzerinden kaldırdığınızda zamanlanmış görev ve kısayollar da temizlenir.

### Seçenek 2: Portable (Kurulumsuz) — `Dizgin-v1.0.0-Portable.zip`
Taşınabilir, tek dosya kullanım isteyenler için:
1. [Releases](https://github.com/ErenKun/Dizgin/releases) sayfasından `Dizgin-v1.0.0-Portable.zip` arşivini indirin ve silmeyeceğiniz kalıcı bir klasöre çıkarın.
2. `Dizgin.exe` dosyasını çalıştırın.
3. İsterseniz uygulama içindeki **Ayarlar** sekmesinden:
   - **En Yüksek İşlemci Durumu**'nu `%100` yapabilir,
   - **Denetim Masası Görünürlüğü**'nü açabilir (`Attributes = 2`),
   - **UAC'siz Otomatik Başlangıç** görevini tek tıkla kurabilir veya kaldırabilirsiniz.
   - Alternatif olarak klasör içindeki `kurulum_yonetici.bat` ile kurup `kaldir.bat` ile kaldırabilirsiniz.

> **Windows 11 Sistem Tepsisi İpucu:**  
> Simgeyi her zaman sağ alt köşede görünür tutmak için **Ayarlar > Kişiselleştirme > Görev Çubuğu > Diğer sistem tepsisi simgeleri** menüsünden **Dizgin** anahtarını **Açık** konuma getirin.

> **Windows SmartScreen Uyarısı Hakkında:**  
> Uygulama bireysel geliştirici projesi olduğu için dijital kod imzası (*EV Code Signing*) içermez. İlk çalıştırmada Windows SmartScreen *"Windows bilgisayarınızı korudu"* uyarısı gösterirse **Ek bilgi > Yine de çalıştır** adımını kullanabilir veya kaynak koddan kendiniz derleyebilirsiniz.

---

## Dosya Doğrulama (SHA-256)

İndirdiğiniz dosyaların gerçekten bu resmi GitHub deposundan geldiğini ve değiştirilmediğini doğrulamak için PowerShell veya Komut İstemi üzerinden SHA-256 özetini kontrol edebilirsiniz:

```powershell
Get-FileHash .\Dizgin-v1.0.0-Setup.exe -Algorithm SHA256
Get-FileHash .\Dizgin-v1.0.0-Portable.zip -Algorithm SHA256
```

Çıkan değeri [Releases](https://github.com/ErenKun/Dizgin/releases) sayfasında paylaşılan **`SHA256SUMS.txt`** (ve sürüm notlarındaki SHA-256 değerleri) ile karşılaştırın.

---

## Kaynak Koddan Derleme

Ek bir IDE veya harici paket gerekmez; Windows ile birlikte gelen **.NET Framework 4.x (`csc.exe`)** yeterlidir:

```bat
build.bat
```

Derleme sonrası temel işlev ve arayüz doğrulamasını çalıştırmak için:

```bat
Dizgin.exe --verify
```

*(Setup kurulum paketini yeniden üretmek için [Inno Setup 6](https://jrsoftware.org/isinfo.php) ile `installer/Dizgin.iss` dosyası kullanılabilir.)*

---

## Dosya Yapısı

```text
├── build.bat                   # csc.exe ile tek tıkla derleme betiği
├── kurulum_yonetici.bat        # UAC'siz başlangıç görevi ve masaüstü kısayolu kurulumu
├── kaldir.bat                  # Zamanlanmış görevi ve masaüstü kısayolunu kaldırır
├── logo.png / dizgin.ico       # Uygulama logosu ve çok boyutlu Windows simgesi
├── assets/                     # Uygulama içi gerçek ekran görüntüleri
├── installer/
│   └── Dizgin.iss              # Inno Setup 6 kurulum paketleyici betiği
└── src/
    ├── Program.cs              # Tek örnek (Mutex), Named Pipe IPC ve UAC'siz görev başlatıcı
    ├── MainWindow.cs           # WPF arayüzü, canlı durum, bilgi kutusu ve sistem tepsisi
    ├── Models.cs               # Boost modları, hızlı profiller ve güç durumu modelleri
    ├── PowerService.cs         # powercfg.exe sarmalayıcısı ve kayıt defteri görünürlüğü
    ├── TelemetryService.cs     # CPU kullanımı ve saat hızı ölçümü
    ├── TaskSchedulerService.cs # Görev Zamanlayıcı (Dizgin_AutoStart) ve kısayol yönetimi
    ├── IconFactory.cs          # Dinamik durum noktalı sistem tepsisi simge üreticisi
    ├── Theme.cs                # Windows 11 DWM koyu başlık çubuğu ve renk paleti
    ├── AssemblyInfo.cs         # Sürüm ve geliştirici bilgileri
    └── app.manifest            # PerMonitorV2 DPI ve asInvoker manifesti
```

---

## Telif Hakkı ve Sorumluluk Reddi

- **Telif Hakkı:** `Copyright © 2026 Eren Teknoloji` — **Tüm Hakları Saklıdır.**  
  Kaynak kod inceleme ve kişisel kullanım amacıyla paylaşılmaktadır. Geliştiricinin açık izni olmaksızın yeniden dağıtımı, kopyalanması veya ticari amaçla satılması yasaktır.
- **Sorumluluk Reddi:** Bu yazılım **"olduğu gibi" (AS-IS)** sunulmaktadır ve herhangi bir garanti verilmez. Güç planı ve işlemci ayarlarında yapılan değişikliklerin sorumluluğu kullanıcıya aittir. Resmi sürümler yalnızca [**github.com/ErenKun/Dizgin**](https://github.com/ErenKun/Dizgin) üzerinden yayınlanır; üçüncü taraf kaynaklardan edinilen veya değiştirilmiş sürümlerden geliştirici sorumlu değildir.

---

## Geliştirici

**Eren Teknoloji** — [linktr.ee/erennkun](https://linktr.ee/erennkun)
