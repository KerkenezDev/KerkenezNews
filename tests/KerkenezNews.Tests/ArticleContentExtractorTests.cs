using KerkenezNews.Services;
using Xunit;

namespace KerkenezNews.Tests
{
    public sealed class ArticleContentExtractorTests
    {
        [Fact]
        public void TrtHaberStyleDivSoup_ExtractsOnlyNewsContentWithoutMenusOrSidebars()
        {
            const string html = """
                <!DOCTYPE html>
                <html lang="tr">
                <head>
                    <title>Yasa dışı ödeme hizmeti sunan 18 internet sitesi devre dışı bırakıldı</title>
                    <meta property="og:title" content="Yasa dışı ödeme hizmeti sunan 18 internet sitesi devre dışı bırakıldı" />
                    <meta property="og:description" content="Kısa özet açıklaması." />
                </head>
                <body>
                    <div class="header">
                        <div class="top-menu-container">
                            <ul class="top-menu-left">
                                <li class="sub">
                                    <a href="javascript:void(0);" title="SICAK">SICAK</a>
                                    <ul class="menu-dropdown">
                                        <li><a href="/haber/gundem/" title="GÜNDEM">GÜNDEM</a></li>
                                        <li><a href="/haber/turkiye/" title="TÜRKİYE">TÜRKİYE</a></li>
                                        <li><a href="/haber/dunya/" title="DÜNYA">DÜNYA</a></li>
                                        <li><a href="/haber/ekonomi/" title="EKONOMİ">EKONOMİ</a></li>
                                    </ul>
                                </li>
                            </ul>
                            <div class="top-menu-weather-container">
                                <ul id="headerWeatherCityList">
                                    <li><a href="/hava/ankara">Ankara 5°</a></li>
                                    <li><a href="/hava/istanbul">İstanbul 8°</a></li>
                                </ul>
                            </div>
                        </div>
                    </div>
                    <div class="news-detail-container">
                        <h1 class="news-title">Yasa dışı ödeme hizmeti sunan 18 internet sitesi devre dışı bırakıldı</h1>
                        <div class="news-content">
                            <p>Mali Suçları Araştırma Kurulu ve emniyet birimleri tarafından yürütülen ortak operasyonda, yasa dışı bahis ve ödeme faaliyetlerinde kullanıldığı tespit edilen 18 internet sitesi erişime kapatıldı.</p>
                            <h2>Soruşturma süreci genişletildi</h2>
                            <p>Yetkililer, AlfaSystems adlı yasa dışı ödeme altyapısının deşifre edildiğini ve dijital materyaller üzerinde incelemelerin sürdüğünü bildirdi. Şüphelilere ait çok sayıda banka hesabına da el konuldu.</p>
                            <div class="related-news">
                                <a href="/haber/gundem/ilgili-haber-123.html" title="İlgili Haber Başlığı">
                                    <div class="related-news-title">İlgili başka bir haber kartı</div>
                                </a>
                            </div>
                            <p>Açıklamada ayrıca vatandaşların lisanslı ve denetimli ödeme kuruluşlarını tercih etmeleri gerektiği, şüpheli işlemlerin resmi kanallara bildirilmesi halinde hızlı müdahale edildiği vurgulandı.</p>
                            <p>Daha fazla bilgi için <a href="/rehber/guvenli-odeme" title="Güvenli Ödeme Rehberi">güvenli ödeme rehberini</a> inceleyebilirsiniz.</p>
                            <p>[Fotoğraf: AA]</p>
                            <div class="news-tags">
                                <a href="/etiket/siber">Siber</a>
                                <a href="/etiket/ekonomi">Ekonomi</a>
                            </div>
                        </div>
                    </div>
                    <div class="right sidebar">
                        <div class="last-news-widget-container">
                            <ul>
                                <li><a href="/haber/1">Son Dakika Haber Bir</a></li>
                                <li><a href="/haber/2">Son Dakika Haber İki</a></li>
                                <li><a href="/haber/3">Son Dakika Haber Üç</a></li>
                            </ul>
                        </div>
                    </div>
                </body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://www.trthaber.com/haber/gundem/test.html");

            Assert.Contains("Mali Suçları Araştırma Kurulu", md);
            Assert.Contains("Soruşturma süreci genişletildi", md);
            Assert.Contains("AlfaSystems adlı yasa dışı ödeme altyapısının", md);
            Assert.Contains("lisanslı ve denetimli ödeme kuruluşlarını", md);
            Assert.Contains("[güvenli ödeme rehberini](https://www.trthaber.com/rehber/guvenli-odeme)", md);
            Assert.DoesNotContain("\"Güvenli Ödeme Rehberi\"", md);

            Assert.DoesNotContain("SICAK", md);
            Assert.DoesNotContain("GÜNDEM", md);
            Assert.DoesNotContain("TÜRKİYE", md);
            Assert.DoesNotContain("Ankara 5°", md);
            Assert.DoesNotContain("İlgili başka bir haber kartı", md);
            Assert.DoesNotContain("Son Dakika Haber Bir", md);
            Assert.DoesNotContain("Etiket", md);
            Assert.DoesNotContain("Fotoğraf: AA", md);
        }

        [Fact]
        public void BbcStyleMultiBlockNestedArticle_PreservesAllSplitParagraphsAndDropsTrailingWidgets()
        {
            const string html = """
                <!DOCTYPE html>
                <html>
                <head>
                    <title>Ousted PM vows to try again - BBC News</title>
                    <meta property="og:title" content="Ousted PM vows to try again" />
                </head>
                <body>
                    <nav><a href="/">Home</a><a href="/news">News</a><a href="/world">World</a></nav>
                    <main id="main-content">
                        <article class="ssrcss-ArticleWrapper">
                            <div class="ssrcss-Stack">
                                <div class="ssrcss-ComponentWrapper">
                                    <h1>Ousted PM vows to try again</h1>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <figure>
                                        <img src="https://example.com/hero.jpg" alt="Hero" />
                                        <figcaption>Image source, AFP via Getty Images</figcaption>
                                    </figure>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <div class="ssrcss-Spacer">
                                        <div>
                                            <div class="ssrcss-RichTextContainer">
                                                <p>The former prime minister announced she would make another attempt to cross the border following Monday's standoff with security officials and diplomatic representatives from both capitals.</p>
                                                <p>Thousands of supporters gathered near the checkpoint overnight, waving flags and chanting slogans while riot police maintained a heavy perimeter along the main highway leading into town.</p>
                                                <p>Regional analysts warned that further confrontations could deepen political divisions and complicate trade flows across one of the busiest overland crossings in the region.</p>
                                            </div>
                                        </div>
                                    </div>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <figure>
                                        <img src="https://example.com/mid.jpg" alt="Mid" />
                                        <figcaption>Image source, Reuters</figcaption>
                                    </figure>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <div class="ssrcss-Spacer">
                                        <div>
                                            <div class="ssrcss-RichTextContainer">
                                                <p>Already, tensions had been growing ahead of her attempt to cross the border, with opposing political factions organizing competing demonstrations in major cities throughout the weekend.</p>
                                                <p>Her son told reporters from Delhi that further attempts to enter the country right now would be pointless and that she is likely to remain abroad until the political climate shifts decisively.</p>
                                                <p>Government officials responded that existing court rulings remain in effect and vowed to maintain public order while continuing emergency consultations with parliamentary leaders.</p>
                                            </div>
                                        </div>
                                    </div>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <h2>Related topics</h2>
                                    <ul>
                                        <li><a href="/topics/politics">Politics</a></li>
                                        <li><a href="/topics/asia">Asia</a></li>
                                    </ul>
                                </div>
                                <div class="ssrcss-ComponentWrapper">
                                    <h2>More on this story</h2>
                                    <ul>
                                        <li><a href="/news/story-1">Why the standoff is dividing the country</a></li>
                                        <li><a href="/news/story-2">Regional diplomacy under mounting pressure</a></li>
                                    </ul>
                                </div>
                            </div>
                        </article>
                    </main>
                </body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://www.bbc.co.uk/news/articles/multi");

            // First half preserved
            Assert.Contains("The former prime minister announced", md);
            Assert.Contains("Thousands of supporters gathered near the checkpoint", md);
            Assert.Contains("Regional analysts warned", md);

            // Second half preserved (previously lost!)
            Assert.Contains("Already, tensions had been growing ahead of her attempt", md);
            Assert.Contains("Her son told reporters from Delhi", md);
            Assert.Contains("Government officials responded that existing court rulings", md);

            // Clutter removed
            Assert.DoesNotContain("# Ousted PM vows to try again", md);
            Assert.DoesNotContain("Image source", md);
            Assert.DoesNotContain("Related topics", md);
            Assert.DoesNotContain("More on this story", md);
            Assert.DoesNotContain("Why the standoff is dividing", md);
        }

