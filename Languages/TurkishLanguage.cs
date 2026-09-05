namespace KerkenezNews.Languages
{
    public class TurkishLanguage : BaseLanguage
    {
        public override string Code => "tr";
        public override string Name => "Türkçe";

        public TurkishLanguage()
        {
            // App
            Strings[StringKeys.AppTitle] = "Kerkenez Haber";
            Strings[StringKeys.AppDescription] = "İsteğe bağlı yapay zekâ özetlemeli yerel haber akışı okuyucusu";

            // Navigation
            Strings[StringKeys.NavHeadlines] = "Haberler";
            Strings[StringKeys.NavFeeds] = "Kaynaklar";
            Strings[StringKeys.NavSaved] = "Kaydedilenler";
            Strings[StringKeys.NavSettings] = "Ayarlar";
            Strings[StringKeys.NavLiveLogs] = "Canlı Günlük";
            Strings[StringKeys.NavLiveWatcher] = "Canlı İzleyici";
            Strings[StringKeys.NavLiveWatcherActive] = "Canlı Haber İzleyici Aktif (Arka planda otomatik yenileniyor)";
            Strings[StringKeys.NavLiveWatcherOff] = "Canlı Haber İzleyici Kapalı (Açmak için tıklayın)";
            Strings[StringKeys.NavTipExpandSidebar] = "Kenar Çubuğunu Genişlet (Ctrl+B)";
            Strings[StringKeys.NavTipCollapseSidebar] = "Kenar Çubuğunu Daralt (Ctrl+B)";

            // Headlines View
            Strings[StringKeys.HeadRefresh] = "Akışları Yenile";
            Strings[StringKeys.HeadRefreshTip] = "Tüm aktif kaynaklardan son haberleri al (Ctrl+R)";
            Strings[StringKeys.HeadSummarizeAll] = "Tümünü Özetle";
            Strings[StringKeys.HeadSummarizeAllTip] = "Okunmamış haberler için yapay zekâ yönetici özeti oluştur";
            Strings[StringKeys.HeadCopySummary] = "Özeti Kopyala";
            Strings[StringKeys.HeadCopySummaryTip] = "Yapay zekâ yönetici özetini panoya kopyala";
            Strings[StringKeys.HeadExport] = "Dışa Aktar";
            Strings[StringKeys.HeadExportTip] = "Haberi veya özeti dosyaya aktar";
            Strings[StringKeys.HeadOpenBrowser] = "Tarayıcıda Aç";
            Strings[StringKeys.HeadOpenBrowserTip] = "Orijinal haberi varsayılan tarayıcıda aç";
            Strings[StringKeys.HeadBookmark] = "Kaydet";
            Strings[StringKeys.HeadBookmarkTip] = "Bu haberi daha sonra okumak üzere kaydet";
            Strings[StringKeys.HeadMarkAllRead] = "Tümünü Okundu İşaretle";
            Strings[StringKeys.HeadMarkAllReadTip] = "Görüntülenen tüm haberleri okundu olarak işaretle";
            Strings[StringKeys.HeadCategoryAll] = "Tüm Kategoriler";
            Strings[StringKeys.HeadSearchPlaceholder] = "Başlık veya konu ara...";
            Strings[StringKeys.HeadNoArticleSelected] = "Haber seçilmedi";
            Strings[StringKeys.HeadNoArticlesFound] = "Kriterlerinize uyan haber bulunamadı.";
            Strings[StringKeys.HeadArticlesCount] = "{0} haber ({1} okunmamış)";

            // Headlines Columns
            Strings[StringKeys.HeadColPriority] = "⚡";
            Strings[StringKeys.HeadColTitle] = "Başlık";
            Strings[StringKeys.HeadColFeed] = "Kaynak";
            Strings[StringKeys.HeadColDate] = "Tarih";

            // Article Viewer
            Strings[StringKeys.HeadMetaAuthor] = "Yazar:";
            Strings[StringKeys.HeadMetaPublished] = "Yayın Tarihi:";
            Strings[StringKeys.HeadMetaSource] = "Kaynak:";
            Strings[StringKeys.HeadMetaReadTime] = "dk okuma";
            Strings[StringKeys.HeadBtnOpenBrowser] = "Tarayıcıda Aç";
            Strings[StringKeys.HeadBtnBookmark] = "Kaydet";
            Strings[StringKeys.HeadBtnShare] = "Paylaş";
            Strings[StringKeys.HeadLoadFullStory] = "Tam Metin";
            Strings[StringKeys.HeadLoadFullStoryTip] = "Haberin tam metnini web sayfasından çek";

            // AI Summary Card
            Strings[StringKeys.HeadAiSummaryTitle] = "Yapay Zekâ Yönetici Özeti";
            Strings[StringKeys.HeadAiSummaryHint] = "YZ tarafından üretildi";
            Strings[StringKeys.HeadFetchingFullStory] = "[Tam haber metni web kaynağından yükleniyor...]";
            Strings[StringKeys.HeadAiSummaryPlaceholder] = "Bir haber seçerek yapay zekâ özetini görüntüleyin veya oluşturun...";
            Strings[StringKeys.HeadAiSummarizing] = "Yapay zekâ yönetici özeti oluşturuluyor...";
            Strings[StringKeys.HeadAiTakeaways] = "Öne Çıkan Noktalar";
            Strings[StringKeys.HeadAiImpact] = "Bağlam ve Stratejik Etki";
            Strings[StringKeys.HeadAiPriorityHigh] = "Son Dakika / Kritik";
            Strings[StringKeys.HeadAiPriorityNormal] = "Standart Haber";
            Strings[StringKeys.HeadAiPriorityLow] = "İkincil / Bülten";
            Strings[StringKeys.HeadAiBtnRegenerate] = "Yeniden Özetle";
            Strings[StringKeys.HeadAiResummarizeTip] = "Bu haber için yapay zekâ özetini yeniden oluştur";

            // Feeds View
            Strings[StringKeys.FeedsTitle] = "Takip Edilen Haber Kaynakları";
            Strings[StringKeys.FeedsAddBtn] = "+ Kaynak Ekle";
            Strings[StringKeys.FeedsEditBtn] = "Kaynağı Düzenle";
            Strings[StringKeys.FeedsDeleteBtn] = "Kaynağı Sil";
            Strings[StringKeys.FeedsOpmlImport] = "OPML İçe Aktar";
            Strings[StringKeys.FeedsOpmlExport] = "OPML Dışa Aktar";
            Strings[StringKeys.FeedsColName] = "Kaynak Adı";
            Strings[StringKeys.FeedsColUrl] = "Akış Adresi (URL)";
            Strings[StringKeys.FeedsColCategory] = "Kategori";
            Strings[StringKeys.FeedsColArticles] = "Haber Sayısı";
            Strings[StringKeys.FeedsColLastSync] = "Son Eşitleme";
            Strings[StringKeys.FeedsColStatus] = "Durum";
            Strings[StringKeys.FeedsToggleBtn] = "Etkin/Pasif Değiştir";
            Strings[StringKeys.FeedsStatusActive] = "Etkin";
            Strings[StringKeys.FeedsStatusPaused] = "Pasif";
            Strings[StringKeys.FeedsDeleteConfirm] = "'{0}' kaynağını ve önbelleğe alınan haberlerini silmek istediğinizden emin misiniz?";
            Strings[StringKeys.FeedsOpmlSuccess] = "OPML dosyasından {0} kaynak başarıyla içe aktarıldı.";
            Strings[StringKeys.FeedsOpmlExportSuccess] = "{0} kaynak OPML dosyasına aktarıldı.";

            // Add/Edit Feed Dialog
            Strings[StringKeys.FeedDlgAddTitle] = "Yeni Haber Kaynağı Ekle";
            Strings[StringKeys.FeedDlgEditTitle] = "Haber Kaynağını Düzenle";
            Strings[StringKeys.FeedDlgName] = "Kaynak Adı:";
            Strings[StringKeys.FeedDlgUrl] = "Akış URL'si (RSS, Atom, JSON):";
            Strings[StringKeys.FeedDlgCategory] = "Kategori:";
            Strings[StringKeys.FeedDlgSave] = "Kaydet";
            Strings[StringKeys.FeedDlgCancel] = "İptal";
            Strings[StringKeys.FeedDlgTest] = "Kaynağı Sına";
            Strings[StringKeys.FeedDlgTesting] = "Kaynak kontrol ediliyor...";
            Strings[StringKeys.FeedDlgValid] = "Kaynak geçerli ve erişilebilir! ({0} haber bulundu)";
            Strings[StringKeys.FeedDlgInvalid] = "Kaynak doğrulanamadı: {0}";

            // Saved Articles View
            Strings[StringKeys.SavedTitle] = "Kaydedilen Haberler";
            Strings[StringKeys.SavedEmpty] = "Henüz kaydedilmiş haber yok. Çevrimdışı okumak için Haberler bölümünden haberleri kaydedebilirsiniz.";
            Strings[StringKeys.SavedRemove] = "Kaydedilenlerden Çıkar";

            // Logs View
            Strings[StringKeys.LogsTitle] = "Canlı Etkinlik ve Sistem Günlükleri";
            Strings[StringKeys.LogsClear] = "Günlüğü Temizle";
            Strings[StringKeys.LogsCopy] = "Kopyala";

            // Settings View
            Strings[StringKeys.SettingsSecLlm] = "Yapay Zekâ Motoru ve Yerel LLM";
            Strings[StringKeys.SettingsBackend] = "Çıkarım Motoru:";
            Strings[StringKeys.SettingsBackendLlama] = "llama.cpp (Yerel GGUF)";
            Strings[StringKeys.SettingsBackendOllama] = "Ollama (Yerel REST)";
            Strings[StringKeys.SettingsBackendCloud] = "Bulut API'leri (OpenAI / Groq)";
            Strings[StringKeys.SettingsBackendNoAi] = "YZ Kapalı (Klasik Mod)";
            Strings[StringKeys.SettingsWarnTitle] = "llama.cpp Sunucu Yapılandırması";
            Strings[StringKeys.SettingsWarnDesc] = "Yerel GGUF modellerini llama-server ile sıfır bulut aktarımıyla çalıştırır. PATH veya uygulama klasöründe llama-server.exe gerektirir.";
            Strings[StringKeys.SettingsModel] = "Model GGUF Dosya Yolu:";
            Strings[StringKeys.SettingsBrowse] = "Gözat...";
            Strings[StringKeys.SettingsLayers] = "GPU Katman Sayısı (ngl):";
            Strings[StringKeys.SettingsPort] = "Sunucu Portu:";
            Strings[StringKeys.SettingsContextSize] = "Bağlam Boyutu (ctx):";
            Strings[StringKeys.SettingsUrl] = "Sunucu Uç Noktası URL'si:";
            Strings[StringKeys.SettingsAutoStart] = "Özet çıkarırken sunucuyu otomatik başlat";
            Strings[StringKeys.SettingsPreloadOnStartup] = "Uygulama açıldığında modeli VRAM'e önceden yükle";
            Strings[StringKeys.SettingsSkipPreloadIfSummarized] = "└ Tüm haberlerin özeti zaten varsa başlangıçta modeli yükleme";
            Strings[StringKeys.SettingsKeepModelInVram] = "Yüklendikten sonra modeli VRAM'de tut (sonraki özetler anında gelir)";
            Strings[StringKeys.SettingsInstantVram] = "Anlık VRAM Boşaltma: Özet tamamlandığında llama-server'ı kapat";
            Strings[StringKeys.SettingsOllamaInfo] = "Sisteminizde çalışan mevcut bir Ollama sunucusuna bağlanır (varsayılan port 11434).";
            Strings[StringKeys.SettingsOllamaUrl] = "Ollama Sunucu URL'si:";
            Strings[StringKeys.SettingsOllamaModel] = "Model Etiketi / Adı:";
            Strings[StringKeys.SettingsSuggestions] = "Önerilen modeller: llama3.2, mistral, qwen2.5, phi3";
            Strings[StringKeys.SettingsPreset] = "Sağlayıcı Şablonu:";
            Strings[StringKeys.SettingsCloudUrl] = "API Temel URL:";
            Strings[StringKeys.SettingsApiKey] = "API Anahtarı (Windows DPAPI ile Şifreli):";
            Strings[StringKeys.SettingsCloudModel] = "Model Kimliği:";
            Strings[StringKeys.SettingsNoticeHeader] = "Sıfır Bulut Sızıntısı Garantisi";
            Strings[StringKeys.SettingsNoticeText] = "llama.cpp veya Ollama seçildiğinde, haber verilerinin ve istemlerin tamamı cihazınızda işlenir. İnternete hiçbir telemetri veya içerik gönderilmez.";
            Strings[StringKeys.SettingsTemp] = "Örnekleme Sıcaklığı:";
            Strings[StringKeys.SettingsTempDesc] = "Düşük = daha nesnel ve gerçekçi (yönetici özetleri için 0.1 - 0.3 önerilir).";
            Strings[StringKeys.SettingsTokens] = "Maksimum Üretim Belirteci (Token):";
            Strings[StringKeys.SettingsTokensDesc] = "Üretilecek yönetici özeti için azami belirteç sınırı (varsayılan 350).";
            Strings[StringKeys.SettingsSummaryCharsHeader] = "YZ'ye Gönderilecek Maksimum Karakter:";
            Strings[StringKeys.SettingsSummaryCharsDesc] = "LLM'e aktarılan metnin maksimum uzunluğunu sınırlar (0 = Sınırsız).";
            Strings[StringKeys.SettingsCharPresets] = "Hızlı Değerler:";
            Strings[StringKeys.SettingsSecBattery] = "Güç ve Pil Yönetimi";
            Strings[StringKeys.SettingsBatteryDesc] = "Dizüstü bilgisayar pille çalışırken bataryayı korumak için yerel yapay zekâyı otomatik olarak kapat.";
            Strings[StringKeys.SettingsBatteryActiveBadge] = "⚡ Pil Tasarrufu Aktif (Pille Çalışıyor - YZ Askıya Alındı)";
            Strings[StringKeys.SettingsBatteryAcBadge] = "🔌 Prize Takılı (AC Güç - Tam YZ Aktif)";
            Strings[StringKeys.SettingsTestLlm] = "YZ Bağlantısını Sına";
            Strings[StringKeys.SettingsTestLlmSuccess] = "YZ yanıtı {0} ms içinde başarıyla alındı! Model: {1}";
            Strings[StringKeys.SettingsTestLlmFailed] = "YZ Bağlantı Sınaması Başarısız: {0}";
            Strings[StringKeys.SettingsSecFeeds] = "Kaynak ve İçerik Yönetimi";
            Strings[StringKeys.SettingsFeedInterval] = "Arka Plan Yenileme Sıklığı:";
            Strings[StringKeys.SettingsMaxArticles] = "Kaynak Başına Saklanacak Azami Haber:";
            Strings[StringKeys.SettingsArticleRetention] = "Haber & Özet Saklama Süresi (Gün):";
            Strings[StringKeys.SettingsArticleRetentionHelp] = "Belirtilen günden eski haber ve özetleri otomatik temizler. Yıldızlanan (yer imli) haberler kalıcı olarak saklanır.";
            Strings[StringKeys.SettingsOnlyUnread] = "Haber listesinde yalnızca okunmamış haberleri göster";
            Strings[StringKeys.SettingsAutoMarkRead] = "Haber seçildiğinde otomatik olarak okundu işaretle";
            Strings[StringKeys.SettingsFetchFullWeb] = "Akış sadece kısa özet verdiğinde web sayfasından tam metni otomatik çek";
            Strings[StringKeys.SettingsAutoSummarizeOnOpen] = "Bir haber açıldığında yapay zekâ özetini otomatik üret";
            Strings[StringKeys.SettingsSecLanguage] = "Dil ve Bölge";
            Strings[StringKeys.SettingsLanguageDesc] = "Uygulama dilini seçin. Değişiklikler anında uygulanır.";
            Strings[StringKeys.SettingsSecUi] = "Arayüz ve Pencere Boyutlandırma";
            Strings[StringKeys.SettingsScalingHeader] = "Pencere Boyutu Ölçeklemesi:";
            Strings[StringKeys.SettingsScalingDesc] = "Pencerenin ekran çalışma alanınıza göre başlangıç boyutunu belirler.";
            Strings[StringKeys.SettingsWidth] = "Genişlik Oranı (%):";
            Strings[StringKeys.SettingsHeight] = "Yükseklik Oranı (%):";
            Strings[StringKeys.SettingsHeadlinesWidth] = "Manşetler Sağ Paneli (px):";
            Strings[StringKeys.SettingsAiSummaryHeight] = "YZ Yönetici Özeti Yüksekliği (px):";
            Strings[StringKeys.SettingsLayoutPresets] = "Hazır Boyutlar:";
            Strings[StringKeys.SettingsPresetDefault] = "Varsayılan (%60 × %56)";
            Strings[StringKeys.SettingsPresetCompact] = "Kompakt (%50 × %50)";
            Strings[StringKeys.SettingsPresetLarge] = "Geniş (%75 × %70)";
            Strings[StringKeys.SettingsPresetMax] = "Tam Boyuta Yakın (%90 × %85)";
            Strings[StringKeys.SettingsCollapseSidebar] = "Sol kenar çubuğunu varsayılan olarak daraltılmış başlat";
            Strings[StringKeys.SettingsCreateShortcuts] = "Masaüstü ve Başlat Menüsü Kısayolları Oluştur";
            Strings[StringKeys.SettingsShortcutsCreated] = "Masaüstü ve Başlat Menüsü kısayolları başarıyla oluşturuldu!";
            Strings[StringKeys.SettingsSecTray] = "Sistem Tepsisi ve Bildirimler";
            Strings[StringKeys.SettingsAlwaysKeepOn] = "Arka planda sürekli çalış (kapatıldığında sistem tepsisine küçül)";
            Strings[StringKeys.SettingsEnableTrayNotifs] = "Son dakika haberleri için Windows Eylem Merkezi bildirimleri göster";
            Strings[StringKeys.SettingsTrayInterval] = "Arka Plan Eşitleme Aralığı (Dakika):";
            Strings[StringKeys.SettingsStartWithWindows] = "Windows başladığında Kerkenez Haber'i otomatik başlat";
            Strings[StringKeys.SettingsRestartDaemon] = "Arka Plan Servisini Yeniden Başlat";
            Strings[StringKeys.SettingsDaemonRunning] = "Arka Plan Servisi çalışıyor.";
            Strings[StringKeys.SettingsDaemonStopped] = "Arka Plan Servisi durduruldu.";
            Strings[StringKeys.SettingsSecPrompt] = "Yapay Zekâ Haber Özeti Sistem İstemi";
            Strings[StringKeys.SettingsResetPrompt] = "Varsayılan İstemine Sıfırla";
            Strings[StringKeys.SettingsSave] = "Ayarları Kaydet";
            Strings[StringKeys.SettingsReset] = "Değişiklikleri Geri Al";
            Strings[StringKeys.SettingsSavedNotice] = "Ayarlar başarıyla kaydedildi!";

            // Status Strip
            Strings[StringKeys.StatusStartingUp] = "Kerkenez Haber başlatılıyor...";
            Strings[StringKeys.StatusReady] = "Hazır";
            Strings[StringKeys.StatusReadyBackend] = "Hazır ({0})";
            Strings[StringKeys.StatusSyncingFeeds] = "Kaynaklar eşitleniyor...";
            Strings[StringKeys.StatusFeedsSynced] = "Kaynaklar eşitlendi: {0} yeni haber";
            Strings[StringKeys.StatusSummarizing] = "Özetleniyor: {0}...";
            Strings[StringKeys.StatusVramFree] = "VRAM Boşta";
            Strings[StringKeys.StatusModelLoaded] = "Model Yüklü";
            Strings[StringKeys.StatusOnDemandVram] = "İstek Üzerine VRAM";
            Strings[StringKeys.StatusOllamaActive] = "Ollama Aktif";
            Strings[StringKeys.StatusCloudActive] = "Bulut Aktif";
            Strings[StringKeys.StatusBatterySaverNoAi] = "Pil Tasarrufu (YZ Kapalı)";
            Strings[StringKeys.StatusDisabledClassic] = "Klasik Mod (YZ Kapalı)";
            Strings[StringKeys.StatusLiveConnecting] = "Canlı İzleyici Bağlanıyor...";
            Strings[StringKeys.StatusLiveListening] = "Canlı İzleyici Aktif";
            Strings[StringKeys.StatusLiveStopped] = "Canlı İzleyici Durduruldu";
            Strings[StringKeys.StatusBreakingNewsToast] = "Son Dakika: {0}";
            Strings[StringKeys.StatusFeedsCount] = "{0} aktif kaynak";
            Strings[StringKeys.StatusFeedsBackend] = "{0} aktif kaynak  •  {1}";

            // Shortcuts prompt
            Strings[StringKeys.MainShortcutsPromptTitle] = "Masaüstü Kısayolları Oluşturulsun mu?";
            Strings[StringKeys.MainShortcutsPromptDesc] = "Kerkenez Haber için Masaüstü ve Başlat Menüsü kısayolları oluşturulsun mu?";
        }
    }
}
