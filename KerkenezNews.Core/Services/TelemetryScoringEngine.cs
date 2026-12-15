using System;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    /// <summary>
    /// Pure, deterministic implicit signal normalization and engagement scoring engine.
    /// Converts noisy raw UI activity into calibrated training signals for future ranking algorithms.
    /// </summary>
    public static class TelemetryScoringEngine
    {
        public const long MinMeaningfulDwellMs = 500;
        public const double BaseBounceThresholdMs = 3000.0;
        public const double ScrollWeightWithSummary = 0.08;
        public const double ScrollWeightWithoutSummary = 0.18;

        public static int CountWords(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;

            int count = 0;
            bool inWord = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsWhiteSpace(text[i]))
                {
                    inWord = false;
                }
                else if (!inWord)
                {
                    inWord = true;
                    count++;
                }
            }
            return count;
        }

        public static bool HasAnyExplicitAction(TelemetryActionSignals? actions, TelemetryAskMoreMetrics? askMore)
        {
            if (askMore != null && (askMore.Opened || askMore.QuestionCount > 0 || askMore.AnswerCopied || askMore.LinkClickedCount > 0))
            {
                return true;
            }
            if (actions == null) return false;

            return actions.Bookmarked
                || actions.Unbookmarked
                || actions.OpenedInBrowser
                || actions.ExternalLinkClicks > 0
                || actions.SummaryCopied
                || actions.ManualSummaryRequested
                || actions.MarkedUnreadManually;
        }

        public static bool HasPositiveAction(TelemetryActionSignals? actions, TelemetryAskMoreMetrics? askMore)
        {
            if (askMore != null && (askMore.QuestionCount > 0 || askMore.AnswerCopied || askMore.LinkClickedCount > 0))
            {
                return true;
            }
            if (actions == null) return false;

            return actions.Bookmarked
                || actions.OpenedInBrowser
                || actions.ExternalLinkClicks > 0
                || actions.SummaryCopied
                || actions.ManualSummaryRequested;
        }

        public static bool ShouldDiscardAsNoise(long activeDwellMs, TelemetryActionSignals? actions, TelemetryAskMoreMetrics? askMore)
        {
            return activeDwellMs < MinMeaningfulDwellMs && !HasAnyExplicitAction(actions, askMore);
        }

        public static double ComputeExpectedReadSeconds(int bodyWordCount, int summaryWordCount, bool wasSummaryVisible)
        {
            double bodyExpected = Math.Clamp(Math.Max(8.0, (bodyWordCount / 220.0) * 60.0), 8.0, 240.0);
            if (!wasSummaryVisible || summaryWordCount <= 0)
            {
                return Math.Round(bodyExpected, 2);
            }

            double summaryExpected = Math.Clamp(Math.Max(8.0, (summaryWordCount / 180.0) * 60.0), 8.0, 60.0);
            double adapted = Math.Min(bodyExpected, Math.Max(14.0, summaryExpected * 1.45));
            return Math.Round(adapted, 2);
        }

        public static double ComputeNormalizedDwell(long activeDwellMs, double expectedReadSeconds)
        {
            if (activeDwellMs <= 0 || expectedReadSeconds <= 0) return 0.0;
            double activeSec = activeDwellMs / 1000.0;
            double norm = Math.Log(1.0 + activeSec) / Math.Log(1.0 + expectedReadSeconds);
            return Math.Round(Math.Clamp(norm, 0.0, 1.0), 4);
        }

        public static double ComputeBounceThresholdMs(int bodyWordCount, bool wasSummaryVisible)
        {
            if (!wasSummaryVisible && bodyWordCount > 0 && bodyWordCount < 45)
            {
                return 1600.0;
            }
            return BaseBounceThresholdMs;
        }

        public static bool ComputeScrollCompletion(
            bool isBodyScrollable,
            double maxScrollDepth,
            long activeDwellMs,
            int bodyWordCount,
            double expectedReadSeconds)
        {
            if (!isBodyScrollable || maxScrollDepth < 0.75) return false;
            double minSecForScroll = Math.Min(15.0, Math.Max(4.0, expectedReadSeconds * 0.25));
            if (bodyWordCount > 0 && bodyWordCount < 80)
            {
                minSecForScroll = Math.Min(minSecForScroll, 3.0);
            }
            return (activeDwellMs / 1000.0) >= minSecForScroll;
        }

        public static void EvaluateArticleInteraction(TelemetryEvent ev)
        {
            if (ev == null) throw new ArgumentNullException(nameof(ev));

            var dwell = ev.Dwell ??= new TelemetryDwellMetrics();
            var scroll = ev.Scroll ??= new TelemetryScrollMetrics();
            var actions = ev.Actions ??= new TelemetryActionSignals();
            var askMore = ev.AskMore ??= new TelemetryAskMoreMetrics();

            double expectedSec = ComputeExpectedReadSeconds(dwell.BodyWordCount, dwell.SummaryWordCount, dwell.WasSummaryVisible);
            double normalizedDwell = ComputeNormalizedDwell(dwell.ActiveDwellMs, expectedSec);
            double scrollWeight = dwell.WasSummaryVisible ? ScrollWeightWithSummary : ScrollWeightWithoutSummary;
            bool scrollCompletion = ComputeScrollCompletion(scroll.IsBodyScrollable, scroll.MaxScrollDepth, dwell.ActiveDwellMs, dwell.BodyWordCount, expectedSec);

            dwell.ExpectedReadSeconds = expectedSec;
            dwell.NormalizedDwell = normalizedDwell;
            scroll.EffectiveScrollWeight = scrollWeight;
            scroll.ScrollCompletion = scrollCompletion;
            scroll.MaxScrollDepth = Math.Round(Math.Clamp(scroll.MaxScrollDepth, 0.0, 1.0), 4);

            bool hasPositive = HasPositiveAction(actions, askMore);

            // 1. User left while web article extraction was still pending and took no positive action -> neutral abandon, not negative.
            if (dwell.LeftWhileLoading && !hasPositive && !actions.Unbookmarked)
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.LoadingAbandon;
                ev.EngagementScore = 0.0;
                return;
            }

            // 2. Explicit negative unbookmark without positive actions
            if (actions.Unbookmarked && !actions.Bookmarked && !hasPositive && normalizedDwell < 0.25)
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.NegativeExplicit;
                ev.EngagementScore = -0.25;
                return;
            }

            // 3. Quick bounce: stayed >= 500ms (above raw noise) but below bounce threshold without any positive action
            double bounceThresholdMs = ComputeBounceThresholdMs(dwell.BodyWordCount, dwell.WasSummaryVisible);
            if (!hasPositive && dwell.ActiveDwellMs >= MinMeaningfulDwellMs && dwell.ActiveDwellMs < bounceThresholdMs)
            {
                double ratio = Math.Clamp(
                    (dwell.ActiveDwellMs - MinMeaningfulDwellMs) / Math.Max(1.0, bounceThresholdMs - MinMeaningfulDwellMs),
                    0.0,
                    1.0);
                double bounceScore = -0.65 + (0.30 * ratio); // [-0.65, -0.35]
                if (actions.MarkedUnreadManually)
                {
                    bounceScore = Math.Max(-0.80, bounceScore - 0.10);
                }

                ev.SignalOutcome = TelemetrySignalOutcomes.QuickBounce;
                ev.EngagementScore = Math.Round(bounceScore, 4);
                return;
            }

            // 4. Positive / strong-positive / neutral engagement scoring
            double dwellWeight = dwell.WasSummaryVisible ? 0.50 : 0.45;
            double score = normalizedDwell * dwellWeight;

            // Intentionally low-weight scroll signal (only meaningful when body is scrollable)
            if (scroll.IsBodyScrollable && scroll.MaxScrollDepth > 0.0)
            {
                double scrollTerm = scroll.MaxScrollDepth * scrollWeight;
                if (scrollCompletion)
                {
                    scrollTerm += dwell.WasSummaryVisible ? 0.02 : 0.04;
                }
                score += Math.Min(scrollWeight + 0.04, scrollTerm);
            }
            if (scroll.SummaryInteracted)
            {
                score += 0.03;
            }

            // High-signal Ask More LLM engagement
            if (askMore.QuestionCount > 0)
            {
                score += 0.35 + (0.12 * Math.Min(askMore.QuestionCount - 1, 3));
                if (askMore.ChatModeEntered) score += 0.10;
                if (askMore.AnswerCopied) score += 0.08;
                if (askMore.LinkClickedCount > 0) score += 0.06 * Math.Min(askMore.LinkClickedCount, 2);
                if (askMore.RetryCount > 0) score += 0.05;
            }
            else if (askMore.Opened)
            {
                score += 0.05;
            }

            // Explicit reader actions
            if (actions.Bookmarked) score += 0.35;
            if (actions.Unbookmarked && !actions.Bookmarked) score -= 0.25;
            if (actions.OpenedInBrowser) score += 0.30;
            if (actions.ExternalLinkClicks > 0) score += 0.15 * Math.Min(actions.ExternalLinkClicks, 2);
            if (actions.SummaryCopied) score += 0.12;
            if (actions.ManualSummaryRequested) score += 0.08;
            if (actions.MarkedUnreadManually && !hasPositive) score -= 0.15;

            score = Math.Round(Math.Clamp(score, -1.0, 1.0), 4);
            ev.EngagementScore = score;

            if (score >= 0.65 || askMore.QuestionCount >= 2 || (askMore.QuestionCount >= 1 && (actions.Bookmarked || actions.OpenedInBrowser || askMore.ChatModeEntered)))
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.StrongPositive;
            }
            else if (score >= 0.22 || hasPositive)
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.Positive;
            }
            else if (score <= -0.15)
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.NegativeExplicit;
            }
            else
            {
                ev.SignalOutcome = TelemetrySignalOutcomes.NeutralSkim;
            }
        }

        public static double ScoreImpressionSkip(string skipReason)
        {
            return skipReason switch
            {
                TelemetrySkipReasons.ClickedSibling => -0.20,
                TelemetrySkipReasons.ScrolledPast => -0.15,
                TelemetrySkipReasons.BulkMarkedRead => -0.12,
                _ => -0.15
            };
        }

        public static (string Outcome, double Score) EvaluateDetachedAskMore(TelemetryAskMoreMetrics askMore, long askMoreDwellMs)
        {
            if (askMore == null) return (TelemetrySignalOutcomes.NeutralSkim, 0.0);

            double score = 0.0;
            if (askMore.QuestionCount > 0)
            {
                score += 0.35 + (0.12 * Math.Min(askMore.QuestionCount - 1, 3));
            }
            if (askMore.ChatModeEntered) score += 0.10;
            if (askMore.AnswerCopied) score += 0.08;
            if (askMore.LinkClickedCount > 0) score += 0.06 * Math.Min(askMore.LinkClickedCount, 2);
            if (askMore.RetryCount > 0) score += 0.05;
            if (askMoreDwellMs > 0)
            {
                score += ComputeNormalizedDwell(askMoreDwellMs, 45.0) * 0.20;
            }

            score = Math.Round(Math.Clamp(score, 0.0, 1.0), 4);
            string outcome = score >= 0.60 ? TelemetrySignalOutcomes.StrongPositive :
                             score >= 0.20 ? TelemetrySignalOutcomes.Positive :
                             TelemetrySignalOutcomes.NeutralSkim;
            return (outcome, score);
        }

        public static (string Outcome, double Score) EvaluateExplicitAction(string explicitAction)
        {
            return explicitAction switch
            {
                TelemetryExplicitActions.SavedOpenBrowser => (TelemetrySignalOutcomes.Positive, 0.40),
                TelemetryExplicitActions.SavedUnbookmark => (TelemetrySignalOutcomes.NegativeExplicit, -0.25),
                TelemetryExplicitActions.FeedAdded => (TelemetrySignalOutcomes.Positive, 0.40),
                TelemetryExplicitActions.FeedResumed => (TelemetrySignalOutcomes.Positive, 0.25),
                TelemetryExplicitActions.FeedPaused => (TelemetrySignalOutcomes.NegativeExplicit, -0.30),
                TelemetryExplicitActions.FeedRemoved => (TelemetrySignalOutcomes.NegativeExplicit, -0.60),
                _ => (TelemetrySignalOutcomes.NeutralSkim, 0.0)
            };
        }
    }
}
