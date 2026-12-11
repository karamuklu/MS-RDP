# Kısa mimari plan

RDP Yöneticisi, .NET 8 WPF kabuğu ve WPF içindeki `WindowsFormsHost` üzerinde Microsoft RDP ActiveX denetimi kullanır. WPF; Fluent görünümlü tema, animasyon, DPI ve esnek yerleşim için seçildi. ActiveX ise Microsoft'un desteklediği WinForms `AxHost` katmanıyla uygulama içindeki sekmeye gömülür; `mstsc.exe` çalıştırılmaz.

- `Models`: bağlantı profili ve uygulama ayarları.
- `Services`: DPAPI, atomik/yedekli JSON, ping, RDP içe aktarma, GitHub güncelleme ve oturum yaşam döngüsü.
- `UI`: ana pencere, bağlantı düzenleyici ve her sekmenin ActiveX oturum görünümü.
- `%AppData%\RdpYoneticisi`: `connections.json`, `.bak`, `settings.json` ve hata günlükleri.
- GitHub Releases: uygulamadaki güncelleme düğmesinin tek doğruluk kaynağı.

Bağlantı kaydı önce geçici dosyaya yazılır, mevcut dosya `.bak` yapılır ve atomik olarak değiştirilir. JSON okunamazsa yedek denenir. Parola yalnız geçerli Windows kullanıcısının açabileceği DPAPI `CurrentUser` kapsamıyla korunur.
