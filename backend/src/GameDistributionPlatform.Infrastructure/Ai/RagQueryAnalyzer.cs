using System.Globalization;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Analyzes Vietnamese (accented & unaccented) and English user queries to extract
/// structured RAG metadata filters (DocType, canonical genre keys, VND price bounds,
/// CategoryOverview exclusion, and catalog listing intent).
/// </summary>
public static partial class RagQueryAnalyzer
{
    public static RagQueryFilter Analyze(string question, RagAccessGroup accessGroup = RagAccessGroup.Public)
    {
        if (string.IsNullOrWhiteSpace(question))
            return new RagQueryFilter(MaxAccessGroup: accessGroup);

        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        if (folded.Length == 0)
            return new RagQueryFilter(MaxAccessGroup: accessGroup);

        var isEnglish = AiIntentClassifier.DetectResponseLanguage(question) == AiLanguage.English;
        var matchedKeys = new List<string>();
        var matchedLabels = new List<string>();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in BilingualGenreTaxonomy.Entries)
        {
            if (MatchesGenre(folded, entry) && seenKeys.Add(entry.CanonicalKey))
            {
                matchedKeys.Add(entry.CanonicalKey);
                matchedLabels.Add(BilingualGenreTaxonomy.GetDisplayLabel(entry.CanonicalKey, isEnglish));
            }
        }

        var isPolicyQuery = PolicyOrGuideCuePattern().IsMatch(folded);
        var (minPrice, maxPrice) = ExtractPriceBounds(folded, matchedKeys.Count > 0, isPolicyQuery);
        var hasCategoryOrPrice = matchedKeys.Count > 0 || minPrice.HasValue || maxPrice.HasValue;
        var isCategoryOverviewQuery = !hasCategoryOrPrice && CategoryOverviewPattern().IsMatch(folded);
        var hasExplicitGameRequest = ExplicitGameRequestPattern().IsMatch(folded);
        var isMixedGameAndPolicy = isPolicyQuery && (hasCategoryOrPrice || hasExplicitGameRequest);

        RagDocType? docType = null;
        var excludeCategoryOverview = false;
        var isExplicitListing = false;

        if (hasCategoryOrPrice)
        {
            docType = RagDocType.Game;
            excludeCategoryOverview = true;
            isExplicitListing =
                minPrice.HasValue ||
                maxPrice.HasValue ||
                ExplicitCatalogListingPattern().IsMatch(folded) ||
                ExplicitGenrePresencePattern().IsMatch(folded);
        }
        else if (isMixedGameAndPolicy)
        {
            docType = RagDocType.Game;
            excludeCategoryOverview = true;
            isExplicitListing = true;
        }
        else if (!isCategoryOverviewQuery && GameSpecificCuePattern().IsMatch(folded))
        {
            // Prevent the static "Thể loại game trong Store" chunk from polluting normal game searches
            excludeCategoryOverview = true;
        }

