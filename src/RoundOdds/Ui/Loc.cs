using System.Globalization;
using RoundOdds.Gsi;

namespace RoundOdds.Ui;

/// <summary>
/// Window text in Turkish or English. Chosen once at start-up by <see cref="Init"/>:
/// ROUNDODDS_LANG (tr|en) → the language picked in the window → Windows' language or regional format.
/// </summary>
public static class Loc
{
    public static bool Tr { get; private set; }
    public static CultureInfo Culture => Tr ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.InvariantCulture;

    public static void Init(string savedChoice)
    {
        string? env = Environment.GetEnvironmentVariable("ROUNDODDS_LANG");
        Tr = env is "tr" or "en" ? env == "tr"
           : savedChoice is "tr" or "en" ? savedChoice == "tr"
           : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ||
             CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "tr";
    }

    private static string T(string tr, string en) => Tr ? tr : en;

    public static string Percent(double p) => Tr ? $"%{p * 100:F0}" : $"{p * 100:F0}%";

    // header
    public static string Subtitle => T("CS2 raunt kazanma olasılığı, canlı", "Live CS2 round win probability");
    public static string OtherLanguage => Tr ? "English" : "Türkçe";
    public static string OtherLanguageCode => Tr ? "en" : "tr";

    // live card
    public static string Status(RoundStatus s) => s switch
    {
        RoundStatus.Waiting => T("CS2'den veri bekleniyor", "Waiting for CS2"),
        RoundStatus.NotInMatch => T("Maçta değil", "Not in a match"),
        RoundStatus.NoObserverData => T("İzleyici verisi yok: maçı izleyici olarak aç", "No spectator data: watch the match as a spectator"),
        RoundStatus.BuyTime => T("Satın alma süresi", "Buy time"),
        RoundStatus.Live => T("Canlı tahmin", "Live prediction"),
        RoundStatus.RoundOver => T("Raunt bitti", "Round over"),
        _ => s.ToString(),
    };
    public static string BombPlanted => T("bomba kuruldu", "bomb planted");
    public static string Won(string team) => T($"{team} kazandı", $"{team} won");
    public static string LastCall(double pT) => T($"son tahmin T {Percent(pT)}", $"last call T {Percent(pT)}");
    public static string MapUnknown(string map) => T($"{map} eğitim verisinde yok, tahmin daha kaba",
                                                     $"{map} is not in the training data, rougher prediction");

    // CS2 card
    public static string StepCs2 => T("1  CS2 bağlantısı", "1  Connect CS2");
    public static string Connect => T("CS2'ye bağla", "Connect to CS2");
    public static string Reconnect => T("Yeniden yaz", "Write again");
    public static string Remove => T("Kaldır", "Remove");
    public static string Installed(int n) => T($"Bağlandı ({n} CS2 kurulumu). CS2 açıksa yeniden başlat.",
                                               $"Connected ({n} CS2 install{(n > 1 ? "s" : "")}). Restart CS2 if it is running.");
    public static string NotInstalled => T("Henüz bağlı değil.", "Not connected yet.");
    public static string NoCs2 => T("CS2 kurulumu bulunamadı (Steam kütüphaneleri tarandı).",
                                    "No CS2 install found (Steam libraries searched).");
    public static string Removed => T("Bağlantı dosyası silindi.", "Config file removed.");
    public static string WriteFailed(string why) => T($"Yazılamadı: {why}", $"Could not write: {why}");
    public static string SpectatorHint => T(
        "Tahmin için maçı izleyici olarak aç: GOTV, demo ya da turnuva izleme. Oynarken CS2 rakip bilgisini göndermez.",
        "Predictions need spectator data: watch via GOTV, a demo or a tournament stream. While you play, CS2 sends no enemy data.");

    // OBS card
    public static string StepObs => T("2  OBS'e ekle", "2  Add to OBS");
    public static string ObsHint => T("OBS → Kaynak ekle → Tarayıcı → bu adresi yapıştır. Genişlik 600, yükseklik 90.",
                                      "OBS → Add source → Browser → paste this URL. Width 600, height 90.");
    public static string Copy => T("Kopyala", "Copy");
    public static string Copied => T("Kopyalandı", "Copied");
    public static string Preview => T("Önizle", "Preview");
    public static string Compact => T("Küçük boy", "Compact");
    public static string HideBuy => T("Satın almada gizle", "Hide during buy time");
    public static string OverlayLang => T("Overlay dili", "Overlay language");
    public static string Auto => T("Oto", "Auto");
    public static string OverlayThemeLabel => T("Tema", "Theme");
    public static string OverlayThemeTip => T("Overlay renkleri. OBS'teki Özel CSS her temanın üstüne yazar.",
                                              "Overlay colours. Custom CSS in OBS still overrides any theme.");
    public static string OverlayThemeName(string code) => code switch
    {
        "dark" => T("Koyu", "Dark"),
        "neon" => T("Neon", "Neon"),
        "team" => T("Takım renkleri", "Team colours"),
        "light" => T("Açık renk", "Light"),
        _ => T("Varsayılan", "Default"),
    };

    // footer, tray, errors
    public static string Demo => T("Demo oynat", "Play demo");
    public static string StopDemo => T("Demoyu durdur", "Stop demo");
    public static string DemoHint => T("Veri setindeki 3 gerçek raunt, CS2 olmadan.", "3 real rounds from the dataset, no CS2 needed.");
    public static string ModelInfo(double accuracy) => T(
        $"Model: Logistic Regresyon, test doğruluğu %{(accuracy * 100).ToString("F1", Culture)}",
        $"Model: logistic regression, test accuracy {accuracy * 100:F1}%");
    public static string Show => T("Göster", "Show");
    public static string Exit => T("Çıkış", "Exit");
    public static string StillRunning => T("Arka planda çalışıyor. Kapatmak için sağ tık → Çıkış.",
                                           "Still running in the background. Right-click → Exit to quit.");
    public static string AlreadyRunning => T("RoundOdds zaten açık (sağ alttaki simge).", "RoundOdds is already running (tray icon).");
    public static string PortBusy(int p) => T($"{p} portu başka bir program tarafından kullanılıyor.",
                                              $"Port {p} is used by another program.");
    public static string Unexpected(string m) => T($"Beklenmeyen hata: {m}", $"Unexpected error: {m}");
}