        [Fact]
        public void BbcStyleArticle_RemovesDuplicateH1CreditsAndRelatedSectionAndFixesBylineSpacing()
        {
            const string html = """
                <!DOCTYPE html>
                <html>
                <head>
                    <title>Major summit opens in Geneva - BBC News</title>
                    <meta property="og:title" content="Major summit opens in Geneva" />
                </head>
                <body>
                    <nav><a href="/">Home</a><a href="/world">World</a></nav>
                    <main>
                        <article>
                            <h1>Major summit opens in Geneva</h1>
                            <figcaption>Image source, AFP via Getty Images</figcaption>
                            <p><span>By</span><span>Jane Doe</span><span>Reporting from</span><span>Geneva</span></p>
                            <p>World leaders gathered in Geneva on Monday for high-level talks focused on global trade stability, climate financing, and supply chain resilience over the coming decade.</p>
                            <p>Delegations from more than forty countries confirmed they will present revised policy commitments before the closing plenary session on Friday afternoon.</p>
                            <p>Observers say the summit marks the most significant multilateral diplomatic effort of the year, with several bilateral side agreements already nearing completion.</p>
                            <div class="topic-list">
                                <a href="/topics/geneva">Geneva</a>
                                <a href="/topics/trade">Trade</a>
                                <a href="/topics/climate">Climate</a>
                            </div>
                            <h2>More on this story</h2>
                            <ul>
                                <li><a href="/news/article-1">Why trade talks matter this year</a></li>
                                <li><a href="/news/article-2">Key delegates attending the Geneva summit</a></li>
                                <li><a href="/news/article-3">Climate finance pledges explained</a></li>
                            </ul>
                        </article>
                    </main>
                </body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://www.bbc.co.uk/news/articles/test");

            Assert.Contains("World leaders gathered in Geneva", md);
            Assert.Contains("revised policy commitments", md);
            Assert.Contains("By Jane Doe Reporting from Geneva", md);
            Assert.DoesNotContain("ByJane", md);
            Assert.DoesNotContain("fromGeneva", md);

            Assert.DoesNotContain("# Major summit opens in Geneva", md);
            Assert.DoesNotContain("Image source", md);
            Assert.DoesNotContain("More on this story", md);
            Assert.DoesNotContain("Why trade talks matter this year", md);
            Assert.DoesNotContain("Key delegates attending", md);
        }

        [Fact]
        public void TechArticle_PreservesCodeBlocksAndDataTables()
        {
            const string html = """
                <!DOCTYPE html>
                <html>
                <head><title>Fast Parsing in .NET</title></head>
                <body>
                    <article class="post-content">
                        <h1>Fast Parsing in .NET</h1>
                        <p>Modern .NET parsers can process megabytes of structured documents per second with very low allocations when configured thoughtfully for streaming workloads.</p>
                        <pre><code class="language-csharp">var parser = new HtmlParser();
                var doc = parser.ParseDocument(html);</code></pre>
                        <table>
                            <thead><tr><th>Mode</th><th>Allocations</th></tr></thead>
                            <tbody>
                                <tr><td>DOM</td><td>Medium</td></tr>
                                <tr><td>Streaming</td><td>Low</td></tr>
                            </tbody>
                        </table>
                        <p>Benchmarks across typical news payloads show predictable latency improvements and cleaner memory profiles under concurrent feed refreshes.</p>
                    </article>
                </body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://example.com/blog/parsing");

            Assert.Contains("Modern .NET parsers can process megabytes", md);
            Assert.Contains("var parser = new HtmlParser();", md);
            Assert.Contains("parser.ParseDocument(html);", md);
            Assert.Contains("Streaming", md);
            Assert.Contains("Benchmarks across typical news payloads", md);
        }