        return new RagQueryFilter(
            DocType: docType,
            Categories: matchedKeys,
            RequestedCategoryLabels: matchedLabels,
            MinPriceVnd: minPrice,
            MaxPriceVnd: maxPrice,
            ExcludeCategoryOverview: excludeCategoryOverview,
            IsExplicitCatalogListing: isExplicitListing,
            MaxAccessGroup: accessGroup,
            IsMixedGameAndPolicyQuery: isMixedGameAndPolicy);
    }

    public static bool IsCategoryOverviewQuestion(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        if (folded.Length == 0) return false;
        foreach (var entry in BilingualGenreTaxonomy.Entries)
        {
            if (MatchesGenre(folded, entry))
                return false;
        }
        return CategoryOverviewPattern().IsMatch(folded);
    }

    public static bool IsPolicyOrGuideQuery(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        return folded.Length > 0 && PolicyOrGuideCuePattern().IsMatch(folded);
    }

    /// <summary>
    /// Returns true for queries mentioning hardware/consoles/physical discs or explicit external/nonexistent game titles
    /// where a Live Store Snapshot MUST NEVER be attached (anti-hallucination guard).
    /// </summary>
    public static bool IsUnsupportedHardwareQuery(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        return folded.Length > 0 && UnsupportedHardwarePattern().IsMatch(folded);
    }

    public static bool HasNonStoreHardwareOrSpecificExternalTitle(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        if (folded.Length == 0) return false;

        if (UnsupportedHardwarePattern().IsMatch(folded))
            return true;

        if (KnownExternalNonStoreTitlePattern().IsMatch(folded))
            return true;

        return false;
    }

    /// <summary>
    /// Identifies open-ended, valid GameVault-domain queries (mood/budget game recommendations,
    /// store highlights/overview, new-player end-to-end buying consultations) that benefit from
    /// Verified Live Store Snapshot grounding without ever triggering for external titles, hardware,
    /// or nonsensical out-of-domain queries.
    /// </summary>
    public static bool IsOpenInDomainStoreQuery(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        if (folded.Length == 0) return false;

        if (HasNonStoreHardwareOrSpecificExternalTitle(question))
            return false;

        return OpenGameRecommendationPattern().IsMatch(folded) ||
               BroadStoreOverviewPattern().IsMatch(folded) ||
               NewPlayerConsultationPattern().IsMatch(folded);
    }

    public static bool IsBroadStoreOverviewQuery(string question)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        if (folded.Length == 0 || HasNonStoreHardwareOrSpecificExternalTitle(question))
            return false;

        return BroadStoreOverviewPattern().IsMatch(folded) ||
               NewPlayerConsultationPattern().IsMatch(folded);
    }

    private static bool MatchesGenre(string folded, BilingualGenreTaxonomy.GenreEntry entry)
    {
        foreach (var alias in entry.FoldedAliases)
        {
            // Avoid matching generic "toc do" unless accompanied by racing/driving/game context
            if (alias == "toc do" && !RacingContextCuePattern().IsMatch(folded))
                continue;

            if (AiContextResolver.ContainsWholePhrase(folded, alias))
                return true;
        }
        return false;
    }

    private static (decimal? MinPrice, decimal? MaxPrice) ExtractPriceBounds(string folded, bool hasGenre, bool isPolicyQuery)
    {
        // Prevent policy/wallet/refund amounts (e.g., "nạp 50 triệu", "hạn mức 20 triệu", "tối thiểu 10k")
        // from being misinterpreted as game catalog price filters.
        if (isPolicyQuery && !hasGenre && !GamePricePairingPattern().IsMatch(folded))
            return (null, null);

        decimal? min = null;
        decimal? max = null;

        // 1. Explicit range: "tu 100k den 300k", "100k - 300k", "between 100k and 300k"
        var rangeMatch = PriceRangePattern().Match(folded);
        if (rangeMatch.Success && !IsPrecededByPolicyAmountCue(folded, rangeMatch.Index))
        {
            var rawMin = rangeMatch.Groups["min"].Value;
            var rawMax = rangeMatch.Groups["max"].Value;
            var minUnit = rangeMatch.Groups["minUnit"].Value;
            var maxUnit = rangeMatch.Groups["maxUnit"].Value;
            var trailing = folded[(rangeMatch.Index + rangeMatch.Length)..];

            if (!StartsWithNonCurrencyUnit(trailing))
            {
                // Require explicit money unit OR explicit "gia/price" cue (avoids "10 den 500 ky tu")
                var hasUnit = !string.IsNullOrEmpty(minUnit) || !string.IsNullOrEmpty(maxUnit);
                var hasPriceCue = PriceCuePattern().IsMatch(folded);
                var parsedMin = ParseVndAmount(rawMin, string.IsNullOrEmpty(minUnit) ? maxUnit : minUnit);
                var parsedMax = ParseVndAmount(rawMax, maxUnit);

                if (parsedMin.HasValue && parsedMax.HasValue &&
                    (hasUnit || parsedMin.Value >= 10_000m || parsedMax.Value >= 10_000m ||
                     (hasPriceCue && (parsedMin.Value >= 1000m || parsedMax.Value >= 1000m))))
                {
                    min = Math.Min(parsedMin.Value, parsedMax.Value);
                    max = Math.Max(parsedMin.Value, parsedMax.Value);
                    return (min, max);
                }
            }
        }

        // 2. Upper bound: "duoi 200k", "khong qua 150.000", "under 200k", "below 100,000", "<= 100k"
        var maxMatch = MaxPricePattern().Match(folded);
        if (maxMatch.Success && !IsPrecededByPolicyAmountCue(folded, maxMatch.Index))
        {
            var raw = maxMatch.Groups["val"].Value;
            var unit = maxMatch.Groups["unit"].Value;
            var trailing = folded[(maxMatch.Index + maxMatch.Length)..];
            if (!StartsWithNonCurrencyUnit(trailing))
            {
                var parsed = ParseVndAmount(raw, unit);
                var hasUnit = !string.IsNullOrEmpty(unit);
                var hasPriceCue = PriceCuePattern().IsMatch(folded);
                if (parsed.HasValue && (hasUnit || parsed.Value >= 10_000m || (hasPriceCue && parsed.Value >= 1000m)))
                    max = parsed.Value;
            }
        }

        // 3. Lower bound: "tren 100k", "tu 200k tro len", "above 100k", "over 100,000", ">= 100k"
        var minMatch = MinPricePattern().Match(folded);
        if (minMatch.Success && !IsPrecededByPolicyAmountCue(folded, minMatch.Index))
        {
            var raw = minMatch.Groups["val"].Value;
            var unit = minMatch.Groups["unit"].Value;
            var trailing = folded[(minMatch.Index + minMatch.Length)..];
            if (!StartsWithNonCurrencyUnit(trailing))
            {
                var parsed = ParseVndAmount(raw, unit);
                var hasUnit = !string.IsNullOrEmpty(unit);
                var hasPriceCue = PriceCuePattern().IsMatch(folded);
                if (parsed.HasValue && (hasUnit || parsed.Value >= 10_000m || (hasPriceCue && parsed.Value >= 1000m)))
                    min = parsed.Value;
            }
        }

        // 4. Genre + free qualifier: "game kinh di mien phi", "free rpg games"
        if (hasGenre && !min.HasValue && !max.HasValue &&
            FreeQualifierPattern().IsMatch(folded) &&
            !NegatedFreePattern().IsMatch(folded))
        {
            min = 0m;
            max = 0m;
        }

        return (min, max);
    }

    private static bool IsPrecededByPolicyAmountCue(string folded, int matchIndex)
    {
        if (matchIndex <= 0)
            return false;

        var start = Math.Max(0, matchIndex - 32);
        var prefix = folded[start..matchIndex];
        return PolicyAmountPrefixCuePattern().IsMatch(prefix);
    }

    private static decimal? ParseVndAmount(string rawNumber, string rawUnit)
    {
        if (string.IsNullOrWhiteSpace(rawNumber))
            return null;

        var trimmed = rawNumber.Trim();
        var unit = rawUnit.Trim().ToLowerInvariant();

        // Determine multiplier from unit
        decimal multiplier = unit switch
        {
            "k" or "nghin" or "ngan" => 1_000m,
            "tr" or "trieu" => 1_000_000m,
            _ => 1m
        };

        string normalized;
        if (multiplier > 1m)
        {
            // "1,5tr" or "1.5k" -> decimal separator
            normalized = trimmed.Replace(',', '.');
        }
        else if (ThousandsSeparatedPattern().IsMatch(trimmed))
        {
            // "200.000" or "1,500,000" -> thousands separators
            normalized = trimmed.Replace(".", string.Empty, StringComparison.Ordinal)
                .Replace(",", string.Empty, StringComparison.Ordinal);
        }
        else
        {
            normalized = trimmed.Replace(',', '.');
        }

        if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value < 0)
            return null;

        return Math.Round(value * multiplier, 0);
    }

    private static bool StartsWithNonCurrencyUnit(string trailing) =>
        !string.IsNullOrWhiteSpace(trailing) && NonCurrencyUnitPrefixPattern().IsMatch(trailing);

    [GeneratedRegex(@"^\s*(?:ky\s+tu|chu|ngay|gio|phut|giay|sao|gb|mb|tb|fps|hz|so|luot|nguoi|game|tro\s+choi|nam|thang|tuan|lan|muc|trang|diem|characters?|chars?|days?|hours?|minutes?|stars?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NonCurrencyUnitPrefixPattern();

    [GeneratedRegex(@"(?:(?<!danh\s)\bgia\b|\b(?:tien|vnd|dong|price|cost|budget)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex PriceCuePattern();

    [GeneratedRegex(@"^\d{1,3}(?:[.,]\d{3})+$", RegexOptions.CultureInvariant)]
    private static partial Regex ThousandsSeparatedPattern();

    [GeneratedRegex(@"(?:(?:tu|from|between)\s+(?<min>\d+(?:[.,]\d+)?)\s*(?:(?<minUnit>trieu|tr|nghin|ngan|k|d|vnd|dong)\b)?\s*(?:den|toi|to|and|-|–)\s*(?<max>\d+(?:[.,]\d+)?)\s*(?:(?<maxUnit>trieu|tr|nghin|ngan|k|d|vnd|dong)\b)?)", RegexOptions.CultureInvariant)]
    private static partial Regex PriceRangePattern();

    [GeneratedRegex(@"(?:(?:duoi|khong\s+qua|toi\s+da|re\s+hon|nho\s+hon|<=|under|below|less\s+than|max(?:imum)?|at\s+most)\s*(?:gia\s+)?(?<val>\d+(?:[.,]\d+)?)\s*(?:(?<unit>trieu|tr|nghin|ngan|k|d|vnd|dong)\b)?)", RegexOptions.CultureInvariant)]
    private static partial Regex MaxPricePattern();

    [GeneratedRegex(@"(?:(?:tren|hon|toi\s+thieu|lon\s+hon|>=|over|above|more\s+than|min(?:imum)?|at\s+least)\s*(?:gia\s+)?(?<val>\d+(?:[.,]\d+)?)\s*(?:(?<unit>trieu|tr|nghin|ngan|k|d|vnd|dong)\b)?|tu\s+(?<val>\d+(?:[.,]\d+)?)\s*(?:(?<unit>trieu|tr|nghin|ngan|k|d|vnd|dong)\b)?\s+tro\s+len)", RegexOptions.CultureInvariant)]
    private static partial Regex MinPricePattern();

    [GeneratedRegex(@"\b(?:mien\s+phi|free|0\s*d|0\s*vnd|0\s*dong)\b", RegexOptions.CultureInvariant)]
    private static partial Regex FreeQualifierPattern();

    [GeneratedRegex(@"\b(?:khong\s+mien\s+phi|not\s+free|tra\s+phi)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NegatedFreePattern();

    [GeneratedRegex(@"\b(?:gom\s+(?:nhung\s+|cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)\s+nao|bao\s+gom\s+(?:nhung\s+|cac\s+)?(?:game|tro\s+choi)\s+nao|nhung\s+(?:tua\s+)?(?:game|tro\s+choi)\s+nao|cac\s+(?:tua\s+)?(?:game|tro\s+choi)\s+nao|liet\s+ke|danh\s+sach|(?:which|what)\s+(?:[\w\-]+\s+){0,3}games?|list\s+(?:all\s+)?(?:[\w\-]+\s+){0,3}games?|show\s+(?:me\s+)?(?:all\s+)?(?:[\w\-]+\s+){0,3}games?|find\s+(?:me\s+)?(?:[\w\-]+\s+){0,3}games?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitCatalogListingPattern();

    [GeneratedRegex(@"\b(?:co\s+(?:nhung\s+|cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)\s+[\w\s]{2,25}\s+nao(?:\s+khong|\s+ko|\s+k)?|co\s+(?:nhung\s+|cac\s+)?(?:game|tro\s+choi)\s+nao\s+thuoc\s+the\s+loai|tim\s+(?:game|tro\s+choi)|(?:are\s+there\s+|do\s+you\s+have\s+)?any\s+(?:[\w\-]+\s+){1,3}games?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitGenrePresencePattern();

    [GeneratedRegex(@"\b(?:(?:co\s+)?(?:nhung\s+|cac\s+)?the\s+loai(?:\s+game)?\s+nao|danh\s+sach\s+(?:cac\s+)?the\s+loai|the\s+loai\s+game\s+(?:trong|tren|cua)\s+(?:store|gamevault|cua\s+hang)|what\s+(?:genres?|categories?)\s+(?:are|does)|list\s+(?:all\s+)?(?:genres?|categories?))\b", RegexOptions.CultureInvariant)]
    private static partial Regex CategoryOverviewPattern();

    [GeneratedRegex(@"\b(?:game|tro\s+choi|tua\s+game)\b", RegexOptions.CultureInvariant)]
    private static partial Regex GameSpecificCuePattern();

    [GeneratedRegex(@"\b(?:xe|dua|lai|racing|drift|car)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RacingContextCuePattern();

    [GeneratedRegex(@"\b(?:chinh\s+sach|hoan\s+tien|hoan\s+tra|tra\s+game|48\s*gio|2\s*ngay|vnpay|nap\s+tien|nap\s+vi|nap\s+vnpay|han\s+muc|so\s+du|admin\s+duyet|thanh\s+toan|otp|mat\s+khau|tai\s+game|thu\s+vien|wishlist|thong\s+bao|danh\s+gia|kiem\s+duyet|gio\s+hang|voucher|coupon|license\s*key|tai\s+khoan\s+bi\s+khoa|ho\s+tro|ho\s+so|dang\s+ky|dang\s+nhap|refund|policy|wallet|top[\s-]*up|checkout|download|review|support|profile|register|sign\s*in)\b", RegexOptions.CultureInvariant)]
    private static partial Regex PolicyOrGuideCuePattern();

    [GeneratedRegex(@"\b(?:nap|top[\s-]*up|han\s+muc|so\s+du|rut|chuyen\s+tien|deposit|balance|limit|hoan\s+tien|refund)\b", RegexOptions.CultureInvariant)]
    private static partial Regex PolicyAmountPrefixCuePattern();

    [GeneratedRegex(@"(?:\b(?:game|tro\s+choi|tua\s+game)\b[^.?!]{0,30}\b(?:duoi|khong\s+qua|toi\s+da|re\s+hon|tren|tu\s+\d|gia\s+(?:duoi|tren|tu)|under|below|over|above|between)\b|\b(?:under|below|over|above|between)\s+\d+(?:[.,]\d+)?\s*(?:k|tr|trieu|vnd|dong)?\s+games?\b)", RegexOptions.CultureInvariant)]
    private static partial Regex GamePricePairingPattern();

    [GeneratedRegex(@"(?:\b(?:goi\s+y|tim(?:\s+kiem)?|cho\s+(?:minh|toi)\s+(?:vai|mot\s+vai|it|xem))\b[^.?!]{0,25}\b(?:game|tro\s+choi|tua\s+game)\b|\b(?:recommend|suggest|find|show\s+me|what|which)\b[^.?!]{0,25}\bgames?\b)", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitGameRequestPattern();

    [GeneratedRegex(@"\b(?:ps5|ps4|ps3|playstation|xbox|nintendo|switch|steam\s*deck|disc|dvd|blu[\s-]*ray|dia\s+game|tay\s+cam|gamepad|controller|console|may\s+choi\s+game|card\s+man\s+hinh)\b", RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedHardwarePattern();

    [GeneratedRegex(@"\b(?:gta\s*(?:vi|6|v|5)|grand\s+theft\s+auto|half[\s-]*life\s*3|elden\s+ring|cyberpunk\s*2077|red\s+dead|minecraft|valorant|league\s+of\s+legends|dota\s*2|call\s+of\s+duty|god\s+of\s+war|zelda|pokemon|black\s+myth|wukong)\b", RegexOptions.CultureInvariant)]
    private static partial Regex KnownExternalNonStoreTitlePattern();

    [GeneratedRegex(@"(?:\b(?:goi\s+y|de\s+xuat|nen\s+choi|cho\s+(?:minh|toi)\s+(?:vai|mot\s+vai|it))\b[^.?!]{0,45}\b(?:game|tro\s+choi)\b|\b(?:game|tro\s+choi)\b[^.?!]{0,40}\b(?:giai\s+tri|gia\s+re|cho\s+nguoi\s+moi|de\s+choi|thu\s+vi|hay\s+nhat|noi\s+bat)\b|\b(?:recommend|suggest)\b[^.?!]{0,35}\b(?:games?|titles?)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex OpenGameRecommendationPattern();

    [GeneratedRegex(@"(?:\b(?:cua\s+hang|store|gamevault|web|trang\s+nay)\b[^.?!]{0,35}\b(?:co\s+(?:nhung\s+)?gi\s+(?:noi\s+bat|hay|dac\s+biet|moi)|noi\s+bat|tong\s+quan|co\s+gi\s+hay)\b|\b(?:what\s+(?:does\s+)?(?:the\s+store|gamevault)\s+(?:have|offer)|store\s+(?:highlights?|overview))\b)", RegexOptions.CultureInvariant)]
    private static partial Regex BroadStoreOverviewPattern();

    [GeneratedRegex(@"(?:\btu\s+van\s+mua\s+game\b|\bnguoi\s+moi\b[^.?!]{0,30}\b(?:game|gamevault|mua|tu\s+a\s+den\s+z)\b|\btu\s+a\s+den\s+z\b|\bfrom\s+a\s+to\s+z\b|\bguide\s+for\s+(?:new\s+players?|beginners?)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex NewPlayerConsultationPattern();
}

