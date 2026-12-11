namespace RdpYoneticisi.Services;

public static class DisconnectReasonTranslator
{
    public static string Translate(int reason, int extendedReason) => extendedReason switch
    {
        0 when reason == 1 => "Oturum kullanıcı tarafından kapatıldı.",
        1 => "Sunucu tarafından bağlantı kesildi.",
        2 => "Sunucu oturumu sonlandırdı.",
        3 => "Sunucu boşta kalma süresi nedeniyle oturumu kapattı.",
        5 => "Başka bir kullanıcı aynı hesabı kullanarak bağlandı.",
        2308 => "Sunucu adı bulunamadı. Adres ve DNS ayarını kontrol edin.",
        260 => "Sunucuya ulaşılamadı. IP, port ve güvenlik duvarını kontrol edin.",
        264 => "Bağlantı zaman aşımına uğradı.",
        516 => "Uzak bilgisayar bağlantıyı reddetti.",
        2055 => "Kullanıcı adı veya parola kabul edilmedi.",
        _ => $"RDP bağlantısı kesildi (kod: {reason}, ayrıntı: {extendedReason})."
    };
}