        [Fact]
        public void JsonLdOnlyPage_ExtractsArticleBodyFallback()
        {
            const string html = """
                <!DOCTYPE html>
                <html>
                <head>
                    <title>Spacecraft completes orbital burn</title>
                    <script type="application/ld+json">
                    {
                        "@context": "https://schema.org",
                        "@type": "NewsArticle",
                        "headline": "Spacecraft completes orbital burn",
                        "articleBody": "Mission controllers confirmed that the deep-space probe completed its planned orbital insertion burn on schedule today. Telemetry indicates all solar arrays and thermal systems are operating within nominal ranges as science instruments begin calibration."
                    }
                    </script>
                </head>
                <body><div id="app">Loading...</div></body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://example.com/space/probe");

            Assert.Contains("Mission controllers confirmed", md);
            Assert.Contains("operating within nominal ranges", md);
        }

        [Fact]
        public void MetaDescriptionOnlyPage_ReturnsPreviewFallbackNote()
        {
            const string html = """
                <!DOCTYPE html>
                <html>
                <head>
                    <title>Subscriber Exclusive</title>
                    <meta property="og:description" content="An in-depth analysis of regional semiconductor supply chains and upcoming foundry investments across Europe." />
                </head>
                <body><div class="paywall">Please subscribe to read this article.</div></body>
                </html>
                """;

            string md = FeedParserService.ExtractArticleMarkdownFromHtml(html, "https://example.com/exclusive");

            Assert.Contains("regional semiconductor supply chains", md);
            Assert.Contains("Limited text preview available", md);
        }
    }
}
