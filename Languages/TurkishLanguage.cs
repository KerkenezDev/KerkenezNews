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
            Strings[StringKeys.HeadSummarizeAllTip] = "Mevcut akıştaki tüm özetsiz haberleri yapay zekâ ile özetle";
            Strings[StringKeys.HeadCopySummary] = "Özeti Kopyala";
            Strings[StringKeys.HeadCopySummaryTip] = "Yapay zekâ özetini panoya kopyala";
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
            Strings[StringKeys.HeadNavPrev] = "Önceki haber";
            Strings[StringKeys.HeadNavNext] = "Sonraki haber";
            Strings[StringKeys.HeadNavPrevTip] = "Önceki haber (← / Alt+↑)";
            Strings[StringKeys.HeadNavNextTip] = "Sonraki haber (→ / Alt+↓)";

            // AI Summary Card
            Strings[StringKeys.HeadAiSummaryTitle] = "Yapay Zekâ Özeti";
            Strings[StringKeys.HeadAiSummaryHint] = "YZ tarafından üretildi";
            Strings[StringKeys.HeadFetchingFullStory] = "[Tam haber metni web kaynağından yükleniyor...]";
            Strings[StringKeys.HeadAiSummaryPlaceholder] = "Bir haber seçerek yapay zekâ özetini görüntüleyin veya oluşturun...";
            Strings[StringKeys.HeadAiSummarizing] = "Yapay zekâ özeti oluşturuluyor...";
            Strings[StringKeys.HeadAiTakeaways] = "Öne Çıkan Noktalar";
            Strings[StringKeys.HeadAiImpact] = "Bağlam ve Stratejik Etki";
            Strings[StringKeys.HeadAiPriorityHigh] = "Son Dakika / Kritik";
            Strings[StringKeys.HeadAiPriorityNormal] = "Standart Haber";
            Strings[StringKeys.HeadAiPriorityLow] = "İkincil / Bülten";
            Strings[StringKeys.HeadAiBtnRegenerate] = "Yeniden Özetle";
            Strings[StringKeys.HeadAiResummarizeTip] = "Bu haber için yapay zekâ özetini yeniden oluştur";
            Strings[StringKeys.HeadBtnAskMore] = "Daha Fazla Sor";
            Strings[StringKeys.HeadTipAskMore] = "Daha Fazla Sor: Bu haber hakkında yapay zekâya sorular sorun";
            Strings[StringKeys.HeadSummarizeAllDone] = "{0} haberin özetlenmesi tamamlandı.";
            Strings[StringKeys.HeadSummarizeAllNone] = "Bu akıştaki tüm haberler zaten özetlenmiş durumda.";
            Strings[StringKeys.HeadCategoryFilterTip] = "Haberleri RSS kaynak kategorisine göre filtrele";
            Strings[StringKeys.HeadOrderTip] = "Haber sıralama düzenini seçin";
            Strings[StringKeys.HeadOrderRecommended] = "Sırala: Önerilen";
            Strings[StringKeys.HeadOrderDateDesc] = "Sırala: En Yeni";
            Strings[StringKeys.HeadOrderDateAsc] = "Sırala: En Eski";
            Strings[StringKeys.HeadOrderTitleAsc] = "Sırala: Başlık (A–Z)";
            Strings[StringKeys.HeadOrderTitleDesc] = "Sırala: Başlık (Z–A)";
            Strings[StringKeys.HeadOrderSourceAsc] = "Sırala: Kaynak (A–Z)";
            Strings[StringKeys.HeadOrderSourceDesc] = "Sırala: Kaynak (Z–A)";
            Strings[StringKeys.HeadSummaryBoxRateLimitTip] = "Bulut API istek sınırı (RPM) aşıldı. Özetleme duraklatıldı ve {0} sn sonra otomatik devam edecek ({1}/{2} tamamlandı). Bu sırada haberleri okumaya devam edebilirsiniz.";
            Strings[StringKeys.HeadSummaryBoxRateLimitWait] = "⏳ Bulut API istek sınırının sıfırlanması bekleniyor... ({0} sn sonra devam edecek)";
            Strings[StringKeys.HeadRateLimitDailyQuotaExhausted] = "Bulut API günlük kotası doldu. Özetleme duraklatıldı. {0} haber kaydedildi.\n\n💡 İpucu: Ayarlar'dan 'Toplu İşleme' miktarını artırarak (örn. istek başına 5 haber) çok daha az istek kullanabilirsiniz.";
            Strings[StringKeys.StatusRateLimitCooldown] = "⏳ Bulut API istek sınırına ulaşıldı (429) — bekleniyor... {0} sn sonra devam edilecek ({1}/{2} özetlendi)";

            // Ask More Article Q&A Popup
            Strings[StringKeys.AskMoreTitle] = "Daha Fazla Sor";
            Strings[StringKeys.AskMorePromptLabel] = "Bu haber hakkında ne sormak istersiniz?";
            Strings[StringKeys.AskMoreInputPlaceholder] = "Bu haber hakkında bir soru sorun... (Göndermek için Enter, yeni satır için Shift+Enter)";
            Strings[StringKeys.AskMoreBtnAsk] = "Sor";
            Strings[StringKeys.AskMoreBtnCancel] = "İptal";
            Strings[StringKeys.AskMoreAnswerHeader] = "Yapay Zekâ Yanıtı";
            Strings[StringKeys.AskMoreAnswerPlaceholder] = "Bu habere dayalı bir yanıt almak için yukarıdan bir soru sorun.";
            Strings[StringKeys.AskMoreThinking] = "Haber inceleniyor ve yanıt oluşturuluyor...";
            Strings[StringKeys.AskMoreStartingModel] = "Yerel LLM sunucusu başlatılıyor...";
            Strings[StringKeys.AskMoreWaitingQueue] = "Mevcut yapay zekâ işleminin bitmesi bekleniyor...";
            Strings[StringKeys.AskMoreBtnCopy] = "Kopyala";
            Strings[StringKeys.AskMoreCopied] = "Kopyalandı!";
            Strings[StringKeys.AskMoreAiDisabled] = "Yapay zekâ şu anda devre dışı (YZ Kapalı mod veya Pil Tasarrufu aktif). Daha Fazla Sor özelliğini kullanmak için Ayarlar'dan bir yapay zekâ arka ucu etkinleştirin.";
            Strings[StringKeys.AskMoreBtnMoreQuestions] = "Başka sorularınız mı var?";
            Strings[StringKeys.AskMoreGenerating] = "Oluşturuluyor";
            Strings[StringKeys.AskMoreBtnStop] = "Durdur";
            Strings[StringKeys.AskMoreTipStop] = "Oluşturmayı durdurmak için tıklayın";
            Strings[StringKeys.AskMoreTipRetry] = "Yeniden dene";
            Strings[StringKeys.AskMoreTipCopy] = "Yanıtı kopyala";
            Strings[StringKeys.AskMoreChatPlaceholder] = "Bu haber hakkında devam sorusu sorun... (Göndermek için Enter, yeni satır için Shift+Enter)";
            Strings[StringKeys.AskMoreStopped] = "Oluşturma durduruldu.";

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
            Strings[StringKeys.SettingsSecLlm] = "Yapay Zekâ Motoru ve LLM Arka Ucu";
            Strings[StringKeys.SettingsBackend] = "Çıkarım Motoru Seçin:";
            Strings[StringKeys.SettingsBackendKerkenez] = "⚡  Kerkenez Motoru";
            Strings[StringKeys.SettingsBackendLlama] = "🦙  Yerel llama.cpp";
            Strings[StringKeys.SettingsBackendOllama] = "🦙  Yerel Ollama";
            Strings[StringKeys.SettingsBackendCloud] = "☁️  Bulut / Özel API";
            Strings[StringKeys.SettingsBackendNoAi] = "🚫  YZ Kapalı (Devre Dışı)";
            Strings[StringKeys.SettingsEngineInfo] = "Kerkenez Mail ile %LOCALAPPDATA%\\Programs\\Kerkenez\\SummarizationEngine klasöründe paylaşılan yerleşik yerel yapay zekâ motoru (Qwen3-1.7B IQ4_XS + optimize llama.cpp).";
            Strings[StringKeys.SettingsEngineStatusNotInstalled] = "Durum: Kurulu değil  •  İndirmek için 'Motoru Kur'a tıklayın (~1.0 GB, SHA-256 doğrulamalı)";
            Strings[StringKeys.SettingsEngineStatusInstalled] = "Durum: Kurulu (v{0}  •  Qwen3-1.7B IQ4_XS)";
            Strings[StringKeys.SettingsEngineInstallBtn] = "Motoru Kur";
            Strings[StringKeys.SettingsEngineCheckUpdateBtn] = "Motor Güncellemesini Denetle";
            Strings[StringKeys.SettingsEngineUpdateBtn] = "Motoru Güncelle (v{0})";
            Strings[StringKeys.SettingsEngineRunOn] = "Çalışma Modu:";
            Strings[StringKeys.SettingsEngineDeviceGpu] = "GPU (Vulkan — Otomatik CPU Desteği)";
            Strings[StringKeys.SettingsEngineDeviceCpu] = "Yalnızca CPU";
            Strings[StringKeys.SettingsEngineKeepInMemory] = "Yüklendikten sonra modeli bellekte tut (işaretli değilse özetleme bitince hemen boşaltılır)";
            Strings[StringKeys.SettingsEngineSummarizeAtLaunch] = "Başlangıçta haberleri özetle (açılışta akışlar yüklendikten sonra özetsiz haberleri otomatik özetler)";
            Strings[StringKeys.SettingsEnginePort] = "Sunucu Portu:";
            Strings[StringKeys.SettingsEnginePortHint] = "Varsayılan 18787 (Kerkenez Mail ile ortak; özelleştirilebilir).";
            Strings[StringKeys.SettingsWarnTitle] = "llama.cpp Sunucu Yapılandırması";
            Strings[StringKeys.SettingsWarnDesc] = "Yerel GGUF modellerini llama-server ile sıfır bulut aktarımıyla çalıştırır. PATH veya uygulama klasöründe llama-server.exe gerektirir.";
            Strings[StringKeys.SettingsBatteryWarnTitle] = "⚡  YZ Kapalı Modunda Çalışıyor (Pil Tasarrufu Aktif)";
            Strings[StringKeys.SettingsBatteryWarnDesc] = "Bu cihaz pille çalıştığı için yerel yapay zekâ özetleme geçici olarak askıya alındı. Aşağıdaki ayarlarınız kayıtlı kalır ve prize bağlandığında otomatik olarak devam eder.";
            Strings[StringKeys.SettingsBatteryCheckTitle] = "Pille çalışırken yerel yapay zekâyı kapat (Otomatik YZ Kapalı Modu)";
            Strings[StringKeys.SettingsNoAiNoticeHeader] = "🚫  YZ Kapalı Modu (Klasik Haber Okuyucu Modu)";
            Strings[StringKeys.SettingsNoAiNoticeText] =
                "Mod Bilgileri:\r\n" +
                "• Sıfır YZ Yükü: Yerel LLM sunucuları, arka plan çıkarımı ve GPU/VRAM model yükleme tamamen devre dışıdır.\r\n" +
                "• Tam Okuma Alanı: YZ Özeti kutusu gizlenir ve haber okuyucu alanı %100 yüksekliğe genişler.\r\n" +
                "• Anında Okuma: Akışlar eşitlenir ve haberler özetleme beklemesi olmadan doğrudan açılır.\r\n\r\n" +
                "Bu yapılandırmayı uygulamak ve kaydetmek için alttaki '💾 Ayarları Kaydet' düğmesine tıklayın.";
            Strings[StringKeys.SettingsCloudShow] = "Göster";
            Strings[StringKeys.SettingsCloudHide] = "Gizle";
            Strings[StringKeys.SettingsTokenTip] = "💡 İpucu: Düşük sıcaklık (0.1 - 0.3) daha tutarlı ve nesnel haber özetleri üretir.";
            Strings[StringKeys.SettingsUnlimitedChars] = "Sınırsız (Tam Metni Gönder)";
            Strings[StringKeys.SettingsCharPreset14kDefault] = "14K (Varsayılan)";
            Strings[StringKeys.SettingsCharPresetUnlimited] = "♾️ Sınırsız";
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
            Strings[StringKeys.SettingsSummaryCharsHeader] = "YZ'ye Gönderilecek Maksimum Karakter (Haber Başına):";
            Strings[StringKeys.SettingsSummaryCharsDesc] = "LLM'e aktarılan metnin haber başına maksimum uzunluğunu sınırlar (0 = Sınırsız). Toplu modda her haber bu karakter kotasını ayrı ayrı kullanır.";
            Strings[StringKeys.SettingsCharPresets] = "Hızlı Değerler:";
            Strings[StringKeys.SettingsBatchSummarizeSize] = "Toplu Özetleme (Bulut RPM Optimizasyonu):";
            Strings[StringKeys.SettingsBatchSummarizeTip] = "Bulut API'leri (Gemini, OpenAI vb.) için önerilir. Yüksek değerler, Gemini'nin 15 RPM ücretsiz sınırı gibi istek sınırlarını aşmak amacıyla tek bir istemde birden fazla haber gönderir; ancak her bir özetin arayüzde görünmesi tüm grup tamamlanana kadar daha uzun sürer.";
            Strings[StringKeys.SettingsSecBattery] = "Pil Tasarrufu Modu";
            Strings[StringKeys.SettingsBatteryDesc] = "Etkinleştirildiğinde, dizüstü bilgisayarınız pille çalışırken bataryayı korumak için otomatik olarak YZ Kapalı moduna geçer. Yapılandırılmış YZ arka ucunuz korunur ve prize takıldığında otomatik olarak devam eder.";
            Strings[StringKeys.SettingsBatteryActiveBadge] = "⚡ Pil Tasarrufu Aktif (Pille Çalışıyor - YZ Askıya Alındı)";
            Strings[StringKeys.SettingsBatteryAcBadge] = "🔌 Prize Takılı (AC Güç - Tam YZ Aktif)";
            Strings[StringKeys.SettingsTestLlm] = "YZ Bağlantısını Sına";
            Strings[StringKeys.SettingsTestLlmSuccess] = "YZ yanıtı {0} ms içinde başarıyla alındı! Model: {1}";
            Strings[StringKeys.SettingsTestLlmFailed] = "YZ Bağlantı Sınaması Başarısız: {0}";
            Strings[StringKeys.SettingsSecFeeds] = "Kaynak ve İçerik Yönetimi";
            Strings[StringKeys.SettingsFeedInterval] = "Arka Plan Yenileme Sıklığı:";
            Strings[StringKeys.SettingsMaxArticles] = "Kaynak Başına Saklanacak Azami Haber:";
            Strings[StringKeys.SettingsArticleRetention] = "Haber ve Özet Saklama Süresi (Gün):";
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
            Strings[StringKeys.SettingsAiSummaryHeight] = "YZ Özeti Yüksekliği (px):";
            Strings[StringKeys.SettingsLayoutPresets] = "Hazır Boyutlar:";
            Strings[StringKeys.SettingsPresetDefault] = "Varsayılan (%60 × %56)";
            Strings[StringKeys.SettingsPresetCompact] = "Kompakt (%50 × %50)";
            Strings[StringKeys.SettingsPresetLarge] = "Geniş (%75 × %70)";
            Strings[StringKeys.SettingsPresetMax] = "Tam Boyuta Yakın (%90 × %85)";
            Strings[StringKeys.SettingsResizeWindowNow] = "Pencereyi Şimdi Boyutlandır";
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
            Strings[StringKeys.SettingsSecAskMorePrompt] = "Yapay Zekâ \"Daha Fazla Sor\" Sistem İstemi";
            Strings[StringKeys.SettingsAskMorePromptDesc] = "Daha Fazla Sor penceresinde bir haber hakkında soru sorarken kullanılan sistem istemi (yalnızca habere dayalı yanıtlar için minimum sıcaklıkta çalışır).";
            Strings[StringKeys.SettingsResetAskMorePrompt] = "Varsayılan İsteme Sıfırla";
            Strings[StringKeys.SettingsSave] = "Ayarları Kaydet";
            Strings[StringKeys.SettingsReset] = "Değişiklikleri Geri Al";
            Strings[StringKeys.SettingsSavedNotice] = "Ayarlar başarıyla kaydedildi!";

            // Recommendations & Local Telemetry Settings
            Strings[StringKeys.SettingsSecRecommendations] = "Öneriler ve Yerel Telemetri";
            Strings[StringKeys.SettingsEnableRecommendations] = "Kişiselleştirilmiş Önerilen sıralamasını etkinleştir";
            Strings[StringKeys.SettingsRecommendationsHelp] = "Şifreli okuma geçmişinizi yerel olarak kullanarak haberleri sıralar; en ilgili haberleri güncel tamamlayıcılar ve keşif denemeleriyle dengeler.";
            Strings[StringKeys.SettingsRecommendationBalance] = "Akış Dengesi ve Keşif:";
            Strings[StringKeys.SettingsBalanceFocused] = "Odaklı (Daha fazla ilgili haber, daha az keşif)";
            Strings[StringKeys.SettingsBalanceBalanced] = "Dengeli (İlgili haberler ve çeşitlilik dengesi)";
            Strings[StringKeys.SettingsBalanceExploratory] = "Keşif Odaklı (Daha fazla keşif ve konu çeşitliliği)";
            Strings[StringKeys.SettingsRecommendPrioritizeUnread] = "Önerilen sıralamada okunmamış haberleri okunanların üstünde tut";
            Strings[StringKeys.SettingsRecommendDiversityGuard] = "Aynı kaynaktan art arda ve benzer başlıklı haberleri sınırla";
            Strings[StringKeys.SettingsRecommendProfileStats] = "Öğrenme profili: {0} ({1} sinyal, {2} izlenen konu)";
            Strings[StringKeys.SettingsRecommendStageCold] = "Başlangıç (Veri Toplanıyor)";
            Strings[StringKeys.SettingsRecommendStageLearning] = "Öğreniyor (%{0})";
            Strings[StringKeys.SettingsRecommendStagePersonalized] = "Kişiselleştirildi (%{0})";
            Strings[StringKeys.SettingsEnableTelemetry] = "Gelecekteki haber sıralama algoritmaları için yerel okuma ve etkileşim sinyallerini kaydet";
            Strings[StringKeys.SettingsTelemetryHelp] = "Veriler yalnızca bilgisayarınızda %APPDATA%\\Kerkenez\\news\\telemetry altında, DPAPI korumalı anahtar (telemetry.key) ve AES-256-GCM ile şifrelenerek saklanır. Asla dışarı gönderilmez.";
            Strings[StringKeys.SettingsTelemetryRetention] = "Telemetri Saklama Süresi (Gün):";
            Strings[StringKeys.SettingsTelemetryStats] = "Şifreli depo: {2} dosyada, {1} pakette toplam {0} kayıt ({3})";
            Strings[StringKeys.SettingsTelemetryStatsEmpty] = "Şifreli depo: Henüz kaydedilmiş telemetri kaydı yok.";
            Strings[StringKeys.SettingsTelemetryClearBtn] = "Telemetriyi Temizle ve Öğrenmeyi Sıfırla";
            Strings[StringKeys.SettingsTelemetryClearConfirm] = "Yerel olarak saklanan tüm şifreli telemetri kayıtları ve öğrenilen öneri tercihleri kalıcı olarak silinsin mi?";
            Strings[StringKeys.SettingsTelemetryClearedNotice] = "Tüm yerel telemetri kayıtları ve öğrenilen tercihler temizlendi.";

            // Companion CLI (knews)
            Strings[StringKeys.SettingsSecCli] = "Yardımcı CLI (knews) ve Ajan Erişimi";
            Strings[StringKeys.SettingsCliHelp] = "Betikler ve yerel ajanlar için GitHub Sürümlerinden indirilen ve SHA-256 ile doğrulanan isteğe bağlı konsol aracı (%LOCALAPPDATA%\\Programs\\Kerkenez\\bin\\knews.exe).";
            Strings[StringKeys.SettingsCliInstallBtn] = "CLI'yi Kur";
            Strings[StringKeys.SettingsCliUpdateBtn] = "CLI'yi Güncelle";
            Strings[StringKeys.SettingsCliUninstallBtn] = "CLI'yi Kaldır";
            Strings[StringKeys.SettingsCliAddPathBtn] = "Kullanıcı PATH'ine Ekle";
            Strings[StringKeys.SettingsCliCopySkillBtn] = "Ajan Yeteneğini Kopyala";
            Strings[StringKeys.SettingsCliStatusNotInstalled] = "Durum: Kurulu değil  •  Konum: {0}";
            Strings[StringKeys.SettingsCliStatusInstalled] = "Durum: Kurulu (v{0})  •  {1}";
            Strings[StringKeys.SettingsCliStatusUpdateAvail] = "Durum: Kurulu (v{0}, v{1} mevcut)  •  {2}";
            Strings[StringKeys.SettingsCliPathOn] = "Kullanıcı PATH'inde";
            Strings[StringKeys.SettingsCliPathOff] = "PATH'te değil";
            Strings[StringKeys.SettingsCliSkillCopied] = "knews ajan SKILL.md metni panoya kopyalandı!";

            // Status Strip
            Strings[StringKeys.StatusStartingUp] = "Kerkenez Haber başlatılıyor...";
            Strings[StringKeys.StatusReady] = "Hazır";
            Strings[StringKeys.StatusReadyBackend] = "Hazır ({0})";
            Strings[StringKeys.StatusSyncingFeeds] = "Kaynaklar eşitleniyor...";
            Strings[StringKeys.StatusFeedsSynced] = "Kaynaklar eşitlendi: {0} yeni haber";
            Strings[StringKeys.StatusSummarizing] = "Özetleniyor: {0}...";
            Strings[StringKeys.StatusVramFree] = "VRAM Boşta";
            Strings[StringKeys.StatusModelLoaded] = "Model Yüklü";
            Strings[StringKeys.StatusModelLoadFailed] = "Model yüklenemedi";
            Strings[StringKeys.StatusOnDemandVram] = "İstek Üzerine VRAM";
            Strings[StringKeys.StatusEngineReady] = "Kerkenez Motoru Yüklü";
            Strings[StringKeys.StatusEngineOnDemand] = "Kerkenez Motoru (İstek Üzerine)";
            Strings[StringKeys.StatusEngineIdle] = "Kerkenez Motoru Hazır";
            Strings[StringKeys.StatusEngineNotInstalled] = "Kerkenez Motoru (Kurulu Değil)";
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
