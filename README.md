# RDP Yöneticisi

Windows 10/11 için modern, çok sekmeli ve uygulama içine gömülü Uzak Masaüstü yöneticisi. Harici `mstsc.exe` açmaz; Microsoft RDP ActiveX (`MsTscAx`) kullanır.

## Özellikler

- DPAPI ile korunan parolalar, `%AppData%\RdpYoneticisi\connections.json` ve otomatik `.bak`
- Grup ağacı, anlık arama, gruba sürükleme, kopyalama/düzenleme/silme
- Çoklu RDP sekmesi, sekme sıralama, dinamik çözünürlük, NLA/CredSSP ve RD Gateway
- Pano, sürücü, yazıcı ve ses yönlendirme seçenekleri
- Ping durumu, Türkçe kopma mesajları ve yeniden bağlanma
- JSON ve `.rdp` içe aktarma; şifreli veya şifresiz JSON dışa aktarma
- Varsayılan açık tema, kaydedilen açık/koyu tema tercihi, Ctrl+B panel, F11 tam ekran, sistem tepsisi
- “Güncellemeleri kontrol et” düğmesi yeni sürümün kurulum dosyasını indirir, GitHub SHA-256 özetiyle doğrular ve onay sonrasında kurulum sihirbazını açar.

## Proje yapısı

```text
MS-RDP/
├─ src/RdpYoneticisi/
│  ├─ Models/
│  ├─ Services/
│  ├─ UI/
│  ├─ App.xaml
│  └─ RdpYoneticisi.csproj
├─ scripts/Generate-RdpInterop.ps1
├─ scripts/Publish.ps1
├─ installer/RdpYoneticisi.iss
├─ .github/workflows/release.yml
└─ ARCHITECTURE.md
```

## Gereksinimler

- Windows 10/11 x64
- .NET 8 SDK
- Visual Studio 2022 Build Tools: `.NET masaüstü geliştirme` ve Windows 10/11 SDK
- Kurulum üretmek için Inno Setup 6

## ActiveX referansını üretme

PowerShell'de depo kökünden:

```powershell
.\scripts\Generate-RdpInterop.ps1
```

Betik `%WINDIR%\System32\mstscax.dll` üzerinden `TlbImp.exe` ile `MSTSCLib.dll`, `AxImp.exe` ile `AxMSTSCLib.dll` üretir ve `src\RdpYoneticisi\Interop` altına koyar. Bu klasör makineye özgü üretilen derleme çıktısıdır, Git'e eklenmez.

Visual Studio arayüzüyle alternatif: Toolbox > Choose Items > COM Components > “Microsoft RDP Client Control” seçin; ardından projede COM References altında `Microsoft Terminal Services Client ActiveX Control` referansının `AxInterop` ve `Interop` çıktıları oluşur. .NET 8 tasarımcısı COM referansını üretmezse Developer PowerShell'de yukarıdaki betiği çalıştırın. `AxImp/TlbImp bulunamadı` hatasında Visual Studio Installer'dan .NET masaüstü geliştirme ve Windows SDK bileşenlerini ekleyin.

## Derleme ve çalıştırma

```powershell
.\scripts\Generate-RdpInterop.ps1
dotnet restore
dotnet build .\src\RdpYoneticisi\RdpYoneticisi.csproj -c Release
dotnet run --project .\src\RdpYoneticisi\RdpYoneticisi.csproj
```

## Self-contained tek exe

```powershell
.\scripts\Publish.ps1
```

Çıktı: `artifacts\publish\RdpYoneticisi.exe`.

## Setup.exe

Önce yayın alın, sonra:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" .\installer\RdpYoneticisi.iss
```

Çıktı: `artifacts\installer\RdpYoneticisi-Setup-1.0.2.exe`. Başlat menüsü, isteğe bağlı masaüstü kısayolu ve kaldırıcı içerir.

## Sürüm yayınlama

`v1.0.0` biçiminde etiket gönderildiğinde GitHub Actions tek exe ve setup üretip GitHub Release'e ekler. Yeni sürüm için `.csproj` ve `.iss` sürümlerini birlikte artırın:

```powershell
git tag v1.0.0
git push origin main --tags
```

## Bilinen sınırlamalar

- ActiveX yalnız Windows/x64 üzerinde çalışır; ARM64 için ayrı yayın ve test gerekir.
- DPAPI parolaları başka Windows hesabında veya başka bilgisayarda çözülemez. Taşıma için şifresiz dışa aktarım önerilir.
- Bazı sunucu ilkeleri sürücü/pano/ses yönlendirmesini engelleyebilir.
- ICMP kapalı bir sunucu RDP erişilebilir olsa da ping göstergesinde kırmızı görünebilir.
- ActiveX'in WPF “airspace” kısıtı nedeniyle gerçek tam ekranda çıkış çubuğunu RDP denetiminin kendi bağlantı çubuğu sağlar; F11 tekrar basılarak çıkılır.
- Kod imzalama sertifikası eklenmedi; arkadaşlara dağıtımda SmartScreen uyarısını azaltmak için Authenticode sertifikası ve imzalı GitHub Actions adımı önerilir.
