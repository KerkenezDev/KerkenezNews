using System;
using System.Collections.Generic;
using System.Linq;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public static class RecommendationBuckets
    {
        public const string Core = "core";
        public const string Filler = "filler";
        public const string Explore = "explore";
    }

    public static class RecommendationBalanceModes
    {
        public const string Focused = "Focused";
        public const string Balanced = "Balanced";
        public const string Exploratory = "Exploratory";

        public static string Normalize(string? value)
        {
            if (string.Equals(value?.Trim(), Focused, StringComparison.OrdinalIgnoreCase)) return Focused;
            if (string.Equals(value?.Trim(), Exploratory, StringComparison.OrdinalIgnoreCase)) return Exploratory;
            return Balanced;
        }
    }

    public sealed class RecommendationOptions
    {
        public string BalanceMode { get; init; } = RecommendationBalanceModes.Balanced;
        public bool PrioritizeUnread { get; init; } = true;
        public bool EnableDiversityGuard { get; init; } = true;
    }

    public sealed class RankedArticleResult
    {
        public NewsArticle Article { get; init; } = null!;
        public double CoreScore { get; init; }
        public double InterestScore { get; init; }
        public double FreshnessScore { get; init; }
        public double ExploreScore { get; init; }
        public string Bucket { get; init; } = RecommendationBuckets.Core;
    }

    public sealed class UserInterestProfileSnapshot
    {
        public double Maturity { get; init; }
        public double EffectiveSignalCount { get; init; }
        public int MeaningfulEventCount { get; init; }
        public int SkipEventCount { get; init; }
        public int TrackedFeedCount { get; init; }
        public int TrackedCategoryCount { get; init; }
        public int TrackedKeywordCount { get; init; }
    }

    /// <summary>
    /// Lightweight online local news recommendation engine powered by encrypted KerkenezNews telemetry.
    /// Features:
    /// - Empirical Bayes smoothed online affinities across feeds, categories, headline keywords/bigrams, and authors
    /// - Exponential recency decay + dampened impression-skip weighting (prevents high-volume feed penalty)
    /// - Balanced slot composition: keeps high-relevance core stories on top while weaving in timely fillers and UCB cold-start/diversity exploration
    /// - Rolling feed fatigue & near-duplicate headline suppression
    /// </summary>
    public sealed class NewsRecommendationService : IDisposable
    {
        private const int MaxKeywordEntries = 5000;
        private const int PruneTargetKeywords = 4000;
        private const int MaxComposedSlots = 60;
        private const double HalfLifeDays = 21.0;

        private const double FeedPrior = 3.0;
        private const double CategoryPrior = 3.5;
        private const double KeywordPrior = 4.0;
        private const double AuthorPrior = 4.0;

        private static readonly HashSet<string> TwoCharAcronyms = new HashSet<string>(StringComparer.Ordinal)
        {
            "AI", "ML", "US", "UK", "EU", "UN", "EV", "PC", "OS", "VR", "AR", "5G", "6G", "TR", "FX"
        };

        private static readonly HashSet<string> Stopwords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // English
            "the", "and", "for", "with", "that", "this", "from", "are", "was", "were", "has", "have", "had",
            "will", "can", "not", "but", "you", "your", "about", "into", "over", "after", "before", "more",
            "new", "how", "why", "what", "who", "when", "where", "which", "all", "out", "off", "than", "then",
            "its", "their", "our", "they", "them", "been", "being", "may", "might", "could", "would", "should",
            "says", "said", "amid", "under", "between", "through", "during", "now", "just", "get", "gets",
            // Turkish
            "bir", "ve", "için", "ile", "daha", "olan", "gibi", "son", "yeni", "ama", "fakat", "ancak",
            "veya", "hem", "kadar", "göre", "sonra", "önce", "çok", "her", "bu", "şu", "olarak", "üzerine",
            "hakkında", "neden", "nasıl", "kim", "neler", "var", "yok", "değil", "kendi", "diğer", "ise"
        };

        private readonly TelemetryService? _telemetryService;
        private readonly ConfigService? _configService;
        private readonly IProgress<string>? _logger;
        private readonly object _profileLock = new object();
        private readonly string _defaultSessionSeed = Guid.NewGuid().ToString("N");

        private readonly Dictionary<string, FeatureStat> _feedStats = new Dictionary<string, FeatureStat>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FeatureStat> _categoryStats = new Dictionary<string, FeatureStat>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FeatureStat> _keywordStats = new Dictionary<string, FeatureStat>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FeatureStat> _authorStats = new Dictionary<string, FeatureStat>(StringComparer.OrdinalIgnoreCase);

        private double _effectiveSignalCount;
        private int _meaningfulEventCount;
        private int _skipEventCount;
        private bool _hydrated;
        private bool _disposed;

        public NewsRecommendationService(
            TelemetryService? telemetryService,
            ConfigService? configService = null,
            IProgress<string>? logger = null)
        {
            _telemetryService = telemetryService;
            _configService = configService;
            _logger = logger;

            if (_telemetryService != null)
            {
                _telemetryService.EventRecorded += OnTelemetryEventRecorded;
                _telemetryService.TelemetryCleared += OnTelemetryCleared;
            }
        }

        /// <summary>
        /// Pure constructor for deterministic testing or offline evaluation with preloaded events.
        /// </summary>
        public NewsRecommendationService(IEnumerable<TelemetryEvent> seedEvents)
        {
            _hydrated = true;
            if (seedEvents != null)
            {
                DateTime now = DateTime.UtcNow;
                foreach (var ev in seedEvents)
                {
                    if (ev != null) IngestEventInternal(ev, now);
                }
            }
        }

        public UserInterestProfileSnapshot GetProfileSnapshot()
        {
            lock (_profileLock)
            {
                EnsureHydratedLocked();
                return new UserInterestProfileSnapshot
                {
                    Maturity = ComputeMaturity(_effectiveSignalCount),
                    EffectiveSignalCount = Math.Round(_effectiveSignalCount, 3),
                    MeaningfulEventCount = _meaningfulEventCount,
                    SkipEventCount = _skipEventCount,
                    TrackedFeedCount = _feedStats.Count,
                    TrackedCategoryCount = _categoryStats.Count,
                    TrackedKeywordCount = _keywordStats.Count
                };
            }
        }

        public List<RankedArticleResult> RankArticles(
            IReadOnlyList<NewsArticle> candidates,
            IReadOnlyDictionary<string, NewsFeed> feedLookup,
            DateTime? nowUtc = null,
            string? sessionSeed = null,
            RecommendationOptions? options = null)
        {
            var results = new List<RankedArticleResult>(candidates?.Count ?? 0);
            if (candidates == null || candidates.Count == 0)
            {
                return results;
            }

            RecommendationOptions effectiveOptions = ResolveOptions(options);
            string balanceMode = RecommendationBalanceModes.Normalize(effectiveOptions.BalanceMode);
            double exploreMultiplier = balanceMode switch
            {
                RecommendationBalanceModes.Focused => 0.60,
                RecommendationBalanceModes.Exploratory => 1.35,
                _ => 1.0
            };

            DateTime now = nowUtc ?? DateTime.UtcNow;
            string effectiveSeed = string.IsNullOrWhiteSpace(sessionSeed) ? _defaultSessionSeed : sessionSeed;
            long timeBucket = now.Ticks / TimeSpan.FromHours(2).Ticks;

            lock (_profileLock)
            {
                EnsureHydratedLocked();
                double maturity = ComputeMaturity(_effectiveSignalCount);

                double wInt = 0.15 + (0.48 * maturity);
                double wFresh = 0.72 - (0.37 * maturity);
                double wExp = (0.13 - (0.11 * maturity)) * exploreMultiplier;

                if (effectiveOptions.PrioritizeUnread)
                {
                    var unreadScored = new List<CandidateScores>();
                    var readScored = new List<CandidateScores>();

                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var article = candidates[i];
                        if (article == null) continue;

                        CandidateScores scored = ScoreCandidateLocked(
                            article,
                            feedLookup,
                            now,
                            effectiveSeed,
                            timeBucket,
                            wInt,
                            wFresh,
                            wExp);

                        if (article.IsRead)
                        {
                            readScored.Add(scored);
                        }
                        else
                        {
                            unreadScored.Add(scored);
                        }
                    }

                    if (unreadScored.Count > 0)
                    {
                        results.AddRange(ComposeBalancedSlice(unreadScored, maturity, balanceMode, effectiveOptions.EnableDiversityGuard));
                        if (readScored.Count > 0)
                        {
                            readScored.Sort((a, b) =>
                            {
                                int cmp = b.CoreScore.CompareTo(a.CoreScore);
                                return cmp != 0 ? cmp : b.Article.PublishedUtc.CompareTo(a.Article.PublishedUtc);
                            });
                            foreach (var r in readScored)
                            {
                                results.Add(ToResult(r, RecommendationBuckets.Core));
                            }
                        }
                    }
                    else if (readScored.Count > 0)
                    {
                        results.AddRange(ComposeBalancedSlice(readScored, maturity, balanceMode, effectiveOptions.EnableDiversityGuard));
                    }
                }
                else
                {
                    var combinedScored = new List<CandidateScores>(candidates.Count);
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var article = candidates[i];
                        if (article == null) continue;

                        CandidateScores scored = ScoreCandidateLocked(
                            article,
                            feedLookup,
                            now,
                            effectiveSeed,
                            timeBucket,
                            wInt,
                            wFresh,
                            wExp);

                        if (article.IsRead)
                        {
                            scored = scored.WithCoreScore(scored.CoreScore * 0.85);
                        }
                        combinedScored.Add(scored);
                    }

                    results.AddRange(ComposeBalancedSlice(combinedScored, maturity, balanceMode, effectiveOptions.EnableDiversityGuard));
                }
            }

            return results;
        }

        private RecommendationOptions ResolveOptions(RecommendationOptions? explicitOptions)
        {
            if (explicitOptions != null)
            {
                return explicitOptions;
            }
            if (_configService != null)
            {
                var s = _configService.Settings;
                return new RecommendationOptions
                {
                    BalanceMode = RecommendationBalanceModes.Normalize(s.RecommendationBalance),
                    PrioritizeUnread = s.RecommendationPrioritizeUnread,
                    EnableDiversityGuard = s.RecommendationDiversityGuard
                };
            }
            return new RecommendationOptions();
        }

        private void EnsureHydratedLocked()
        {
            if (_hydrated) return;
            _hydrated = true;

            if (_telemetryService == null) return;

            try
            {
                var events = _telemetryService.GetEventsSnapshot(maxDays: 90);
                DateTime now = DateTime.UtcNow;
                for (int i = 0; i < events.Count; i++)
                {
                    IngestEventInternal(events[i], now);
                }
                _logger?.Report($"[Recommend] Hydrated profile from {events.Count} telemetry event(s) (maturity={ComputeMaturity(_effectiveSignalCount):P0}).");
            }
            catch (Exception ex)
            {
                _logger?.Report($"[Recommend] Failed to hydrate telemetry profile: {ex.Message}");
            }
        }

        private void OnTelemetryEventRecorded(TelemetryEvent ev)
        {
            if (_disposed || ev == null) return;
            lock (_profileLock)
            {
                EnsureHydratedLocked();
                IngestEventInternal(ev, DateTime.UtcNow);
            }
        }

        private void OnTelemetryCleared()
        {
            if (_disposed) return;
            lock (_profileLock)
            {
                _feedStats.Clear();
                _categoryStats.Clear();
                _keywordStats.Clear();
                _authorStats.Clear();
                _effectiveSignalCount = 0.0;
                _meaningfulEventCount = 0;
                _skipEventCount = 0;
                _hydrated = true;
            }
        }

        private void IngestEventInternal(TelemetryEvent ev, DateTime referenceUtc)
        {
            if (string.Equals(ev.SignalOutcome, TelemetrySignalOutcomes.LoadingAbandon, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            double score = Math.Clamp(ev.EngagementScore, -1.0, 1.0);
            bool isSkip = string.Equals(ev.EventType, TelemetryEventTypes.ImpressionSkip, StringComparison.OrdinalIgnoreCase) ||
                          (string.Equals(ev.EventType, TelemetryEventTypes.AgentFeedback, StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(ev.SignalOutcome, TelemetrySignalOutcomes.NegativeSkip, StringComparison.OrdinalIgnoreCase));

            double ageDays = Math.Max(0.0, (referenceUtc - ev.OccurredAtUtc).TotalDays);
            double timeWeight = 0.20 + (0.80 * Math.Pow(2.0, -ageDays / HalfLifeDays));
            double baseWeight = (isSkip ? 0.25 : 1.0) * timeWeight;

            if (!string.IsNullOrWhiteSpace(ev.FeedId))
            {
                UpdateStat(_feedStats, ev.FeedId, score, baseWeight);
            }

            if (!string.IsNullOrWhiteSpace(ev.AiCategory))
            {
                UpdateStat(_categoryStats, ev.AiCategory.Trim(), score, baseWeight);
                if (!string.IsNullOrWhiteSpace(ev.FeedCategory))
                {
                    UpdateStat(_categoryStats, ev.FeedCategory.Trim(), score, baseWeight * 0.50);
                }
            }
            else if (!string.IsNullOrWhiteSpace(ev.FeedCategory))
            {
                UpdateStat(_categoryStats, ev.FeedCategory.Trim(), score, baseWeight);
            }

            if (!string.IsNullOrWhiteSpace(ev.Author) &&
                !string.Equals(ev.Author.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase))
            {
                UpdateStat(_authorStats, ev.Author.Trim(), score, baseWeight);
            }

            if (!string.IsNullOrWhiteSpace(ev.Headline))
            {
                var (unigrams, bigrams) = ExtractHeadlineTokens(ev.Headline);
                int updated = 0;
                for (int i = 0; i < unigrams.Count && updated < 16; i++)
                {
                    UpdateStat(_keywordStats, unigrams[i], score, baseWeight);
                    updated++;
                }
                for (int i = 0; i < bigrams.Count && updated < 16; i++)
                {
                    UpdateStat(_keywordStats, bigrams[i], score, baseWeight * 0.50);
                    updated++;
                }

                if (_keywordStats.Count > MaxKeywordEntries)
                {
                    PruneKeywordStatsLocked();
                }
            }

            if (isSkip)
            {
                _skipEventCount++;
                _effectiveSignalCount += 0.15;
            }
            else
            {
                _meaningfulEventCount++;
                _effectiveSignalCount += 1.0;
            }
        }

        private CandidateScores ScoreCandidateLocked(
            NewsArticle article,
            IReadOnlyDictionary<string, NewsFeed> feedLookup,
            DateTime nowUtc,
            string sessionSeed,
            long timeBucket,
            double wInt,
            double wFresh,
            double wExp)
        {
            string feedCat = string.Empty;
            if (!string.IsNullOrEmpty(article.FeedId) && feedLookup != null && feedLookup.TryGetValue(article.FeedId, out var feed))
            {
                feedCat = feed.Category.ToString();
            }

            string effectiveCategory = feedCat;

            // 1. Freshness score
            double ageHours = Math.Max(0.0, (nowUtc - article.PublishedUtc).TotalHours);
            double freshness = 1.0 / (1.0 + Math.Pow(ageHours / 14.0, 1.15));
            if (article.Priority == 1)
            {
                freshness += 0.08;
            }
            freshness = Math.Clamp(freshness, 0.0, 1.0);

            // 2. Empirical Bayes category, feed, keyword, and author affinities
            double catAff = 0.0;
            double catMass = 0.0;
            if (!string.IsNullOrWhiteSpace(feedCat))
            {
                catAff = GetAffinity(_categoryStats, feedCat, CategoryPrior, out catMass);
            }

            double feedAff = !string.IsNullOrWhiteSpace(article.FeedId)
                ? GetAffinity(_feedStats, article.FeedId, FeedPrior, out double fMass)
                : 0.0;
            double feedMass = !string.IsNullOrWhiteSpace(article.FeedId) && _feedStats.TryGetValue(article.FeedId, out var fStat)
                ? fStat.WeightedMass
                : 0.0;

            var (unigrams, bigrams) = ExtractHeadlineTokens(article.HeadlineOrTitle());
            var unigramSet = new HashSet<string>(unigrams, StringComparer.OrdinalIgnoreCase);

            var kwMagnitudes = new List<(double WeightedAff, double Weight, double Mass)>(8);
            double kwMassSum = 0.0;
            int kwCount = 0;

            for (int i = 0; i < unigrams.Count; i++)
            {
                double aff = GetAffinity(_keywordStats, unigrams[i], KeywordPrior, out double m);
                if (m > 0.0)
                {
                    kwMagnitudes.Add((aff, 1.0, m));
                    kwMassSum += m;
                    kwCount++;
                }
            }

            for (int i = 0; i < bigrams.Count; i++)
            {
                double aff = GetAffinity(_keywordStats, bigrams[i], KeywordPrior, out double m);
                if (m > 0.0)
                {
                    kwMagnitudes.Add((aff, 0.6, m));
                    kwMassSum += m;
                    kwCount++;
                }
            }

            double kwAff = 0.0;
            if (kwMagnitudes.Count > 0)
            {
                kwMagnitudes.Sort((x, y) => Math.Abs(y.WeightedAff).CompareTo(Math.Abs(x.WeightedAff)));
                int take = Math.Min(5, kwMagnitudes.Count);
                double num = 0.0;
                double den = 0.0;
                for (int i = 0; i < take; i++)
                {
                    num += kwMagnitudes[i].WeightedAff * kwMagnitudes[i].Weight;
                    den += kwMagnitudes[i].Weight;
                }
                double rawKw = den > 0.0 ? num / den : 0.0;
                double matchShrink = kwMagnitudes.Count / (kwMagnitudes.Count + 1.5);
                kwAff = rawKw * matchShrink;
            }
            double avgKwMass = kwCount > 0 ? (kwMassSum / kwCount) : 0.0;

            bool hasAuthor = !string.IsNullOrWhiteSpace(article.Author) &&
                             !string.Equals(article.Author.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);
            double rawInterest;
            if (hasAuthor)
            {
                double authorAff = GetAffinity(_authorStats, article.Author.Trim(), AuthorPrior, out _);
                rawInterest = (0.34 * catAff) + (0.34 * kwAff) + (0.24 * feedAff) + (0.08 * authorAff);
            }
            else
            {
                rawInterest = (0.37 * catAff) + (0.37 * kwAff) + (0.26 * feedAff);
            }

            double interestNorm = 0.5 + (0.5 * Math.Tanh(2.0 * rawInterest));

            // 3. UCB-inspired Exploration Score + deterministic session jitter
            double uCat = 1.0 / Math.Sqrt(1.0 + catMass);
            double uKw = 1.0 / Math.Sqrt(1.0 + avgKwMass);
            double uFeed = 1.0 / Math.Sqrt(1.0 + feedMass);
            double uRaw = (0.45 * uCat) + (0.35 * uKw) + (0.20 * uFeed);
            double dislikeMult = rawInterest < -0.25 ? 0.20 : 1.0;
            double jitter = ComputeDeterministicJitter(sessionSeed, timeBucket, article.Id) * 0.12;
            double exploreScore = Math.Clamp((uRaw + jitter) * (0.15 + (0.85 * freshness)) * dislikeMult, 0.0, 1.0);

            double coreScore = (wInt * interestNorm) + (wFresh * freshness) + (wExp * exploreScore);

            return new CandidateScores
            {
                Article = article,
                EffectiveCategory = effectiveCategory,
                UnigramSet = unigramSet,
                RawInterest = rawInterest,
                InterestNorm = interestNorm,
                FreshnessScore = freshness,
                ExploreScore = exploreScore,
                CoreScore = coreScore
            };
        }

        private static List<RankedArticleResult> ComposeBalancedSlice(
            List<CandidateScores> pool,
            double maturity,
            string balanceMode,
            bool enableDiversityGuard)
        {
            var output = new List<RankedArticleResult>(pool.Count);
            if (pool.Count == 0) return output;

            bool isMature = maturity >= 0.35;
            string[] pattern = GetSlotPattern(isMature, balanceMode);

            var remaining = new List<CandidateScores>(pool);
            var picked = new List<CandidateScores>(Math.Min(MaxComposedSlots, pool.Count));

            int slotsToCompose = Math.Min(MaxComposedSlots, pool.Count);
            for (int slotIdx = 0; slotIdx < slotsToCompose && remaining.Count > 0; slotIdx++)
            {
                string desiredBucket = pattern[slotIdx % pattern.Length];
                int bestIdx = SelectBestCandidateForSlot(remaining, picked, desiredBucket, enableDiversityGuard);
                var chosen = remaining[bestIdx];
                remaining.RemoveAt(bestIdx);
                picked.Add(chosen);
                output.Add(ToResult(chosen, desiredBucket));
            }

            if (remaining.Count > 0)
            {
                remaining.Sort((a, b) =>
                {
                    int cmp = b.CoreScore.CompareTo(a.CoreScore);
                    return cmp != 0 ? cmp : b.Article.PublishedUtc.CompareTo(a.Article.PublishedUtc);
                });
                for (int i = 0; i < remaining.Count; i++)
                {
                    output.Add(ToResult(remaining[i], RecommendationBuckets.Core));
                }
            }

            return output;
        }

        private static string[] GetSlotPattern(bool isMature, string balanceMode)
        {
            if (string.Equals(balanceMode, RecommendationBalanceModes.Focused, StringComparison.OrdinalIgnoreCase))
            {
                return isMature
                    ? new[]
                    {
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Filler,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Explore
                    }
                    : new[]
                    {
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Explore,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Filler
                    };
            }

            if (string.Equals(balanceMode, RecommendationBalanceModes.Exploratory, StringComparison.OrdinalIgnoreCase))
            {
                return isMature
                    ? new[]
                    {
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Filler,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Explore
                    }
                    : new[]
                    {
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Explore,
                        RecommendationBuckets.Core,
                        RecommendationBuckets.Filler
                    };
            }

            return isMature
                ? new[]
                {
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Filler,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Explore
                }
                : new[]
                {
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Explore,
                    RecommendationBuckets.Core,
                    RecommendationBuckets.Filler
                };
        }

        private static int SelectBestCandidateForSlot(
            List<CandidateScores> remaining,
            List<CandidateScores> picked,
            string slotBucket,
            bool enableDiversityGuard)
        {
            int pickedCount = picked.Count;
            string? prevFeed1 = pickedCount >= 1 ? picked[pickedCount - 1].Article.FeedId : null;
            string? prevFeed2 = pickedCount >= 2 ? picked[pickedCount - 2].Article.FeedId : null;
            string? prevCat1 = pickedCount >= 1 ? picked[pickedCount - 1].EffectiveCategory : null;
            string? prevCat2 = pickedCount >= 2 ? picked[pickedCount - 2].EffectiveCategory : null;

            int windowStart = Math.Max(0, pickedCount - 8);
            int dupWindowStart = Math.Max(0, pickedCount - 6);

            bool hasNonDisliked = false;
            if (slotBucket == RecommendationBuckets.Filler || slotBucket == RecommendationBuckets.Explore)
            {
                double threshold = slotBucket == RecommendationBuckets.Filler ? -0.15 : -0.25;
                for (int i = 0; i < remaining.Count; i++)
                {
                    if (remaining[i].RawInterest >= threshold)
                    {
                        hasNonDisliked = true;
                        break;
                    }
                }
            }

            int bestIdx = 0;
            double bestObjective = double.NegativeInfinity;

            for (int i = 0; i < remaining.Count; i++)
            {
                var c = remaining[i];

                // Diversity & repetition adjustment
                double diversityAdj = 0.0;
                string feedId = c.Article.FeedId ?? string.Empty;
                if (enableDiversityGuard && !string.IsNullOrEmpty(feedId))
                {
                    if (string.Equals(feedId, prevFeed1, StringComparison.OrdinalIgnoreCase))
                    {
                        diversityAdj -= string.Equals(feedId, prevFeed2, StringComparison.OrdinalIgnoreCase) ? 0.60 : 0.22;
                    }

                    int recentFeedCount = 0;
                    for (int k = windowStart; k < pickedCount; k++)
                    {
                        if (string.Equals(picked[k].Article.FeedId, feedId, StringComparison.OrdinalIgnoreCase))
                        {
                            recentFeedCount++;
                        }
                    }
                    diversityAdj -= 0.045 * recentFeedCount;
                }

                string cat = c.EffectiveCategory;
                int recentCatCount = 0;
                if (!string.IsNullOrEmpty(cat))
                {
                    if (enableDiversityGuard &&
                        string.Equals(cat, prevCat1, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(cat, prevCat2, StringComparison.OrdinalIgnoreCase))
                    {
                        diversityAdj -= 0.18;
                    }
                    for (int k = windowStart; k < pickedCount; k++)
                    {
                        if (string.Equals(picked[k].EffectiveCategory, cat, StringComparison.OrdinalIgnoreCase))
                        {
                            recentCatCount++;
                        }
                    }
                }

                // Near-duplicate headline suppression (Jaccard overlap >= 0.45 against last 6 picks)
                if (enableDiversityGuard && c.UnigramSet.Count > 0)
                {
                    for (int k = dupWindowStart; k < pickedCount; k++)
                    {
                        if (ComputeJaccard(c.UnigramSet, picked[k].UnigramSet) >= 0.45)
                        {
                            diversityAdj -= 0.35;
                            break;
                        }
                    }
                }

                double objective;
                if (slotBucket == RecommendationBuckets.Filler)
                {
                    double catVariety = string.IsNullOrEmpty(cat)
                        ? 0.4
                        : (!string.Equals(cat, prevCat1, StringComparison.OrdinalIgnoreCase) ? 1.0 : 0.0) * (1.0 / (1.0 + recentCatCount));
                    double dislikePenalty = (hasNonDisliked && c.RawInterest < -0.15) ? -0.50 : 0.0;
                    objective = (0.50 * c.FreshnessScore) + (0.28 * c.InterestNorm) + (0.22 * catVariety) + diversityAdj + dislikePenalty;
                }
                else if (slotBucket == RecommendationBuckets.Explore)
                {
                    double catVariety = string.IsNullOrEmpty(cat)
                        ? 0.5
                        : 1.0 / (1.0 + recentCatCount);
                    double dislikePenalty = (hasNonDisliked && c.RawInterest < -0.25) ? -0.55 : 0.0;
                    objective = c.ExploreScore + (0.20 * catVariety) + diversityAdj + dislikePenalty;
                }
                else
                {
                    objective = c.CoreScore + diversityAdj;
                }

                if (objective > bestObjective)
                {
                    bestObjective = objective;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        private static double ComputeJaccard(HashSet<string> a, HashSet<string> b)
        {
            if (a.Count == 0 || b.Count == 0) return 0.0;

            int intersection = 0;
            HashSet<string> smaller = a.Count <= b.Count ? a : b;
            HashSet<string> larger = ReferenceEquals(smaller, a) ? b : a;

            foreach (string token in smaller)
            {
                if (larger.Contains(token)) intersection++;
            }

            int union = a.Count + b.Count - intersection;
            return union > 0 ? (double)intersection / union : 0.0;
        }

        public static (List<string> Unigrams, List<string> Bigrams) ExtractHeadlineTokens(string? headline)
        {
            var unigrams = new List<string>();
            var bigrams = new List<string>();
            if (string.IsNullOrWhiteSpace(headline)) return (unigrams, bigrams);

            int len = headline.Length;
            int i = 0;
            while (i < len)
            {
                while (i < len && !char.IsLetterOrDigit(headline[i])) i++;
                if (i >= len) break;

                int start = i;
                while (i < len && char.IsLetterOrDigit(headline[i])) i++;
                int tokLen = i - start;

                string raw = headline.Substring(start, tokLen);
                if (tokLen < 2) continue;
                if (tokLen == 2 && !TwoCharAcronyms.Contains(raw)) continue;

                string normalized = NormalizeToken(raw);
                if (Stopwords.Contains(normalized)) continue;

                unigrams.Add(normalized);
            }

            int maxBigrams = Math.Min(10, Math.Max(0, unigrams.Count - 1));
            for (int b = 0; b < maxBigrams; b++)
            {
                bigrams.Add(unigrams[b] + "_" + unigrams[b + 1]);
            }

            return (unigrams, bigrams);
        }

        private static string NormalizeToken(string raw)
        {
            if (raw.IndexOf('İ') >= 0 || raw.IndexOf('I') >= 0)
            {
                Span<char> buf = raw.Length <= 64 ? stackalloc char[raw.Length] : new char[raw.Length];
                for (int i = 0; i < raw.Length; i++)
                {
                    char ch = raw[i];
                    buf[i] = ch == 'İ' || ch == 'I' ? 'i' : char.ToLowerInvariant(ch);
                }
                return new string(buf);
            }
            return raw.ToLowerInvariant();
        }

        private static double ComputeDeterministicJitter(string sessionSeed, long timeBucket, string articleId)
        {
            ulong hash = 14695981039346656037UL;
            hash = MixStringFnv1a(hash, sessionSeed);
            hash = MixInt64Fnv1a(hash, timeBucket);
            hash = MixStringFnv1a(hash, articleId ?? string.Empty);

            // Map top 32 bits to [0.0, 1.0]
            uint upper = (uint)(hash >> 32);
            return upper / (double)uint.MaxValue;
        }

        private static ulong MixStringFnv1a(ulong hash, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 1099511628211UL;
            }
            return hash;
        }

        private static ulong MixInt64Fnv1a(ulong hash, long val)
        {
            unchecked
            {
                ulong u = (ulong)val;
                for (int b = 0; b < 8; b++)
                {
                    hash ^= (byte)(u >> (b * 8));
                    hash *= 1099511628211UL;
                }
            }
            return hash;
        }

        private static double ComputeMaturity(double effectiveSignalCount)
        {
            return 1.0 - Math.Exp(-Math.Max(0.0, effectiveSignalCount) / 18.0);
        }

        private static double GetAffinity(
            Dictionary<string, FeatureStat> stats,
            string key,
            double prior,
            out double mass)
        {
            if (string.IsNullOrWhiteSpace(key) || !stats.TryGetValue(key, out var stat))
            {
                mass = 0.0;
                return 0.0;
            }
            mass = stat.WeightedMass;
            return stat.WeightedScoreSum / (stat.WeightedMass + prior);
        }

        private static void UpdateStat(Dictionary<string, FeatureStat> stats, string key, double score, double weight)
        {
            if (string.IsNullOrWhiteSpace(key) || weight <= 0.0) return;

            if (stats.TryGetValue(key, out var existing))
            {
                existing.WeightedScoreSum += score * weight;
                existing.WeightedMass += weight;
                existing.Count++;
                stats[key] = existing;
            }
            else
            {
                stats[key] = new FeatureStat
                {
                    WeightedScoreSum = score * weight,
                    WeightedMass = weight,
                    Count = 1
                };
            }
        }

        private void PruneKeywordStatsLocked()
        {
            if (_keywordStats.Count <= PruneTargetKeywords) return;

            var survivors = _keywordStats
                .OrderByDescending(kv => kv.Value.WeightedMass)
                .Take(PruneTargetKeywords)
                .ToList();

            _keywordStats.Clear();
            foreach (var kv in survivors)
            {
                _keywordStats[kv.Key] = kv.Value;
            }
        }

        private static RankedArticleResult ToResult(CandidateScores c, string bucket)
        {
            return new RankedArticleResult
            {
                Article = c.Article,
                CoreScore = Math.Round(c.CoreScore, 4),
                InterestScore = Math.Round(c.InterestNorm, 4),
                FreshnessScore = Math.Round(c.FreshnessScore, 4),
                ExploreScore = Math.Round(c.ExploreScore, 4),
                Bucket = bucket
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_telemetryService != null)
            {
                _telemetryService.EventRecorded -= OnTelemetryEventRecorded;
                _telemetryService.TelemetryCleared -= OnTelemetryCleared;
            }
        }

        private struct FeatureStat
        {
            public double WeightedScoreSum;
            public double WeightedMass;
            public int Count;
        }

        private sealed class CandidateScores
        {
            public NewsArticle Article { get; init; } = null!;
            public string EffectiveCategory { get; init; } = string.Empty;
            public HashSet<string> UnigramSet { get; init; } = null!;
            public double RawInterest { get; init; }
            public double InterestNorm { get; init; }
            public double FreshnessScore { get; init; }
            public double ExploreScore { get; init; }
            public double CoreScore { get; init; }

            public CandidateScores WithCoreScore(double newCoreScore) => new CandidateScores
            {
                Article = Article,
                EffectiveCategory = EffectiveCategory,
                UnigramSet = UnigramSet,
                RawInterest = RawInterest,
                InterestNorm = InterestNorm,
                FreshnessScore = FreshnessScore,
                ExploreScore = ExploreScore,
                CoreScore = newCoreScore
            };
        }
    }

    internal static class NewsArticleTitleExtension
    {
        public static string HeadlineOrTitle(this NewsArticle article) => article.Title ?? string.Empty;
    }
}
