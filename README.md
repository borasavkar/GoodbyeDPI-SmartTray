<p align="center">
  <img src="ico/icon.png" width="112" height="112" alt="GoodbyeDPI SmartTray Icon" />
</p>

<h1 align="center">GoodbyeDPI SmartTray</h1>

<p align="center">
  <b>GoodbyeDPI-Turkey için konsol penceresiz Windows sistem tepsisi yöneticisi ve otomatik WinDivert/DNS temizlik (SmartClean) aracı.</b><br/>
  <i>A lightweight Windows system tray manager and automatic WinDivert/DNS cleanup utility for GoodbyeDPI-Turkey.</i>
</p>

---

## 🇹🇷 Özellikler

- **Sistem Tepsisi (System Tray) Kontrolü:** Görev çubuğunda açık CMD penceresi tutmaz; saatin yanında durum renkli kalkan ikonuyla çalışır:
  - **Mavi Kalkan:** `Normal Mod (-5)` aktif
  - **Kırmızı Kalkan:** `Agresif Mod (-9)` aktif
  - **Gümüş / Duraklatma (`||`) Kalkanı:** Kapalı (`WinDivert` sürücüsü kaldırılmış ve DNS önbelleği temiz; koyu ve açık Windows görev çubuğu temasına göre kontrastı otomatik ayarlar)
- **Çift Tıkla Hızlı Aç / Kapat:** Tepsi ikonuna sol çift tıklayarak son kullandığınız modu anında başlatabilir veya tek çift tıkla `SmartClean` yapıp durdurabilirsiniz.
- **Onay Penceresiz (Görev Zamanlayıcı) Başlatma:** İlk çalıştırmada bir kez Yönetici izni onaylandığında Windows Görev Zamanlayıcı kaydını otomatik oluşturur; sonraki açılışlarda UAC penceresi çıkmadan doğrudan başlar. Klasör taşınırsa yolu kendiliğinden günceller.
- **Tam Otomatik SmartClean Koruması:** Uygulamadan çıkarken, Windows kapatılırken veya alt süreç beklenmedik şekilde sonlandığında çalışan `goodbyedpi.exe` sürecini kapatır, `WinDivert` / `WinDivert1.4` sürücü kaydını siler ve DNS önbelleğini (`ipconfig /flushdns`) temizler. Windows Job Object koruması sayesinde uygulama aniden kapansa bile arka planda sahipsiz süreç kalmaz.
- **Özelleştirilebilir Parametreler:** `settings.json` üzerinden `NormalArgs` ve `AggressiveArgs` parametreleri, açılış davranışı ve Windows başlangıcında çalışma ayarı kolayca düzenlenebilir.

### İndirme ve Çalıştırma

1. [**Releases**](https://github.com/borasavkar/GoodbyeDPI-SmartTray/releases/latest) sayfasından en son taşınabilir `.zip` paketini indirip klasöre çıkarın ve `GoodbyeDPI-SmartTray.exe` dosyasını çalıştırın (kurulum gerektirmez, Windows 10/11 + .NET 8 Desktop Runtime).
2. Kaynak koddan derlemek için (`x86_64/` klasörüne [GoodbyeDPI-Turkey](https://github.com/cagritaskn/GoodbyeDPI-Turkey/releases) dosyalarını ekledikten sonra):
   ```powershell
   src\derle.cmd
   ```

---

## 🇬🇧 Features

- **Clean System Tray Experience:** Replaces persistent console windows with a native Windows 11 dark-themed tray menu and state-aware shield icons (Blue for Normal `-5`, Red for Aggressive `-9`, Gray when stopped and clean).
- **Double-Click Toggle:** Left double-click the tray icon to start your last used profile or stop and run full `SmartClean` in one step.
- **Prompt-Free Launch via Task Scheduler:** Registers an interactive Windows Scheduled Task on first admin run so subsequent launches open without repeated UAC prompts, automatically healing the task path if you move the portable folder.
- **Automatic SmartClean & Job Object Protection:** Ensures `goodbyedpi.exe` is stopped, `WinDivert` / `WinDivert1.4` driver services are removed, and the Windows DNS cache is flushed on stop, app exit, Windows shutdown, or unexpected child termination.
- **Editable Profiles:** Customize `NormalArgs`, `AggressiveArgs`, and startup behavior directly via `settings.json` or the tray **Settings** menu.

---

## Üçüncü Taraf Bileşenler / Third-Party Credits

Taşınabilir sürüm paketi aşağıdaki açık kaynak projelerin derlemelerini ve `licenses/` klasöründeki orijinal lisans metinlerini içerir:

- [GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI) & [GoodbyeDPI-Turkey](https://github.com/cagritaskn/GoodbyeDPI-Turkey) (Apache-2.0)
- [WinDivert](https://reqrypt.org/windivert.html) (LGPL-3.0 / GPL-2.0)

## Lisans / License

Kaynak kodu (`src/`): [MIT](LICENSE) © Bora Şavkar
