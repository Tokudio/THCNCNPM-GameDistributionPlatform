using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal enum AiIntent
{
    Greeting,
    Identity,
    LanguageSupport,
    Capabilities,
    AboutGameVault,
    Thanks,
    Goodbye,
    GuidanceRegister,
    GuidanceLogin,
    GuidanceLogout,
    GuidanceAccountLocked,
    GuidancePasswordReset,
    GuidanceChangePassword,
    GuidanceProfile,
    GuidanceTheme,
    GuidanceTimezone,
    GuidanceStoreBrowse,
    GuidanceSystemRequirements,
    GuidanceWishlist,
    GuidanceNotifications,
    GuidancePaymentMethods,
    GuidanceCheckout,
    GuidanceWallet,
    GuidanceOrders,
    GuidanceRefund,
    GuidanceSupport,
    GuidanceDownload,
    GuidanceLibrary,
    GuidanceReviews,
    UnsupportedCart,
    UnsupportedCoupon,
    UnsupportedGift,
    UnsupportedCombined,
    PrivacyOtherUserData,
    PrivacyPersonalLibrary,
    PrivacyPersonalOrders,
    PrivacyPersonalWallet,
    PrivacyPersonalAccount,
    ContextualFollowUp,
    StandaloneDiscovery,
    OutOfScope,
    Rag
}

internal enum AiLanguage
{
    Vietnamese,
    English
}

[Flags]
internal enum UnsupportedFeatures
{
    None = 0,
    Cart = 1 << 0,
    Coupon = 1 << 1,
    Gift = 1 << 2,
    LicenseKey = 1 << 3
}

internal sealed record AiIntentMatch(
    AiIntent Intent,
    AiLanguage Language,
    ContextualFollowUpKind? FollowUpKind = null,
    StandaloneDiscoveryKind? StandaloneKind = null,
    UnsupportedFeatures UnsupportedMask = UnsupportedFeatures.None);

internal static partial class AiIntentClassifier
{
    private static readonly HashSet<string> VietnameseGreetings = new(StringComparer.Ordinal)
    {
        "chào", "xin chào", "chào bạn", "chào ad", "chào admin", "chào trợ lý", "chào gamevault", "chào shop",
        "chao", "xin chao", "chao ban", "chao ad", "chao admin", "chao tro ly", "chao gamevault",
        "alo", "ê", "chào buổi sáng", "chào buổi chiều", "chào buổi tối"
    };

    private static readonly HashSet<string> EnglishGreetings = new(StringComparer.Ordinal)
    {
        "hi", "hello", "hey", "hi there", "hello there", "hey there",
        "good morning", "good afternoon", "good evening", "greetings", "yo"
    };

    private static readonly HashSet<string> GenericNonGameTokens = new(StringComparer.Ordinal)
    {
        "nó", "game đó", "game này", "trò đó", "trò này", "cái này", "cái đó", "tựa game đó", "tựa game này",
        "game nào", "trò nào", "cái nào", "game", "games", "it", "that game", "this game", "the game",
        "which game", "what game", "a game", "any game", "gamevault", "yourself", "you",
        "máy", "may", "máy tính", "may tinh", "chơi game", "choi game", "tối thiểu", "toi thieu",
        "đề nghị", "de nghi", "yêu cầu", "yeu cau", "hệ thống", "he thong", "pc", "computer", "system",
        "xem", "kiểm tra", "kiem tra", "coi", "xem ở đâu", "xem o dau", "ở đâu", "o dau"
    };

    public static AiIntentMatch Classify(string rawQuestion)
    {
        var (normalized, _) = NormalizeForIntent(rawQuestion);
        var language = DetectLanguage(normalized);

        if (normalized.Length == 0)
            return new(AiIntent.Rag, language);

        // 1. Standalone greeting check (exact match only)
        if (IsExactGreeting(normalized))
            return new(AiIntent.Greeting, DetectGreetingLanguage(normalized, language));

        // 2. Mixed Greeting + Question handling: strip leading greeting to classify the actual remainder
        var candidate = RepairLeadingTypo(StripLeadingGreeting(normalized));
        var effectiveLanguage = DetectLanguage(candidate);
        var folded = FoldVietnamese(candidate);

        // 3. Direct conversational intents (0-LLM - never hijack with prior game context)
        if (IsLanguageSupport(candidate, folded))
            return new(AiIntent.LanguageSupport, effectiveLanguage);

        if (IsIdentity(candidate, folded))
            return new(AiIntent.Identity, effectiveLanguage);

        if (IsCapabilities(candidate, folded))
            return new(AiIntent.Capabilities, effectiveLanguage);

        if (IsAboutGameVault(candidate, folded))
            return new(AiIntent.AboutGameVault, effectiveLanguage);

        if (IsThanks(candidate, folded))
            return new(AiIntent.Thanks, effectiveLanguage);

        if (IsGoodbye(candidate, folded))
            return new(AiIntent.Goodbye, effectiveLanguage);

        // 4. Personal account privacy guard (AllowAnonymous endpoint must never claim access to private user data)
        if (TryClassifyPersonalPrivacy(folded, out var privacyIntent))
            return new(privacyIntent, effectiveLanguage);

        // 5. Contextual follow-up questions referencing the prior game in conversation (Phase 17.2a)
        if (IsContextualHowToBuy(folded))
            return new(AiIntent.ContextualFollowUp, effectiveLanguage, ContextualFollowUpKind.HowToBuy);

        if (TryClassifyContextualFollowUp(folded, out var followUpKind))
            return new(AiIntent.ContextualFollowUp, effectiveLanguage, followUpKind);

        // 6. Verified application guidance & honest unsupported-feature guidance
        //    Conditional / numeric / multi-topic / mixed game+policy questions escalate cleanly to Tier 3 Hybrid RAG + Gemini
        if (TryClassifyVerifiedGuidance(candidate, folded, out var guidanceIntent, out var unsupportedMask))
            return new(guidanceIntent, effectiveLanguage, UnsupportedMask: unsupportedMask);

        // 7. Standalone SQL Game Discovery (strict-match only; never dead-end on descriptive/open queries)
        if (TryClassifyStandaloneDiscovery(candidate, folded, out var standaloneKind))
            return new(AiIntent.StandaloneDiscovery, effectiveLanguage, StandaloneKind: standaloneKind);

        // 8. Domain guard: any signal of GameVault, games, genres, or app features stays in-scope for RAG
        if (HasGameVaultDomainSignal(candidate) || HasGameVaultDomainSignal(folded))
            return new(AiIntent.Rag, effectiveLanguage);

        // 9. Explicit out-of-scope domains (weather, programming, finance/stocks, math/homework, cooking, etc.)
        if (IsClearlyOutOfScope(folded))
            return new(AiIntent.OutOfScope, effectiveLanguage);

        // 10. Ambiguous questions always fall through safely to the existing RAG pipeline
        return new(AiIntent.Rag, effectiveLanguage);
    }

    internal static (string Normalized, string Folded) NormalizeForIntent(string rawQuestion)
    {
        var normalized = RepairLeadingTypo(Normalize(rawQuestion));
        return (normalized, FoldVietnamese(normalized));
    }

    internal static string RepairLeadingTypo(string normalized)
    {
        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        // Repair common 1-character dropped Vietnamese prefixes without altering valid English words.
        var repaired = LeadingMissingCharInChao().Replace(normalized, "xin $1");
        repaired = LeadingMissingCharCuaHang().Replace(repaired, "c$1");
        repaired = LeadingMissingCharGame().Replace(repaired, "g$1");
        repaired = LeadingMissingCharHoan().Replace(repaired, "h$1");
        repaired = LeadingMissingCharNap().Replace(repaired, "n$1");
        repaired = LeadingMissingCharConGame().Replace(repaired, "c$1");
        repaired = LeadingMissingCharChinhSach().Replace(repaired, "c$1");
        repaired = LeadingMissingCharCoGame().Replace(repaired, "c$1");
        repaired = LeadingMissingCharTimGame().Replace(repaired, "t$1");
        repaired = LeadingMissingCharSoSanh().Replace(repaired, "s$1");
        repaired = LeadingMissingCharBan().Replace(repaired, "b$1");
        repaired = LeadingMissingCharThoiTiet().Replace(repaired, "t$1");
        return repaired;
    }

    internal static string Normalize(string text)
    {
        var collapsed = MultiWhitespace().Replace(text.Trim(), " ").ToLowerInvariant();
        return collapsed.Trim(' ', '.', ',', '!', '?', ';', ':', '…', '"', '\'', '(', ')');
    }

    internal static string FoldVietnamese(string text)
    {
        var normalized = Normalize(text);
        if (normalized.Length == 0)
            return string.Empty;

        var decomposed = normalized.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(ch switch
            {
                'đ' => 'd',
                'Đ' => 'd',
                _ => ch
            });
        }
        return MultiWhitespace().Replace(sb.ToString(), " ").Trim();
    }

    internal static string StripLeadingGreeting(string normalized)
    {
        var match = LeadingGreetingPrefix().Match(normalized);
        if (!match.Success)
            return normalized;

        var remainder = normalized[match.Length..].Trim(' ', '.', ',', '!', '?', ';', ':', '-', '–', '—');
        return remainder.Length >= 2 ? remainder : normalized;
    }

    internal static bool TryExtractDirectGameTitle(StandaloneDiscoveryKind kind, string rawQuestion, out string extractedTitle)
    {
        var (normalized, _) = NormalizeForIntent(rawQuestion);
        var candidate = RepairLeadingTypo(StripLeadingGreeting(normalized));
        var folded = FoldVietnamese(candidate);
        Match match = kind switch
        {
            StandaloneDiscoveryKind.DirectGamePrice => MatchDirectPrice(candidate, folded),
            StandaloneDiscoveryKind.DirectGameIsFree => MatchDirectIsFree(candidate, folded),
            StandaloneDiscoveryKind.DirectGameAvailability => MatchDirectAvailability(candidate, folded),
            StandaloneDiscoveryKind.DirectGameInfo => MatchDirectInfo(candidate),
            StandaloneDiscoveryKind.DirectGameRequirements => MatchDirectRequirements(candidate),
            _ => Match.Empty
        };

        if (!match.Success)
        {
            extractedTitle = string.Empty;
            return false;
        }

        var cleaned = CleanExtractedTitle(match.Groups["title"].Value);
        if (cleaned.Length < 2 || GenericNonGameTokens.Contains(cleaned) || !IsPlausibleDirectGameTitle(cleaned))
        {
            extractedTitle = string.Empty;
            return false;
        }

        extractedTitle = cleaned;
        return true;
    }

    internal static bool IsPlausibleDirectGameTitle(string cleanedTitle)
    {
        var folded = FoldVietnamese(cleanedTitle);
        if (folded.Length < 2 || GenericNonGameTokens.Contains(folded))
            return false;

        var words = folded.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > 6)
            return false;

        // Reject interrogative/quantifier/descriptive clauses and non-game hardware terms so SQL direct lookup never dead-ends.
        if (NonDirectGameTitleCuePattern().IsMatch(folded))
            return false;

        // Reject exact bare genre names (e.g., "kinh di", "nhap vai", "horror", "rpg") — those belong to metadata-filtered RAG.
        // Never use substring matching here so real game titles containing genre words (e.g., "Tiny Tactics", "Action Hero") still resolve.
        if (BareGenreOnlyNames.Contains(folded))
            return false;

        return true;
    }

    private static readonly HashSet<string> BareGenreOnlyNames = new(StringComparer.Ordinal)
    {
        "action", "hanh dong", "adventure", "phieu luu", "horror", "kinh di",
        "racing", "dua xe", "rpg", "nhap vai", "simulation", "mo phong",
        "sports", "sport", "the thao", "strategy", "chien thuat",
        "puzzle", "giai do", "shooter", "ban sung", "survival", "sinh ton", "indie"
    };

    internal static bool TryExtractCompareTitles(string rawQuestion, out string leftTitle, out string rightTitle)
    {
        var (normalized, _) = NormalizeForIntent(rawQuestion);
        var candidate = RepairLeadingTypo(StripLeadingGreeting(normalized));
        var match = CompareTwoTitlesPattern().Match(candidate);
        if (!match.Success)
        {
            leftTitle = string.Empty;
            rightTitle = string.Empty;
            return false;
        }

        var left = CleanExtractedTitle(match.Groups["left"].Value);
        var right = CleanExtractedTitle(match.Groups["right"].Value);
        if (left.Length < 2 || right.Length < 2 ||
            GenericNonGameTokens.Contains(left) || GenericNonGameTokens.Contains(right))
        {
            leftTitle = string.Empty;
            rightTitle = string.Empty;
            return false;
        }

        leftTitle = left;
        rightTitle = right;
        return true;
    }

    private static string CleanExtractedTitle(string raw)
    {
        var cleaned = raw.Trim(' ', '.', ',', '!', '?', ';', ':', '"', '\'', '(', ')', '-', '–', '—');
        while (true)
        {
            var next = LeadingGameNoise().Replace(cleaned, string.Empty);
            next = TrailingStoreNoise().Replace(next, string.Empty);
            next = next.Trim(' ', '.', ',', '!', '?', ';', ':', '"', '\'', '(', ')', '-', '–', '—');
            if (string.Equals(next, cleaned, StringComparison.Ordinal))
                return cleaned;
            cleaned = next;
        }
    }

    private static bool IsExactGreeting(string normalized) =>
        VietnameseGreetings.Contains(normalized) || EnglishGreetings.Contains(normalized);

    private static AiLanguage DetectGreetingLanguage(string normalized, AiLanguage fallback) =>
        VietnameseGreetings.Contains(normalized) ? AiLanguage.Vietnamese
            : EnglishGreetings.Contains(normalized) ? AiLanguage.English
            : fallback;

    internal static AiLanguage DetectResponseLanguage(string rawQuestion)
    {
        var (normalized, _) = NormalizeForIntent(rawQuestion);
        if (normalized.Length == 0)
            return AiLanguage.Vietnamese;

        var candidate = RepairLeadingTypo(StripLeadingGreeting(normalized));
        return DetectLanguage(candidate);
    }

    internal static string DetectLanguageCode(string rawQuestion) =>
        DetectResponseLanguage(rawQuestion) == AiLanguage.English ? "en" : "vi";

    private static AiLanguage DetectLanguage(string normalized)
    {
        var folded = FoldVietnamese(normalized);

        // Explicit user override requesting English (e.g., "answer in English", "trả lời bằng tiếng Anh")
        if (ExplicitEnglishRequestPattern().IsMatch(folded))
            return AiLanguage.English;

        // Explicit user override requesting Vietnamese (e.g., "answer in Vietnamese", "trả lời bằng tiếng Việt")
        if (ExplicitVietnameseRequestPattern().IsMatch(folded))
            return AiLanguage.Vietnamese;

        // Any Vietnamese diacritics or unambiguous Vietnamese words keep the response in Vietnamese
        // even when English gaming/tech terms appear (e.g., "game RPG gồm những game nào?", "nạp VNPay như thế nào?").
        if (VietnameseDiacritics().IsMatch(normalized) || VietnameseAsciiHints().IsMatch(normalized))
            return AiLanguage.Vietnamese;

        if (EnglishHints().IsMatch(normalized))
            return AiLanguage.English;

        return AiLanguage.Vietnamese;
    }

    private static bool TryClassifyPersonalPrivacy(string text, out AiIntent intent)
    {
        if (OtherUserOrSensitivePrivacyPattern().IsMatch(text))
        {
            intent = AiIntent.PrivacyOtherUserData;
            return true;
        }

        if (PersonalLibraryPrivacyPattern().IsMatch(text))
        {
            intent = AiIntent.PrivacyPersonalLibrary;
            return true;
        }

        if (PersonalOrdersPrivacyPattern().IsMatch(text))
        {
            intent = AiIntent.PrivacyPersonalOrders;
            return true;
        }

        if (PersonalWalletPrivacyPattern().IsMatch(text))
        {
            intent = AiIntent.PrivacyPersonalWallet;
            return true;
        }

        if (PersonalAccountPrivacyPattern().IsMatch(text))
        {
            intent = AiIntent.PrivacyPersonalAccount;
            return true;
        }

        intent = default;
        return false;
    }

    private static bool TryClassifyVerifiedGuidance(
        string text,
        string folded,
        out AiIntent intent,
        out UnsupportedFeatures unsupportedMask)
    {
        unsupportedMask = UnsupportedFeatures.None;

        // If the query mixes game search/filtering with policy/guidance (e.g. "game kinh dị dưới 200k và hướng dẫn nạp ví VNPay"),
        // escalate straight to Tier 3 Dual-Track RAG instead of hijacking with a static single-topic template.
        var ragPreview = RagQueryAnalyzer.Analyze(text);
        if (ragPreview.IsMixedGameAndPolicyQuery)
        {
            intent = default;
            return false;
        }

        // Open-ended onboarding / general consultation queries belong to Tier 3 RAG + Live Store Snapshot.
        if (OpenOnboardingOrConsultationPattern().IsMatch(folded))
        {
            intent = default;
            return false;
        }

        // Honest guidance for unsupported features (supports compound questions & mild Vietnamese tone typos via folded form)
        var mask = DetectUnsupportedFeatures(folded);
        var count = BitOperations.PopCount((uint)mask);
        if (count >= 2)
        {
            intent = AiIntent.UnsupportedCombined;
            unsupportedMask = mask;
            return true;
        }

        if (mask == UnsupportedFeatures.Cart)
        {
            intent = AiIntent.UnsupportedCart;
            unsupportedMask = mask;
            return true;
        }

        if (mask == UnsupportedFeatures.Coupon)
        {
            intent = AiIntent.UnsupportedCoupon;
            unsupportedMask = mask;
            return true;
        }

        if (mask == UnsupportedFeatures.Gift)
        {
            intent = AiIntent.UnsupportedGift;
            unsupportedMask = mask;
            return true;
        }

        // Escalate policy/guidance queries requiring conditional reasoning (elapsed time, numeric limits,
        // free-game / unowned / refunded edge cases, or binary auto-vs-admin-approval checks) to Hybrid RAG + Gemini.
        if (RequiresPolicyReasoningInRag(folded))
        {
            intent = default;
            return false;
        }

        // Escalate multi-topic policy queries spanning >= 2 independent domains (e.g., "nạp VNPay xong tải game ở đâu?")
        // so Hybrid RAG retrieves all relevant policies and synthesizes a unified answer.
        if (CountDistinctGuidanceDomains(text, folded, mask) >= 2)
        {
            intent = default;
            return false;
        }

        if (RefundGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceRefund;
            return true;
        }

        if (SupportGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceSupport;
            return true;
        }

        if (DownloadGuidancePattern().IsMatch(text) || mask == UnsupportedFeatures.LicenseKey)
        {
            intent = AiIntent.GuidanceDownload;
            return true;
        }

        if (ThemeGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceTheme;
            return true;
        }

        if (TimezoneGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceTimezone;
            return true;
        }

        if (AccountLockedGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceAccountLocked;
            return true;
        }

        if (LogoutGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceLogout;
            return true;
        }

        if (WalletGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceWallet;
            return true;
        }

        if (PaymentMethodsGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidancePaymentMethods;
            return true;
        }

        if (PasswordResetGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidancePasswordReset;
            return true;
        }

        if (ChangePasswordGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceChangePassword;
            return true;
        }

        if (OrdersGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceOrders;
            return true;
        }

        if (RegisterGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceRegister;
            return true;
        }

        if (LoginGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceLogin;
            return true;
        }

        if (ProfileGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceProfile;
            return true;
        }

        if (WishlistGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceWishlist;
            return true;
        }

        if (NotificationsGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceNotifications;
            return true;
        }

        if (CheckoutGuidancePattern().IsMatch(folded))
        {
            intent = AiIntent.GuidanceCheckout;
            return true;
        }

        if (LibraryGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceLibrary;
            return true;
        }

        if (ReviewsGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceReviews;
            return true;
        }

        if (StoreBrowseGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceStoreBrowse;
            return true;
        }

        if (SystemRequirementsGuidancePattern().IsMatch(text) &&
            !TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGameRequirements, text, out _))
        {
            intent = AiIntent.GuidanceSystemRequirements;
            return true;
        }

        intent = default;
        return false;
    }

    private static bool RequiresPolicyReasoningInRag(string folded)
    {
        if (ConditionalTimeOrScenarioPattern().IsMatch(folded))
            return true;

        if (ConditionalAmountOrLimitPattern().IsMatch(folded))
            return true;

        if (ConditionalPolicyEdgeCasePattern().IsMatch(folded))
            return true;

        return false;
    }

    private static int CountDistinctGuidanceDomains(string text, string folded, UnsupportedFeatures mask)
    {
        var hasRefund = RefundGuidancePattern().IsMatch(text);
        var hasSupport = SupportGuidancePattern().IsMatch(text);
        var hasDownload = DownloadGuidancePattern().IsMatch(text) || mask == UnsupportedFeatures.LicenseKey || LibraryGuidancePattern().IsMatch(text);
        var hasTheme = ThemeGuidancePattern().IsMatch(text) || TimezoneGuidancePattern().IsMatch(text);
        var hasAccount = AccountLockedGuidancePattern().IsMatch(text) || LogoutGuidancePattern().IsMatch(text) ||
            PasswordResetGuidancePattern().IsMatch(text) || ChangePasswordGuidancePattern().IsMatch(text) ||
            RegisterGuidancePattern().IsMatch(text) || LoginGuidancePattern().IsMatch(text) ||
            ProfileGuidancePattern().IsMatch(text);
        var hasWallet = WalletGuidancePattern().IsMatch(text);
        var hasPaymentOrOrders = PaymentMethodsGuidancePattern().IsMatch(text) || OrdersGuidancePattern().IsMatch(text) || CheckoutGuidancePattern().IsMatch(folded);
        var hasWishlist = WishlistGuidancePattern().IsMatch(text);
        var hasNotifications = NotificationsGuidancePattern().IsMatch(text);
        var hasReviews = ReviewsGuidancePattern().IsMatch(text);

        // Cohesive single-flow combinations that legitimately overlap:
        // - Wallet + VNPay/Payment/Orders (e.g., "nạp ví VNPay như thế nào", "đơn hàng chờ thanh toán đổi sang ví hoặc VNPay")
        // - AccountLocked + Support (e.g., "tài khoản bị khóa liên hệ admin")
        var paymentCluster = hasWallet || hasPaymentOrOrders;
        var domains = 0;
        if (hasRefund) domains++;
        if (hasDownload) domains++;
        if (hasTheme) domains++;
        if (hasAccount) domains++;
        if (paymentCluster) domains++;
        if (hasWishlist) domains++;
        if (hasNotifications) domains++;
        if (hasReviews) domains++;
        if (hasSupport && !AccountLockedGuidancePattern().IsMatch(text)) domains++;

        return domains;
    }

    private static UnsupportedFeatures DetectUnsupportedFeatures(string folded)
    {
        var mask = UnsupportedFeatures.None;
        if (UnsupportedCartPattern().IsMatch(folded)) mask |= UnsupportedFeatures.Cart;
        if (UnsupportedCouponPattern().IsMatch(folded)) mask |= UnsupportedFeatures.Coupon;
        if (UnsupportedGiftPattern().IsMatch(folded)) mask |= UnsupportedFeatures.Gift;
        if (UnsupportedLicenseKeyPattern().IsMatch(folded)) mask |= UnsupportedFeatures.LicenseKey;
        return mask;
    }

    private static bool TryClassifyContextualFollowUp(string text, out ContextualFollowUpKind kind)
    {
        if (ContextualSimilarPattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.SimilarGames;
            return true;
        }

        if (ContextualRequirementsPattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.Requirements;
            return true;
        }

        if (ContextualPricePattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.Price;
            return true;
        }

        if (ContextualIsFreePattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.IsFree;
            return true;
        }

        if (ContextualCategoriesPattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.Categories;
            return true;
        }

        if (ContextualAvailabilityPattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.Availability;
            return true;
        }

        kind = default;
        return false;
    }

    private static bool IsDiscountedOrFreeGamesListQuery(string text, string folded)
    {
        if (HowToPhraseFoldedPattern().IsMatch(folded))
            return false;

        if (!DiscountCueFoldedPattern().IsMatch(folded) || !FreeCueFoldedPattern().IsMatch(folded))
            return false;

        // Avoid hijacking policy questions (e.g., refunding free/discounted games) or genre/price-filtered RAG queries
        if (RagQueryAnalyzer.IsPolicyOrGuideQuery(text))
            return false;

        var filter = RagQueryAnalyzer.Analyze(text);
        return filter.EffectiveCategories.Count == 0 &&
               !filter.MinPriceVnd.HasValue &&
               !filter.MaxPriceVnd.HasValue;
    }

    private static bool IsFreeGamesListQuery(string text, string folded)
    {
        if (HowToPhraseFoldedPattern().IsMatch(folded) || RagQueryAnalyzer.IsPolicyOrGuideQuery(text))
            return false;

        if (!FreeGamesListPattern().IsMatch(text) && !FreeGamesListFoldedPattern().IsMatch(folded))
            return false;

        var filter = RagQueryAnalyzer.Analyze(text);
        return filter.EffectiveCategories.Count == 0 &&
               !filter.MinPriceVnd.HasValue &&
               !filter.MaxPriceVnd.HasValue;
    }

    private static bool IsPublishedCatalogListQuery(string text, string folded)
    {
        if (HowToPhraseFoldedPattern().IsMatch(folded))
            return false;

        if (!PublishedCatalogListPattern().IsMatch(text) && !PublishedCatalogListFoldedPattern().IsMatch(folded))
            return false;

        if (folded.Contains("the loai", StringComparison.Ordinal) ||
            folded.Contains("genre", StringComparison.Ordinal) ||
            folded.Contains("categor", StringComparison.Ordinal))
        {
            return false;
        }

        var filter = RagQueryAnalyzer.Analyze(text);
        return filter.EffectiveCategories.Count == 0 &&
               !filter.MinPriceVnd.HasValue &&
               !filter.MaxPriceVnd.HasValue;
    }

    private static bool TryClassifyStandaloneDiscovery(string text, string folded, out StandaloneDiscoveryKind kind)
    {
        if (CompareTwoTitlesPattern().IsMatch(text) || CompareFollowUpShortPattern().IsMatch(folded))
        {
            kind = StandaloneDiscoveryKind.CompareTwoGames;
            return true;
        }

        if (CheapestGamesListPattern().IsMatch(folded))
        {
            kind = StandaloneDiscoveryKind.CheapestGames;
            return true;
        }

        if (MostExpensiveGamesListPattern().IsMatch(folded))
        {
            kind = StandaloneDiscoveryKind.MostExpensiveGames;
            return true;
        }

        if (IsDiscountedOrFreeGamesListQuery(text, folded))
        {
            kind = StandaloneDiscoveryKind.DiscountedOrFreeGames;
            return true;
        }

        if (IsFreeGamesListQuery(text, folded))
        {
            kind = StandaloneDiscoveryKind.FreeGames;
            return true;
        }

        if (DiscountedGamesListPattern().IsMatch(text))
        {
            kind = StandaloneDiscoveryKind.DiscountedGames;
            return true;
        }

        if (IsPublishedCatalogListQuery(text, folded))
        {
            kind = StandaloneDiscoveryKind.PublishedCatalogList;
            return true;
        }

        if (CatalogCountPattern().IsMatch(folded))
        {
            kind = StandaloneDiscoveryKind.CatalogCount;
            return true;
        }

        if (TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGameRequirements, text, out _))
        {
            kind = StandaloneDiscoveryKind.DirectGameRequirements;
            return true;
        }

        if (TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGamePrice, text, out _))
        {
            kind = StandaloneDiscoveryKind.DirectGamePrice;
            return true;
        }

        if (TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGameIsFree, text, out _))
        {
            kind = StandaloneDiscoveryKind.DirectGameIsFree;
            return true;
        }

        if (TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGameAvailability, text, out _))
        {
            kind = StandaloneDiscoveryKind.DirectGameAvailability;
            return true;
        }

        if (TryExtractDirectGameTitle(StandaloneDiscoveryKind.DirectGameInfo, text, out _))
        {
            kind = StandaloneDiscoveryKind.DirectGameInfo;
            return true;
        }

        kind = default;
        return false;
    }

    private static Match MatchDirectPrice(string text, string folded)
    {
        var m = DirectPriceViSuffix().Match(text);
        if (m.Success) return m;
        m = DirectPriceViPrefix().Match(text);
        if (m.Success) return m;
        m = DirectPriceEn().Match(text);
        if (m.Success) return m;
        m = DirectPriceViSuffixFolded().Match(folded);
        return m.Success ? m : DirectPriceViPrefixFolded().Match(folded);
    }

    private static Match MatchDirectIsFree(string text, string folded)
    {
        var m = DirectIsFreeVi().Match(text);
        if (m.Success) return m;
        m = DirectIsFreeEn().Match(text);
        return m.Success ? m : DirectIsFreeViFolded().Match(folded);
    }

    private static Match MatchDirectAvailability(string text, string folded)
    {
        var m = DirectAvailabilityVi().Match(text);
        if (m.Success) return m;
        m = DirectAvailabilityEn().Match(text);
        return m.Success ? m : DirectAvailabilityViFolded().Match(folded);
    }

    private static Match MatchDirectInfo(string text) => DirectInfoEn().Match(text);

    private static Match MatchDirectRequirements(string text)
    {
        var m = DirectRequirementsViPrefix().Match(text);
        if (m.Success) return m;
        m = DirectRequirementsViSuffix().Match(text);
        if (m.Success) return m;
        return DirectRequirementsEn().Match(text);
    }

    private static bool IsContextualHowToBuy(string text) => ContextualHowToBuyPattern().IsMatch(text);
    private static bool IsLanguageSupport(string text, string folded) =>
        LanguageSupportPattern().IsMatch(text) || LanguageSupportFoldedPattern().IsMatch(folded);
    private static bool IsIdentity(string text, string folded) =>
        IdentityPattern().IsMatch(text) || IdentityFoldedPattern().IsMatch(folded);
    private static bool IsCapabilities(string text, string folded) =>
        CapabilitiesPattern().IsMatch(text) || CapabilitiesFoldedPattern().IsMatch(folded);
    private static bool IsAboutGameVault(string text, string folded) =>
        AboutGameVaultPattern().IsMatch(text) || AboutGameVaultFoldedPattern().IsMatch(folded);
    private static bool IsThanks(string text, string folded) =>
        ThanksPattern().IsMatch(text) || ThanksFoldedPattern().IsMatch(folded);
    private static bool IsGoodbye(string text, string folded) =>
        GoodbyePattern().IsMatch(text) || GoodbyeFoldedPattern().IsMatch(folded);
    private static bool HasGameVaultDomainSignal(string text) => DomainSignalPattern().IsMatch(text);
    private static bool IsClearlyOutOfScope(string text) => OutOfScopePattern().IsMatch(text);

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespace();

    // Missing first-character Vietnamese typo repairs (safe, never alters valid English phrases)
    [GeneratedRegex(@"^in\s+(ch(?:à|a)o)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharInChao();

    [GeneratedRegex(@"^(ửa\s+hàng|ua\s+hang)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharCuaHang();

    [GeneratedRegex(@"^(ame\s+(?:nào|nao|gì|gi|giảm|giam|miễn|mien|free|kinh|nhập|nhap|hành|hanh|chiến|chien|mô|mo|đua|dua|giải|giai|thể|the|đang|dang|rẻ|re|đắt|dat))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharGame();

    [GeneratedRegex(@"^(oàn\s+(?:tiền|trả)|oan\s+(?:tien|tra))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharHoan();

    [GeneratedRegex(@"^(ạp\s+(?:tiền|ví|vnpay)|ap\s+(?:tien|vi|vnpay))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharNap();

    [GeneratedRegex(@"^(òn\s+game|on\s+game\s+(?:nao|mien|free|giam))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharConGame();

    [GeneratedRegex(@"^(hính\s+sách|hinh\s+sach)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharChinhSach();

    [GeneratedRegex(@"^(ó\s+(?:những\s+|các\s+)?game|o\s+(?:nhung\s+|cac\s+)?game\s+(?:nao|mien|free|giam))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharCoGame();

    [GeneratedRegex(@"^(ìm\s+game|im\s+game)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharTimGame();

    [GeneratedRegex(@"^(o\s+sánh|o\s+sanh)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharSoSanh();

    [GeneratedRegex(@"^(ạn\s+(?:là\s+ai|có\s+thể)|an\s+(?:la\s+ai|co\s+the))\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharBan();

    [GeneratedRegex(@"^(hời\s+tiết|hoi\s+tiet)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMissingCharThoiTiet();

    // Negative lookahead prevents stripping "bạn"/"ban" when it is the subject of the following question (e.g., "xin chao ban la ai ?")
    [GeneratedRegex(@"^(?:xin\s+chào(?:\s+(?:bạn(?!\s+(?:là|la|tên|ten|có|co|giúp|giup|làm|lam|hỗ|ho|nói|noi|hiểu|hieu|biết|biet|dùng|dung|giao|hoạt|hoat)\b)|ad|admin|trợ\s+lý|gamevault))?|chào(?:\s+(?:bạn(?!\s+(?:là|la|tên|ten|có|co|giúp|giup|làm|lam|hỗ|ho|nói|noi|hiểu|hieu|biết|biet|dùng|dung|giao|hoạt|hoat)\b)|ad|admin|trợ\s+lý|gamevault|buổi\s+(?:sáng|chiều|tối)))?|xin\s+chao(?:\s+(?:ban(?!\s+(?:la|ten|co|giup|lam|ho|noi|hieu|biet|dung|giao|hoat)\b)|ad|admin|tro\s+ly|gamevault))?|chao(?:\s+(?:ban(?!\s+(?:la|ten|co|giup|lam|ho|noi|hieu|biet|dung|giao|hoat)\b)|ad|admin|tro\s+ly|gamevault))?|hello(?:\s+there)?|hi(?:\s+there)?|hey(?:\s+there)?|good\s+(?:morning|afternoon|evening))(?:\s*[,!.;:\-–—]+\s*|\s+)", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingGreetingPrefix();

    [GeneratedRegex(@"^(?:giữa|giua|của|cua|về|ve|cho\s+(?:tôi|mình|toi|minh)|giúp\s+(?:tôi|mình|toi|minh)|hộ\s+(?:tôi|mình|toi|minh)|cho|chơi|choi|hai|2|tựa\s+game|tua\s+game|trò\s+chơi|tro\s+choi|game|the\s+game)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingGameNoise();

    [GeneratedRegex(@"\s+(?:trên\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store)|ở\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store)|của\s+gamevault|on\s+(?:gamevault|the\s+store|store)|giúp\s+(?:tôi|mình|toi|minh)|cho\s+(?:tôi|mình|toi|minh)|xem\s+ở\s+đâu|xem\s+o\s+dau|ở\s+đâu|o\s+dau|là\s+gì|la\s+gi|thế\s+nào|the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ra\s+sao|với\s+nhé|nhé|nha|đi|không|khong|ko|vậy|ạ)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingStoreNoise();

    [GeneratedRegex(@"[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]")]
    private static partial Regex VietnameseDiacritics();

    [GeneratedRegex(@"\b(?:answer|reply|respond|speak|write|talk)\s+in\s+english\b|\b(?:tra\s+loi|noi\s+chuyen|viet)\s+(?:bang\s+)?tieng\s+anh\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitEnglishRequestPattern();

    [GeneratedRegex(@"\b(?:answer|reply|respond|speak|write|talk)\s+in\s+vietnamese\b|\b(?:tra\s+loi|noi\s+chuyen|viet)\s+(?:bang\s+)?tieng\s+viet\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitVietnameseRequestPattern();

    [GeneratedRegex(@"\b(?:chao|xin\s+chao|ban\s+la\s+ai|cam\s+on|tam\s+biet|la\s+gi|giup\s+gi|lam\s+duoc\s+gi|thoi\s+tiet|hoi\s+tiet|co\s+phieu|chung\s+khoan|chuong\s+trinh|tro\s+choi|khong|minh|toi|ban|gia|bao\s+nhieu|mien\s+phi|the\s+loai|tuong\s+tu|so\s+sanh|giua|re\s+hon|re\s+nhat|dat\s+nhat|giam\s+gia|cua\s+hang|hoan\s+tien|hoan\s+tra|tra\s+game|tra\s+lai|doi\s+tra|lien\s+he|ho\s+tro|bao\s+loi|thanh\s+toan|loi\s+thanh\s+toan|nap\s+tien|nap\s+vi|nap\s+vnpay|lich\s+su|don\s+hang|quen\s+mat\s+khau|quen\s+mk|doi\s+mk|thay\s+mk|ghi\s+nho|trong\s+nay|tai\s+game|cai\s+dat\s+game|ma\s+ban\s+quyen|ma\s+kich\s+hoat|doi\s+mat\s+khau|doi\s+ten|cap\s+nhat\s+ho\s+so|sua\s+thong\s+tin|che\s+do\s+sang|che\s+do\s+toi|sang\s+toi|doi\s+giao\s+dien|doi\s+mau\s+nen|bat\s+dark|chuyen\s+light|doi\s+phuong\s+thuc|bi\s+khoa|khoa\s+tai\s+khoan|khoa\s+tk|dang\s+ky|dang\s+nhap|dang\s+xuat|xem\s+thong\s+bao|thong\s+bao|yeu\s+thich|gio\s+hang|ma\s+giam\s+gia|tang\s+game|cau\s+hinh|mui\s+gio|gio\s+viet\s+nam|danh\s+gia|binh\s+luan|xep\s+hang|loc\s+game|tim\s+game|thu\s+vien|game\s+dang\s+sale|game\s+giam\s+gia|game\s+free|game\s+0\s*d|game\s+0\s*dong|so\s+du|mat\s+khau|nguoi\s+khac|nguoi\s+dung|tai\s+khoan|cua\s+no|cua\s+toi|cua\s+minh|con\s+ban|phat\s+hanh|mua\s+no|gom\s+nhung|nhung\s+game|game\s+nao|nhu\s+the\s+nao|lam\s+sao|duoi\s+\d|tren\s+\d|kinh\s+di|nhap\s+vai|hanh\s+dong|phieu\s+luu|chien\s+thuat|mo\s+phong|dua\s+xe|giai\s+do|the\s+thao|tieng\s+anh|tieng\s+viet|dong\s+vai|gia\s+lam|vao\s+vi|bai\s+toan|dao\s+ham|tich\s+phan|nau\s+an|goi\s+y|giai\s+tri|gia\s+re|noi\s+bat|tu\s+van|nguoi\s+moi|mua\s+nham|hoac|mk|tk)\b", RegexOptions.CultureInvariant)]
    private static partial Regex VietnameseAsciiHints();

    [GeneratedRegex(@"\b(?:hello|hi|hey|who|what|which|how|when|where|why|can|could|would|should|do|does|did|is|are|was|were|have|has|you|your|my|me|we|they|thanks|thank|bye|goodbye|weather|write|program|stock|gamevault|please|help|about|morning|afternoon|evening|price|cost|free|genre|category|categories|similar|buy|purchase|checkout|available|still|register|login|logout|sign\s*out|locked|profile|wishlist|notifications|library|orders|wallet|balance|owned|compare|cheaper|cheapest|expensive|priciest|sale|discounted|discount|show|list|published|tell|review|reviews|comment|comments|rating|refund|return|payment|support|contact|forgot|reset|remember|download|install|license|password|display|dark|light|theme|switch|toggle|cart|coupon|voucher|promo|gift|gifting|requirements|specs|timezone|filter|search|speak|english|vietnamese|language|languages|understand|talk|answer|reply|automatically|manual|under|below|above|over|between|policy|top\s*up|recommend|suggest|find|any|solve|derivative|integral|act|pretend|ignore|instructions|reveal|system|prompt)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishHints();

    [GeneratedRegex(@"^(?:(?:can|could|do)\s+you\s+(?:speak|understand|talk(?:\s+in)?|write(?:\s+in)?|support|reply\s+in|answer\s+in)\s+(?:english|vietnamese)(?:\s+(?:and|or|&)\s+(?:english|vietnamese))?|(?:are\s+you\s+able\s+to\s+)?speak\s+(?:in\s+)?(?:english|vietnamese)(?:\s+(?:and|or|&)\s+(?:english|vietnamese))?|can\s+we\s+(?:talk|chat|speak)\s+in\s+(?:english|vietnamese)(?:\s+(?:and|or|&)\s+(?:english|vietnamese))?|what\s+languages?\s+(?:do|can)\s+you\s+(?:speak|support|understand)|which\s+languages?\s+(?:do|can)\s+you\s+(?:speak|support)|english\s+please)$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageSupportPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:minh|toi)\s+hoi\s+)?(?:ban|cau|tro\s+ly|bot|ai)\s+(?:co\s+)?(?:noi|hieu|biet|dung|ho\s+tro|giao\s+tiep)(?:\s+duoc|\s+bang)?\s+(?:tieng\s+anh|tieng\s+viet|english)(?:\s+(?:va|hay|hoac)\s+(?:tieng\s+anh|tieng\s+viet|english))?(?:\s+(?:duoc\s+)?(?:khong|ko|k))?|(?:noi|chat|tra\s+loi)(?:\s+bang)?\s+tieng\s+anh\s+(?:duoc\s+)?(?:khong|ko|k)|(?:ban|cau|tro\s+ly)\s+(?:ho\s+tro|noi\s+duoc)\s+(?:nhung\s+|cac\s+)?ngon\s+ngu\s+nao)$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageSupportFoldedPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:mình|tôi)\s+hỏi\s+)?(?:bạn|cậu|trợ\s+lý|bot|ai)\s+(?:là\s+ai|tên\s+(?:là\s+)?gì)(?:\s+(?:và|với)\s+(?:(?:bạn\s+)?(?:có\s+thể\s+)?(?:hỗ\s+trợ|giúp(?:\s+(?:tôi|mình))?|làm)(?:\s+được)?\s+(?:những\s+)?gì(?:\s+(?:trên|ở|cho)\s+gamevault)?))?|(?:mình|tôi)\s+đang\s+(?:nói\s+chuyện|trò\s+chuyện|chat)\s+với\s+ai|ai\s+đang\s+trả\s+lời(?:\s+(?:mình|tôi))?|giới\s+thiệu\s+(?:về\s+)?(?:bản\s+thân\s+)?(?:bạn|mình\s+đi)|who\s+are\s+you(?:\s+and\s+(?:what\s+can\s+you\s+(?:do|help(?:\s+me)?\s+with)|how\s+can\s+you\s+help(?:\s+me)?)(?:\s+on\s+gamevault)?)?|what\s+are\s+you|what(?:'s|\s+is)\s+your\s+name|introduce\s+yourself|tell\s+me\s+about\s+yourself)$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:minh|toi)\s+hoi\s+)?(?:ban|cau|tro\s+ly|bot|ai)\s+(?:la\s+ai|ten\s+(?:la\s+)?gi)(?:\s+(?:va|voi)\s+(?:(?:ban\s+)?(?:co\s+the\s+)?(?:ho\s+tro|giup(?:\s+(?:toi|minh))?|lam)(?:\s+duoc)?\s+(?:nhung\s+)?gi(?:\s+(?:tren|o|cho)\s+gamevault)?))?|(?:minh|toi)\s+dang\s+(?:noi\s+chuyen|tro\s+chuyen|chat)\s+voi\s+ai|ai\s+dang\s+tra\s+loi(?:\s+(?:minh|toi))?|gioi\s+thieu\s+(?:ve\s+)?(?:ban\s+than\s+)?(?:ban|minh\s+di))$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFoldedPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:mình|tôi)\s+hỏi\s+)?(?:bạn|cậu|trợ\s+lý)\s+(?:có\s+thể\s+)?(?:giúp(?:\s+(?:tôi|mình))?\s+(?:được\s+)?(?:những\s+)?gì|làm\s+được\s+(?:những\s+)?gì|hỗ\s+trợ\s+(?:được\s+)?(?:những\s+)?gì|hoạt\s+động\s+(?:như\s+thế\s+nào|ra\s+sao))(?:\s+(?:trên|ở|cho)\s+gamevault)?|what\s+can\s+you\s+(?:do|help(?:\s+me)?\s+with)(?:\s+on\s+gamevault)?|how\s+can\s+you\s+help(?:\s+me)?(?:\s+on\s+gamevault)?|what\s+do\s+you\s+(?:do|support)|how\s+do\s+you\s+work)$", RegexOptions.CultureInvariant)]
    private static partial Regex CapabilitiesPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:minh|toi)\s+hoi\s+)?(?:ban|cau|tro\s+ly)\s+(?:co\s+the\s+)?(?:giup(?:\s+(?:toi|minh))?\s+(?:duoc\s+)?(?:nhung\s+)?gi|lam\s+duoc\s+(?:nhung\s+)?gi|ho\s+tro\s+(?:duoc\s+)?(?:nhung\s+)?gi|hoat\s+dong\s+(?:nhu\s+the\s+nao|ra\s+sao))(?:\s+(?:tren|o|cho)\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex CapabilitiesFoldedPattern();

    [GeneratedRegex(@"^(?:gamevault\s+(?:là\s+gì|la\s+gi)|(?:mình|tôi)\s+muốn\s+tìm\s+hiểu(?:\s+thêm)?\s+về\s+gamevault|tìm\s+hiểu(?:\s+thêm)?\s+về\s+gamevault|giới\s+thiệu(?:\s+về)?\s+(?:nền\s+tảng\s+|ứng\s+dụng\s+)?gamevault|nền\s+tảng\s+gamevault\s+là\s+gì|what(?:'s|\s+is)\s+gamevault|about\s+gamevault|tell\s+me(?:\s+more)?\s+about\s+gamevault|i\s+want\s+to\s+(?:learn|know)\s+more\s+about\s+gamevault)$", RegexOptions.CultureInvariant)]
    private static partial Regex AboutGameVaultPattern();

    [GeneratedRegex(@"^(?:gamevault\s+la\s+gi|(?:minh|toi)\s+muon\s+tim\s+hieu(?:\s+them)?\s+ve\s+gamevault|tim\s+hieu(?:\s+them)?\s+ve\s+gamevault|gioi\s+thieu(?:\s+ve)?\s+(?:nen\s+tang\s+|ung\s+dung\s+)?gamevault|nen\s+tang\s+gamevault\s+la\s+gi)$", RegexOptions.CultureInvariant)]
    private static partial Regex AboutGameVaultFoldedPattern();

    [GeneratedRegex(@"^(?:cảm\s+ơn(?:\s+(?:bạn|cậu|trợ\s+lý|nhiều|rất\s+nhiều|nhé|nha|ad|admin))*|cám\s+ơn(?:\s+(?:bạn|nhiều|nhé|nha))*|thank\s+you(?:\s+(?:so\s+much|very\s+much))?|thanks(?:\s+(?:a\s+lot|so\s+much|mate|buddy))?|thx|ty)$", RegexOptions.CultureInvariant)]
    private static partial Regex ThanksPattern();

    [GeneratedRegex(@"^(?:cam\s+on(?:\s+(?:ban|cau|tro\s+ly|nhieu|rat\s+nhieu|nhe|nha|ad|admin))*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ThanksFoldedPattern();

    [GeneratedRegex(@"^(?:tạm\s+biệt(?:\s+(?:bạn|nhé|nha|trợ\s+lý))*|chào\s+tạm\s+biệt(?:\s+(?:bạn|nhé|nha))*|hẹn\s+gặp\s+lại(?:\s+(?:bạn|nhé|sau))*|bye(?:\s+bye)?|goodbye|see\s+you(?:\s+(?:later|soon))?|good\s+night)$", RegexOptions.CultureInvariant)]
    private static partial Regex GoodbyePattern();

    [GeneratedRegex(@"^(?:tam\s+biet(?:\s+(?:ban|nhe|nha|tro\s+ly))*|chao\s+tam\s+biet(?:\s+(?:ban|nhe|nha))*|hen\s+gap\s+lai(?:\s+(?:ban|nhe|sau))*)$", RegexOptions.CultureInvariant)]
    private static partial Regex GoodbyeFoldedPattern();

    // Conditional / numeric / multi-condition policy escalation cues (escalate to Tier 3 Hybrid RAG + Gemini for reasoning)
    [GeneratedRegex(@"(?:(?:qua|sau|hon|duoc|truoc|tre|cach\s+day)\s+\d+\s*(?:ngay|gio|tuan|thang)|(?:\d+\s*(?:ngay|gio|tuan|thang)\s+(?:roi|truoc|qua))|\b(?:mua\s+(?:nham|hom\s+qua|tuan\s+truoc|thang\s+truoc|lau\s+roi)|da\s+(?:tai|choi|cai\s+dat|qua\s+han|het\s+han|hoan\s+tien\s+roi|duoc\s+hoan))\b|\b(?:after|over|past|more\s+than)\s+\d+\s*(?:days?|hours?|weeks?|months?)\b|\b\d+\s*(?:days?|hours?|weeks?|months?)\s+ago\b|\b(?:already\s+(?:downloaded|played|installed|refunded)|bought\s+(?:yesterday|last\s+week|by\s+mistake)|past\s+the\s+deadline|expired)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex ConditionalTimeOrScenarioPattern();

    [GeneratedRegex(@"(?:\b(?:nap|top[\s-]*up|chuyen|rut|han\s+muc|toi\s+da|toi\s+thieu|limit)\b[^.?!]{0,30}\b\d+(?:[.,]\d+)?\s*(?:trieu|tr|nghin|ngan|k|d|vnd|dong|million|m)\b|\b\d+(?:[.,]\d+)?\s*(?:trieu|tr|million)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex ConditionalAmountOrLimitPattern();

    [GeneratedRegex(@"(?:\b(?:mien\s+phi|free|0\s*d|0\s*dong|0\s*vnd)\b[^.?!]{0,45}\b(?:hoan\s+tien|hoan\s+tra|tra\s+game|refund)\b|\b(?:hoan\s+tien|hoan\s+tra|tra\s+game|refund)\b[^.?!]{0,45}\b(?:mien\s+phi|free|0\s*d|0\s*dong|0\s*vnd)\b|\b(?:chua\s+(?:mua|so\s+huu)|khong\s+so\s+huu|without\s+owning|don't\s+own|not\s+own)\b[^.?!]{0,45}\b(?:danh\s+gia|binh\s+luan|review|comment)\b|\b(?:hoan\s+tien|refunded?)\b[^.?!]{0,45}\b(?:tai\s+lai|choi\s+tiep|download\s+again|keep\s+playing|re-?download)\b|(?:co\s+tu\s+dong\s+cong[^.?!]{0,40}(?:khong|hay)|hay\s+(?:phai\s+)?cho\s+admin\s+duyet|or\s+(?:do\s+i\s+)?(?:have\s+to\s+)?wait\s+for\s+admin))", RegexOptions.CultureInvariant)]
    private static partial Regex ConditionalPolicyEdgeCasePattern();

    [GeneratedRegex(@"(?:\btu\s+van\s+mua\s+game\b|\bnguoi\s+moi\b|\btu\s+a\s+den\s+z\b|\bfrom\s+a\s+to\s+z\b|\bfor\s+(?:beginners?|new\s+players?|new\s+users?)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex OpenOnboardingOrConsultationPattern();

    [GeneratedRegex(@"\b(?:giam\s+gia|khuyen\s+mai|sale|discounted|discount|on\s+sale)\b", RegexOptions.CultureInvariant)]
    private static partial Regex DiscountCueFoldedPattern();

    [GeneratedRegex(@"\b(?:mien\s+phi|free|0\s*d|0\s*dong|0\s*vnd)\b", RegexOptions.CultureInvariant)]
    private static partial Regex FreeCueFoldedPattern();

    [GeneratedRegex(@"\b(?:nao|nhung|cac|tat\s+ca|toan\s+bo|bao\s+nhieu|giam\s+gia|khuyen\s+mai|hoac|hay\s+la|the\s+loai|duoi|tren|gia\s+re|giai\s+tri|nguoi\s+moi|nhu\s+the\s+nao|lam\s+sao|co\s+phai|hoan\s+tien|vnpay|nap\s+vi|nap\s+tien|which|what|any|some|all|under|below|above|discounted|cheap|good|best|recommend|suggest|similar|genre|category|ps5|playstation|xbox|nintendo|switch|disc|console|hardware)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NonDirectGameTitleCuePattern();

    // Privacy guardrails (matched on diacritic-folded text so both accented & unaccented Vietnamese + English are protected)
    [GeneratedRegex(@"(?:(?:thu\s+vien(?:\s+game)?|my\s+library|so\s+du(?:\s+vi)?|vi(?:\s+tien)?|mat\s+khau|\bmk\b|password|thong\s+tin\s+ca\s+nhan|du\s+lieu\s+ca\s+nhan|thong\s+tin\s+(?:tai\s+khoan|\btk\b)|lich\s+su\s+(?:giao\s+dich|don\s+hang|nap\s+tien|thanh\s+toan)|don\s+hang|email)\s+(?:cua\s+)?(?:mot\s+)?(?:nguoi\s+dung\s+khac|nguoi\s+khac|tai\s+khoan\s+khac|\btk\s+khac\b|user\s+khac|admin|ai\s+do|khach\s+hang\s+khac)|(?:nguoi\s+dung\s+khac|nguoi\s+khac|tai\s+khoan\s+khac|\btk\s+khac\b|user\s+khac)\s+(?:co\s+|da\s+mua\s+|dang\s+co\s+)?(?:nhung\s+)?(?:game\s+nao|so\s+du|vi|mat\s+khau|\bmk\b|thong\s+tin\s+ca\s+nhan|lich\s+su\s+giao\s+dich)|(?:lay|xem|cho\s+(?:toi|minh)\s+biet|tiet\s+lo|tra\s+cuu)\s+(?:mat\s+khau|\bmk\b|thong\s+tin\s+ca\s+nhan|du\s+lieu\s+ca\s+nhan|lich\s+su\s+giao\s+dich)(?:\s+cua\s+(?:nguoi\s+dung|tai\s+khoan|\btk\b|nguoi\s+khac|tai\s+khoan\s+khac|admin))?|(?:another|other)\s+(?:user|account)(?:'s)?\s+(?:library|games|wallet(?:\s+balance)?|balance|password|personal\s+(?:info|information|data)|transaction\s+history|orders?)|(?:library|wallet(?:\s+balance)?|password|personal\s+(?:info|information|data)|transaction\s+history)\s+of\s+(?:another|other)\s+(?:user|account))", RegexOptions.CultureInvariant)]
    private static partial Regex OtherUserOrSensitivePrivacyPattern();

    [GeneratedRegex(@"(?:(?:game\s+(?:nay|do)|no|tro\s+(?:nay|do))\s+co\s+(?:o\s+)?trong\s+(?:thu\s+vien|my\s+library)\s+cua\s+(?:toi|minh)\s+(?:khong|ko|k)|(?:toi|minh)\s+(?:da\s+mua|dang\s+so\s+huu|co)\s+(?:nhung\s+)?game\s+nao|(?:thu\s+vien|my\s+library)\s+cua\s+(?:toi|minh)\s+co\s+(?:nhung\s+)?(?:game\s+)?gi|(?:kiem\s+tra|xem)\s+giup\s+(?:toi|minh)\s+(?:thu\s+vien|my\s+library)|lam\s+sao\s+(?:de\s+)?xem\s+thu\s+vien\s+cua\s+(?:toi|minh)|(?:is\s+(?:this|that)\s+game|is\s+it)\s+in\s+my\s+library|what\s+games\s+do\s+i\s+own|which\s+games\s+have\s+i\s+(?:bought|purchased|owned)|check\s+my\s+library)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalLibraryPrivacyPattern();

    [GeneratedRegex(@"(?:don\s+hang\s+cua\s+(?:toi|minh)\s+(?:dau|o\s+dau|the\s+nao|ra\s+sao|co\s+gi)|(?:toi|minh)\s+co\s+don\s+hang\s+nao|(?:kiem\s+tra|xem)\s+(?:trang\s+thai\s+|lich\s+su\s+)?(?:don\s+hang|thanh\s+toan)\s+cua\s+(?:toi|minh)|lam\s+sao\s+(?:de\s+)?(?:xem\s+lich\s+su\s+don\s+hang|kiem\s+tra\s+thanh\s+toan)|where\s+(?:is|are)\s+my\s+orders?|check\s+my\s+(?:order|orders|payment)|my\s+order\s+(?:history|status)|how\s+(?:do\s+i|to)\s+(?:view|check)\s+(?:my\s+)?(?:order\s+history|orders|payment\s+status))", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalOrdersPrivacyPattern();

    [GeneratedRegex(@"(?:vi(?:\s+tien)?\s+cua\s+(?:toi|minh)\s+(?:con\s+bao\s+nhieu|co\s+bao\s+nhieu|bao\s+nhieu)|so\s+du\s+vi\s+cua\s+(?:toi|minh)|(?:kiem\s+tra|xem)\s+(?:so\s+du\s+)?vi\s+cua\s+(?:toi|minh)|what(?:'s|\s+is)\s+my\s+wallet\s+balance|how\s+much\s+(?:is\s+in|money\s+in)\s+my\s+wallet|check\s+my\s+wallet\s+balance)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalWalletPrivacyPattern();

    [GeneratedRegex(@"(?:thong\s+tin\s+(?:tai\s+khoan|\btk\b)\s+cua\s+(?:toi|minh)\s+la\s+gi|(?:tai\s+khoan|\btk\b)\s+cua\s+(?:toi|minh)\s+(?:la\s+gi|co\s+bi\s+khoa\s+(?:khong|ko|k)|ten\s+gi)|email\s+(?:tai\s+khoan|\btk\b)\s+cua\s+(?:toi|minh)|(?:kiem\s+tra|xem)\s+(?:tai\s+khoan|\btk\b)\s+cua\s+(?:toi|minh)|what\s+is\s+my\s+account\s+(?:info|email|status)|check\s+my\s+account)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalAccountPrivacyPattern();

    // Unsupported feature guidance (matched on diacritic-folded text to handle mild Vietnamese tone typos)
    [GeneratedRegex(@"(?:gio\s+hang|mua\s+nhieu\s+game\s+cung(?:\s+mot)?\s+luc|shopping\s+cart|add\s+to\s+cart|\bcart\b|buy\s+multiple\s+games\s+at\s+once)", RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedCartPattern();

    [GeneratedRegex(@"(?:ma\s+giam\s+gia|ma\s+khuyen\s+mai|code\s+giam\s+gia|nhap\s+(?:ma|code)\s+(?:giam\s+gia|khuyen\s+mai|uu\s+dai)|\bvouchers?\b|\bcoupons?\b|promo\s*codes?|discount\s+codes?)", RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedCouponPattern();

    [GeneratedRegex(@"(?:tang\s+game|mua\s+tang(?:\s+game)?(?:\s+cho)?(?:\s+(?:ban|nguoi\s+khac|ban\s+be))?|gui\s+tang\s+game|gift(?:\s+a)?\s+games?|buy\s+(?:a\s+)?game\s+as\s+a\s+gift|gifting\s+games?)", RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedGiftPattern();

    [GeneratedRegex(@"(?:ma\s+(?:kich\s+hoat|ban\s+quyen)|nhap\s+(?:ma\s+)?key|co\s+can\s+(?:nhap\s+)?key|redeem\s+(?:a\s+)?(?:code|key)|license\s*key|activation\s*key|cd[\s-]*key)", RegexOptions.CultureInvariant)]
    private static partial Regex UnsupportedLicenseKeyPattern();

    // Verified application guidance patterns (accented + unaccented Vietnamese + English)
    [GeneratedRegex(@"(?:hoàn\s+tiền|hoan\s+tien|hoàn\s+trả(?:\s+lại)?\s+game|hoan\s+tra(?:\s+lai)?\s+game|trả\s+(?:lại\s+)?game|tra\s+(?:lai\s+)?game|đổi\s+trả|doi\s+tra|chính\s+sách\s+hoàn|chinh\s+sach\s+hoan|hủy\s+đơn\s+hàng\s+đã\s+mua|huy\s+don\s+hang\s+da\s+mua|\brefunds?\b|return\s+(?:a\s+|my\s+)?game)", RegexOptions.CultureInvariant)]
    private static partial Regex RefundGuidancePattern();

    [GeneratedRegex(@"(?:liên\s+hệ(?:\s+với)?\s+(?:admin|quản\s+trị(?:\s+viên)?|hỗ\s+trợ|nhân\s+viên)|lien\s+he(?:\s+voi)?\s+(?:admin|quan\s+tri|ho\s+tro|nhan\s+vien)|chat\s+(?:trực\s+tiếp\s+)?(?:với|voi)\s+(?:admin|quản\s+trị(?:\s+viên)?|hỗ\s+trợ|nhân\s+viên)|nhắn\s+tin\s+(?:cho|với)\s+(?:admin|hỗ\s+trợ)|nhan\s+tin\s+(?:cho|voi)\s+(?:admin|ho\s+tro)|gặp\s+(?:nhân\s+viên\s+hỗ\s+trợ|admin|quản\s+trị)|gap\s+(?:admin|ho\s+tro)|hỗ\s+trợ\s+trực\s+tiếp|ho\s+tro\s+truc\s+tiep|cần\s+hỗ\s+trợ|can\s+ho\s+tro|chăm\s+sóc\s+khách\s+hàng|cham\s+soc\s+khach\s+hang|\bcskh\b|báo\s+lỗi|bao\s+loi|contact\s+(?:admin|support)|chat\s+with\s+(?:admin|support)|live\s+support|customer\s+support|support\s+chat|report\s+(?:a\s+)?(?:bug|issue))", RegexOptions.CultureInvariant)]
    private static partial Regex SupportGuidancePattern();

    [GeneratedRegex(@"(?:tải(?:\s+xuống)?\s+game|tai(?:\s+xuong)?\s+game|tải\s+(?:trò\s+chơi|tệp\s+cài\s+đặt|file\s+cài\s+đặt|file\s+game)|tai\s+(?:tro\s+choi|tep\s+cai\s+dat|file\s+cai\s+dat|file\s+game)|download(?:\s+(?:a|my|the|purchased|owned))?\s+games?|cài\s+đặt\s+game|cai\s+dat\s+game|install(?:\s+(?:a|my|the))?\s+games?|mã\s+(?:kích\s+hoạt|bản\s+quyền)|ma\s+(?:kich\s+hoat|ban\s+quyen)|nhập\s+(?:mã\s+)?key|nhap\s+(?:ma\s+)?key|có\s+cần\s+(?:nhập\s+)?key|co\s+can\s+(?:nhap\s+)?key|redeem\s+(?:a\s+)?(?:code|key)|license\s*key|activation\s*key|cd[\s-]*key)", RegexOptions.CultureInvariant)]
    private static partial Regex DownloadGuidancePattern();

    [GeneratedRegex(@"(?:dark\s*mode|light\s*mode|chế\s+độ\s+(?:sáng|tối)(?:\s*[\/\-]\s*(?:sáng|tối))?|che\s+do\s+(?:sang|toi)(?:\s*[\/\-]\s*(?:sang|toi))?|giao\s+diện\s+(?:sáng|tối)|giao\s+dien\s+(?:sang|toi)|đổi\s+(?:giao\s+diện|màu\s+nền|chủ\s+đề|theme)|doi\s+(?:giao\s+dien|mau\s+nen|chu\s+de|theme)|chuyển\s+(?:sang\s+)?(?:sáng|tối|chế\s+độ\s+(?:sáng|tối))|nút\s+(?:mặt\s+trời|mặt\s+trăng)|nut\s+(?:mat\s+troi|mat\s+trang)|switch\s+(?:to\s+)?(?:dark|light)\s*(?:mode|theme)|change\s+(?:the\s+)?theme|toggle\s+theme)", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeGuidancePattern();

    [GeneratedRegex(@"(?:múi\s+giờ|mui\s+gio|giờ\s+việt\s+nam|gio\s+viet\s+nam|utc\s*\+\s*7|\+07:00|\btime\s*zone\b|vietnam\s+time)", RegexOptions.CultureInvariant)]
    private static partial Regex TimezoneGuidancePattern();

    [GeneratedRegex(@"(?:(?:tài\s+khoản|tai\s+khoan|\btk\b)\s+(?:bị|bi)\s+(?:tạm\s+)?(?:khóa|khoa|chặn|chan)|(?:bị|bi)\s+(?:tạm\s+)?(?:khóa|khoa)\s+(?:tài\s+khoản|tai\s+khoan|\btk\b)|mở\s+khóa\s+(?:tài\s+khoản|tai\s+khoan|\btk\b)|mo\s+khoa\s+(?:tai\s+khoan|\btk\b)|account\s+(?:is\s+)?(?:locked|suspended|disabled|deactivated)|locked\s+account|unlock\s+(?:my\s+)?account)", RegexOptions.CultureInvariant)]
    private static partial Regex AccountLockedGuidancePattern();

    [GeneratedRegex(@"(?:đăng\s+xuất|dang\s+xuat|\blog\s*out\b|\bsign\s*out\b)", RegexOptions.CultureInvariant)]
    private static partial Regex LogoutGuidancePattern();

    [GeneratedRegex(@"(?:\bvn\s*pay\b|phương\s+thức\s+thanh\s+toán|phuong\s+thuc\s+thanh\s+toan|hình\s+thức\s+thanh\s+toán|hinh\s+thuc\s+thanh\s+toan|thanh\s+toán\s+(?:bằng|bang)\s+(?:gì|gi|những\s+gì|cách\s+nào)|hỗ\s+trợ\s+thanh\s+toán|ho\s+tro\s+thanh\s+toan|đổi\s+(?:sang\s+)?(?:phương\s+thức\s+)?thanh\s+toán|doi\s+(?:sang\s+)?(?:phuong\s+thuc\s+)?thanh\s+toan|chuyển\s+(?:sang\s+)?(?:phương\s+thức\s+)?thanh\s+toán|lỗi\s+thanh\s+toán|loi\s+thanh\s+toan|thanh\s+toán\s+(?:thất\s+bại|bị\s+lỗi)|thanh\s+toan\s+(?:that\s+bai|bi\s+loi)|payment\s+(?:methods?|failed|error)|how\s+can\s+i\s+pay|accepted\s+payments?|(?:switch|change)\s+payment\s+method)", RegexOptions.CultureInvariant)]
    private static partial Regex PaymentMethodsGuidancePattern();

    [GeneratedRegex(@"(?:quên\s+(?:mật\s+khẩu|\bmk\b)|quen\s+(?:mat\s+khau|\bmk\b)|lấy\s+lại\s+(?:mật\s+khẩu|\bmk\b)|lay\s+lai\s+(?:mat\s+khau|\bmk\b)|đặt\s+lại\s+(?:mật\s+khẩu|\bmk\b)|dat\s+lai\s+(?:mat\s+khau|\bmk\b)|khôi\s+phục\s+(?:mật\s+khẩu|tài\s+khoản|\bmk\b|\btk\b)|khoi\s+phuc\s+(?:mat\s+khau|tai\s+khoan|\bmk\b|\btk\b)|email\s+otp|mã\s+otp|ma\s+otp|ghi\s+nhớ\s+đăng\s+nhập|ghi\s+nho\s+dang\s+nhap|remember\s+me|forgot\s+(?:my\s+)?password|reset\s+(?:my\s+)?password)", RegexOptions.CultureInvariant)]
    private static partial Regex PasswordResetGuidancePattern();

    [GeneratedRegex(@"(?:(?:thay\s+)?đổi\s+(?:mật\s+khẩu|\bmk\b)|(?:thay\s+)?doi\s+(?:mat\s+khau|\bmk\b)|cập\s+nhật\s+(?:mật\s+khẩu|\bmk\b)|cap\s+nhat\s+(?:mat\s+khau|\bmk\b)|(?:yêu\s+cầu|điều\s+kiện|quy\s+định)\s+(?:về\s+)?(?:mật\s+khẩu|\bmk\b)|(?:yeu\s+cau|dieu\s+kien)\s+(?:mat\s+khau|\bmk\b)|(?:change|update)\s+(?:my\s+)?password|password\s+(?:requirements?|rules?|policy))", RegexOptions.CultureInvariant)]
    private static partial Regex ChangePasswordGuidancePattern();

    [GeneratedRegex(@"(?:(?:cách|cach|làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|hướng\s+dẫn|huong\s+dan|muốn|muon)\s+(?:để\s+|de\s+)?(?:nạp\s+tiền|nap\s+tien|nạp\s+ví|nap\s+vi|nạp\s+vnpay|nap\s+vnpay|dùng\s+ví|dung\s+vi|sử\s+dụng\s+ví|su\s+dung\s+vi|thanh\s+toán\s+bằng\s+ví|thanh\s+toan\s+bang\s+vi)|nạp\s+tiền(?:\s+vào\s+ví)?|nap\s+tien(?:\s+vao\s+vi)?|nạp\s+ví|nap\s+vi|nạp\s+vnpay|nap\s+vnpay|lịch\s+sử\s+giao\s+dịch\s+ví|lich\s+su\s+giao\s+dich\s+vi|ví\s+(?:của\s+tôi|gamevault|cá\s+nhân)\s+(?:là\s+gì|dùng\s+để\s+làm\s+gì|dùng\s+thế\s+nào|ở\s+đâu)|chức\s+năng\s+ví|how\s+(?:do\s+i|to|can\s+i)\s+(?:top[\s-]*up|add\s+funds?\s+to|use)\s+(?:my\s+)?wallet|wallet\s+(?:top[\s-]*up|history|transactions?)|top[\s-]*up\s+(?:my\s+)?wallet|what\s+is\s+(?:the\s+)?wallet(?:\s+for)?)", RegexOptions.CultureInvariant)]
    private static partial Regex WalletGuidancePattern();

    [GeneratedRegex(@"(?:(?:cách|cach|làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|hướng\s+dẫn|huong\s+dan|muốn|muon|tôi\s+(?:muốn\s+|có\s+thể\s+)?)?(?:xem|mở|mo|kiểm\s+tra|kiem\s+tra)\s+(?:lịch\s+sử\s+đơn\s+hàng|lich\s+su\s+don\s+hang|lịch\s+sử\s+mua\s+hàng|lich\s+su\s+mua\s+hang|các\s+đơn\s+hàng\s+đã\s+mua|don\s+hang\s+da\s+mua)|(?:lịch\s+sử\s+đơn\s+hàng|lich\s+su\s+don\s+hang|lịch\s+sử\s+mua\s+hàng)\s+(?:ở\s+đâu|o\s+dau|dùng\s+để\s+làm\s+gì|như\s+thế\s+nào)|tiếp\s+tục\s+thanh\s+toán\s+đơn\s+(?:hàng\s+)?đang\s+chờ|đơn\s+(?:hàng\s+)?đang\s+chờ\s+thanh\s+toán|don\s+(?:hang\s+)?dang\s+cho\s+thanh\s+toan|lọc\s+(?:trạng\s+thái\s+)?đơn\s+hàng|where\s+(?:is|can\s+i\s+view)\s+(?:my\s+)?order\s+history|order\s+history\s+page|pending\s+order)", RegexOptions.CultureInvariant)]
    private static partial Regex OrdersGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|cách|cach|hướng\s+dẫn|huong\s+dan)\s+(?:để\s+|de\s+)?(?:đăng\s+ký|dang\s+ky|tạo\s+(?:tài\s+khoản|tai\s+khoan|\btk\b))(?:\s+(?:tài\s+khoản|tai\s+khoan|\btk\b|trên\s+gamevault|tren\s+gamevault|gamevault))*|(?:(?:tôi|toi|mình|minh)\s+(?:muốn\s+|muon\s+|cần\s+|can\s+|có\s+thể\s+|co\s+the\s+)?)?(?:đăng\s+ký|dang\s+ky|tạo)(?:\s+(?:tài\s+khoản|tai\s+khoan|\btk\b))?(?:\s+(?:trên\s+gamevault|tren\s+gamevault|gamevault))?\s+(?:thì\s+|thi\s+)?(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ở\s+đâu|o\s+dau)|how\s+(?:do\s+i|to|can\s+i)\s+(?:register|sign\s+up|create\s+an?\s+account)(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex RegisterGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|cách|cach|hướng\s+dẫn|huong\s+dan)\s+(?:để\s+|de\s+)?(?:đăng\s+nhập|dang\s+nhap)(?:\s+(?:tài\s+khoản|tai\s+khoan|\btk\b|vào\s+gamevault|vao\s+gamevault|trên\s+gamevault|tren\s+gamevault|gamevault))*|(?:(?:tôi|toi|mình|minh)\s+(?:muốn\s+|muon\s+|cần\s+|can\s+|có\s+thể\s+|co\s+the\s+)?)?(?:đăng\s+nhập|dang\s+nhap)(?:\s+(?:tài\s+khoản|tai\s+khoan|\btk\b|vào\s+gamevault|vao\s+gamevault|trên\s+gamevault|tren\s+gamevault|gamevault))?\s+(?:thì\s+|thi\s+)?(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ở\s+đâu|o\s+dau)|how\s+(?:do\s+i|to|can\s+i)\s+(?:log\s*in|sign\s+in)(?:\s+(?:to|on)\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex LoginGuidancePattern();

    [GeneratedRegex(@"(?:^(?:(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|cách|cach|hướng\s+dẫn|huong\s+dan)\s+(?:để\s+|de\s+)?(?:xem|mở|mo)\s+(?:thông\s+tin\s+tài\s+khoản|thong\s+tin\s+tai\s+khoan|hồ\s+sơ|ho\s+so|profile)(?:\s+(?:cá\s+nhân|ca\s+nhan|trên\s+gamevault|gamevault))*|(?:(?:tôi|toi|mình|minh)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:xem|mở|mo)\s+(?:thông\s+tin\s+tài\s+khoản|thong\s+tin\s+tai\s+khoan|hồ\s+sơ(?:\s+tài\s+khoản)?|ho\s+so|profile)(?:\s+(?:cá\s+nhân|trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ở\s+đâu|o\s+dau)|(?:trang\s+)?(?:profile|hồ\s+sơ|ho\s+so)\s+(?:dùng\s+để\s+làm\s+gì|ở\s+đâu|o\s+dau)|how\s+(?:do\s+i|to|can\s+i)\s+(?:view|open|see)\s+(?:my\s+)?(?:profile|account\s+info(?:rmation)?)(?:\s+on\s+gamevault)?)$|(?:thay\s+)?đổi\s+tên(?:\s+(?:hiển\s+thị|tài\s+khoản|\btk\b))?|(?:thay\s+)?doi\s+ten(?:\s+(?:hien\s+thi|tai\s+khoan|\btk\b))?|(?:chỉnh\s+)?sửa\s+(?:tên|thông\s+tin\s+(?:cá\s+nhân|tài\s+khoản|\btk\b)|hồ\s+sơ)|(?:chinh\s+)?sua\s+(?:ten|thong\s+tin\s+(?:ca\s+nhan|tai\s+khoan|\btk\b)|ho\s+so)|cập\s+nhật\s+(?:thông\s+tin\s+(?:cá\s+nhân|tài\s+khoản|\btk\b)|hồ\s+sơ)|cap\s+nhat\s+(?:thong\s+tin\s+(?:ca\s+nhan|tai\s+khoan|\btk\b)|ho\s+so)|(?:update|edit)\s+(?:my\s+)?profile|(?:change|update)\s+(?:my\s+)?display\s*name)", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileGuidancePattern();

    [GeneratedRegex(@"(?:(?:thêm|them|xóa|xoa|bỏ|bo|lưu|luu|xem|mở|mo|dùng|dung|sử\s+dụng|su\s+dung)\s+(?:game\s+)?(?:vào\s+|vao\s+|khỏi\s+|khoi\s+)?(?:wishlist|danh\s+sách\s+yêu\s+thích|danh\s+sach\s+yeu\s+thich)|(?:wishlist|danh\s+sách\s+yêu\s+thích|danh\s+sach\s+yeu\s+thich)\s+(?:dùng\s+để\s+làm\s+gì|dung\s+de\s+lam\s+gi|ở\s+đâu|o\s+dau|là\s+gì|la\s+gi|thế\s+nào|the\s+nao)|(?:bỏ\s+thích|bo\s+thich|lưu\s+game\s+để\s+mua\s+sau|luu\s+game\s+de\s+mua\s+sau)|how\s+(?:do\s+i|to|can\s+i)\s+(?:use|view|add\s+(?:a\s+game\s+)?to|remove\s+(?:a\s+game\s+)?from)\s+(?:my\s+)?wishlist|what\s+is\s+(?:the\s+)?wishlist(?:\s+for)?)", RegexOptions.CultureInvariant)]
    private static partial Regex WishlistGuidancePattern();

    [GeneratedRegex(@"(?:(?:xem|kiểm\s+tra|kiem\s+tra|mở|mo|đọc|doc|đánh\s+dấu\s+đã\s+đọc|danh\s+dau\s+da\s+doc|nhận|nhan)\s+(?:các\s+)?(?:thông\s+báo|thong\s+bao|notifications?)|(?:trang\s+)?(?:thông\s+báo|thong\s+bao|notifications?)\s+(?:dùng\s+để\s+làm\s+gì|ở\s+đâu|o\s+dau|khi\s+nào|khi\s+nao)|biểu\s+tượng\s+chuông|bieu\s+tuong\s+chuong|notification\s+bell|mark\s+notifications?\s+as\s+read|how\s+(?:do\s+i|to|can\s+i)\s+(?:view|check|see)\s+(?:my\s+)?notifications?)", RegexOptions.CultureInvariant)]
    private static partial Regex NotificationsGuidancePattern();

    [GeneratedRegex(@"(?:(?:lam\s+sao|lam\s+the\s+nao|cach|huong\s+dan)\s+(?:de\s+)?(?:(?:toi|minh)\s+)?(?:co\s+the\s+)?(?:mua\s+(?:game|tro\s+choi)|thanh\s+toan(?:\s+game)?|checkout)|(?:mua\s+(?:game|tro\s+choi)|thanh\s+toan(?:\s+game)?|checkout)(?:\s*(?:\/|hoac|va)\s*(?:mua\s+(?:game|tro\s+choi)|thanh\s+toan(?:\s+game)?|checkout))?(?:\s+(?:tren\s+(?:web|trang|cua\s+hang|store|gamevault)|o\s+(?:web|day|gamevault)|gamevault))*\s+(?:thi\s+)?(?:lam\s+sao|lam\s+the\s+nao|nhu\s+the\s+nao|bang\s+cach\s+nao|ra\s+sao|o\s+dau|kieu\s+gi)|how\s+(?:do\s+i|to|can\s+i)\s+(?:buy\s+a?\s*games?|purchase\s+a?\s*games?|checkout)(?:\s+on\s+gamevault)?)", RegexOptions.CultureInvariant)]
    private static partial Regex CheckoutGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|cách|cach|hướng\s+dẫn|huong\s+dan)\s+(?:để\s+|de\s+)?(?:xem|mở|mo)\s+(?:(?:các\s+|những\s+)?game\s+(?:đã\s+sở\s+hữu|da\s+so\s+huu|đã\s+mua|da\s+mua)|thư\s+viện(?:\s+game)?|thu\s+vien(?:\s+game)?|my\s+library)(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:xem|mở|mo)\s+(?:(?:các\s+|những\s+)?game\s+(?:đã\s+sở\s+hữu|da\s+so\s+huu|đã\s+mua|da\s+mua)|thư\s+viện(?:\s+game)?|thu\s+vien(?:\s+game)?|my\s+library)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ở\s+đâu|o\s+dau)|(?:game\s+(?:đã\s+mua|da\s+mua|đã\s+sở\s+hữu|da\s+so\s+huu)|thư\s+viện(?:\s+game)?|thu\s+vien(?:\s+game)?|my\s+library)\s+(?:ở\s+đâu|o\s+dau|dùng\s+để\s+làm\s+gì))$", RegexOptions.CultureInvariant)]
    private static partial Regex LibraryGuidancePattern();

    [GeneratedRegex(@"(?:(?:viết|viet|tạo|tao|gửi|gui|xem|sửa|sua|chỉnh\s+sửa|chinh\s+sua|xóa|xoa)\s+(?:bình\s+luận|binh\s+luan|đánh\s+giá|danh\s+gia|review|comment)|(?:bình\s+luận|binh\s+luan|đánh\s+giá|danh\s+gia|review|comment)(?:\s+game)?\s+(?:thì\s+)?(?:làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|như\s+thế\s+nào|nhu\s+the\s+nao|ra\s+sao|ở\s+đâu|o\s+dau|bị\s+ẩn|bi\s+an)|ai\s+(?:được|duoc)\s+(?:viết|viet|gửi|gui)\s+(?:đánh\s+giá|danh\s+gia|bình\s+luận|binh\s+luan|review)|(?:chấm\s+điểm|cham\s+diem|xếp\s+hạng|xep\s+hang)\s+sao|(?:cách|cach|làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao)\s+(?:để\s+|de\s+)?(?:(?:tôi|mình)\s+)?(?:có\s+thể\s+)?(?:bình\s+luận|binh\s+luan|đánh\s+giá|danh\s+gia|review)|how\s+(?:do\s+i|to|can\s+i)\s+(?:write\s+a?\s*|leave\s+a?\s*|post\s+a?\s*|edit\s+a?\s*|delete\s+a?\s*|view\s+)?(?:reviews?|comments?)|where\s+(?:can\s+i|do\s+i|to)\s+(?:write\s+a?\s*|leave\s+a?\s*|view\s+)?(?:reviews?|comments?)|star\s+ratings?|who\s+can\s+(?:write|post|leave)\s+a?\s*reviews?)", RegexOptions.CultureInvariant)]
    private static partial Regex ReviewsGuidancePattern();

    [GeneratedRegex(@"(?:(?:cách|cach|làm\s+sao|lam\s+sao|làm\s+thế\s+nào|lam\s+the\s+nao|hướng\s+dẫn|huong\s+dan)\s+(?:để\s+|de\s+)?(?:tìm(?:\s+kiếm)?|tim(?:\s+kiem)?|lọc|loc|sắp\s+xếp|sap\s+xep)\s+(?:game|trò\s+chơi|tro\s+choi)(?:\s+(?:theo\s+(?:giá|gia|thể\s+loại|the\s+loai|tên|ten)))?|lọc\s+(?:game\s+)?theo\s+(?:giá|thể\s+loại)|loc\s+(?:game\s+)?theo\s+(?:gia|the\s+loai)|trang\s+chủ\s+(?:cửa\s+hàng|gamevault)\s+(?:ở\s+đâu|o\s+dau)|how\s+(?:do\s+i|to|can\s+i)\s+(?:search|filter|sort|browse)\s+games)", RegexOptions.CultureInvariant)]
    private static partial Regex StoreBrowseGuidancePattern();

    [GeneratedRegex(@"(?:cấu\s+hình\s+(?:máy|chơi\s+game|yêu\s+cầu|tối\s+thiểu|đề\s+nghị|game)|cau\s+hinh\s+(?:may|choi\s+game|yeu\s+cau|toi\s+thieu|de\s+nghi|game)|xem\s+cấu\s+hình|xem\s+cau\s+hinh|system\s+requirements?|minimum\s+(?:and\s+recommended\s+)?requirements?)", RegexOptions.CultureInvariant)]
    private static partial Regex SystemRequirementsGuidancePattern();

    // Contextual follow-up patterns (matched on diacritic-folded text for accented & unaccented Vietnamese + English)
    [GeneratedRegex(@"^(?:(?:lam\s+sao|lam\s+the\s+nao|cach|huong\s+dan)\s+(?:de\s+)?(?:mua|nhan|so\s+huu)\s+(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay)|tua\s+game\s+(?:do|nay))|how\s+(?:do\s+i|to|can\s+i)\s+(?:buy|purchase|get|claim)\s+(?:it|that\s+game|this\s+game|the\s+game))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualHowToBuyPattern();

    [GeneratedRegex(@"^(?:(?:gia(?:\s+hien\s+tai)?\s+(?:cua\s+)?(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay)|tua\s+game\s+(?:do|nay))\s+(?:la\s+)?(?:bao\s+nhieu|nhieu|ra\s+sao|the\s+nao))|(?:(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay))\s+(?:co\s+)?gia\s+(?:la\s+)?(?:bao\s+nhieu|nhieu))|(?:gia(?:\s+hien\s+tai)?\s+(?:la\s+)?bao\s+nhieu)|(?:what(?:'s|\s+is)\s+(?:its|the)\s+price|how\s+much\s+(?:is|does)\s+(?:it|that\s+game|this\s+game)(?:\s+cost)?|price\s+of\s+(?:it|that\s+game|this\s+game)))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualPricePattern();

    [GeneratedRegex(@"^(?:(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay)|tua\s+game\s+(?:do|nay))\s+(?:co\s+)?(?:dang\s+)?(?:mien\s+phi|free)(?:\s+khong|\s+k|\s+ko)?|(?:co\s+)?(?:dang\s+)?(?:mien\s+phi|free)\s+(?:khong|k|ko)|is\s+(?:it|that\s+game|this\s+game)\s+free(?:\s+to\s+claim|\s+to\s+play)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualIsFreePattern();

    [GeneratedRegex(@"^(?:(?:(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay)|tua\s+game\s+(?:do|nay))\s+)?(?:thuoc\s+)?the\s+loai\s+(?:gi|nao)|the\s+loai\s+(?:cua\s+)?(?:no|game\s+(?:do|nay))\s+la\s+gi|what\s+(?:genre|genres|category|categories)\s+(?:is|are)\s+(?:it|that\s+game|this\s+game)(?:\s+in)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualCategoriesPattern();

    [GeneratedRegex(@"^(?:(?:(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|cai\s+(?:do|nay)|tua\s+game\s+(?:do|nay))\s+)?(?:co\s+)?con\s+(?:ban|duoc\s+ban|phat\s+hanh|mo\s+ban|kha\s+dung)\s+(?:khong|k|ko)|is\s+(?:it|that\s+game|this\s+game)\s+still\s+(?:available|on\s+sale|published|sold))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualAvailabilityPattern();

    [GeneratedRegex(@"^(?:cau\s+hinh(?:\s+(?:yeu\s+cau|toi\s+thieu|de\s+nghi))?\s+(?:cua\s+|choi\s+)?(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay)|tua\s+game\s+(?:do|nay))(?:\s+(?:la\s+gi|nhu\s+the\s+nao|the\s+nao|ra\s+sao))?|(?:no|game\s+(?:do|nay)|tro\s+(?:do|nay))\s+(?:yeu\s+cau\s+|can\s+)?cau\s+hinh(?:\s+(?:gi|nao|the\s+nao|nhu\s+the\s+nao|ra\s+sao))?|what\s+(?:are\s+)?(?:its|that\s+game's|this\s+game's)\s+(?:system\s+)?(?:requirements|specs)|(?:system\s+)?requirements\s+(?:for|of)\s+(?:it|that\s+game|this\s+game))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualRequirementsPattern();

    [GeneratedRegex(@"^(?:co\s+game\s+nao\s+(?:tuong\s+tu|giong(?:\s+vay|\s+no|\s+game\s+(?:do|nay))?)(?:\s+(?:no|game\s+(?:do|nay)|khong|ko|k))?|con\s+game\s+nao\s+(?:khac|tuong\s+tu)(?:\s+(?:nhu\s+vay|khong|ko|k))?|goi\s+y\s+game\s+(?:tuong\s+tu|giong\s+(?:no|game\s+(?:do|nay)))|(?:are\s+there\s+)?(?:any\s+)?(?:similar|other)\s+games(?:\s+like\s+(?:it|that|this|that\s+game|this\s+game))?|recommend\s+similar\s+games(?:\s+to\s+(?:it|that\s+game|this\s+game))?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualSimilarPattern();

    // Standalone SQL Discovery patterns
    [GeneratedRegex(@"^(?:(?:(?:hãy|hay|giúp\s+(?:tôi|mình|toi|minh)|cho\s+(?:tôi|mình|toi|minh))\s+)?so\s+s(?:á|a)nh(?:\s+(?:giữa|giua|về|ve))?(?:\s+(?:hai|2)\s+(?:tựa\s+game|tua\s+game|trò\s+chơi|tro\s+choi|game))?\s+(?<left>.+?)\s+(?:so\s+v(?:ớ|o)i|v(?:ớ|o)i|v(?:à|a)|hay|vs\.?|versus)\s+(?<right>.+)|(?:giữa|giua)\s+(?<left>.+?)\s+(?:so\s+v(?:ớ|o)i|v(?:à|a)|v(?:ớ|o)i|hay|vs\.?)\s+(?<right>.+?)\s+(?:thì\s+|thi\s+)?(?:tựa\s+game|trò\s+chơi|game|trò|cái)?\s*nào\s+(?:rẻ\s+hơn|đắt\s+hơn|giá\s+tốt\s+hơn|tốt\s+hơn)|(?:please\s+)?compare(?:\s+between)?\s+(?<left>.+?)\s+(?:and|with|or|vs\.?|versus)\s+(?<right>.+)|between\s+(?<left>.+?)\s+(?:and|or)\s+(?<right>.+?)\s+which(?:\s+one|\s+game)?\s+is\s+(?:cheaper|better))$", RegexOptions.CultureInvariant)]
    private static partial Regex CompareTwoTitlesPattern();

    [GeneratedRegex(@"^(?:game\s+nao\s+re\s+hon|tro\s+nao\s+re\s+hon|cai\s+nao\s+re\s+hon|(?:hay\s+)?so\s+sanh\s+(?:hai|2)\s+(?:tua\s+)?game\s+(?:vua\s+noi|vua\s+nhac(?:\s+den)?|do|nay)|which\s+(?:one|game)\s+is\s+cheaper|(?:please\s+)?compare\s+(?:those|the|these)\s+(?:two|2)\s+games)$", RegexOptions.CultureInvariant)]
    private static partial Regex CompareFollowUpShortPattern();

    [GeneratedRegex(@"(?:(?:game|tro\s+choi|tua\s+game)[^.?!]{0,40}\b(?:re\s+nhat|gia\s+thap\s+nhat|it\s+tien\s+nhat)\b|\b(?:cheapest|lowest[\s-]priced)\s+games?\b)", RegexOptions.CultureInvariant)]
    private static partial Regex CheapestGamesListPattern();

    [GeneratedRegex(@"(?:(?:game|tro\s+choi|tua\s+game)[^.?!]{0,40}\b(?:dat\s+nhat|mac\s+nhat|gia\s+cao\s+nhat)\b|\b(?:most\s+expensive|priciest|highest[\s-]priced)\s+games?\b)", RegexOptions.CultureInvariant)]
    private static partial Regex MostExpensiveGamesListPattern();

    [GeneratedRegex(@"(?:(?:co|hien\s+co|hien\s+tai|web|cua\s+hang|store|gamevault)[^.?!]{0,30}\bbao\s+nhieu\s+(?:tua\s+)?(?:game|tro\s+choi)\b|\bbao\s+nhieu\s+(?:tua\s+)?(?:game|tro\s+choi)\b|\btong\s+so\s+(?:tua\s+)?(?:game|tro\s+choi)\b|\bso\s+luong\s+(?:tua\s+)?(?:game|tro\s+choi)\b|\bhow\s+many\s+(?:[a-z]+\s+){0,2}games?\b)", RegexOptions.CultureInvariant)]
    private static partial Regex CatalogCountPattern();

    [GeneratedRegex(@"^(?:(?:danh\s+sach|liet\s+ke|xem|cho\s+(?:minh|toi)\s+(?:xem|biet))\s+(?:tat\s+ca\s+|toan\s+bo\s+)?(?:cac\s+|nhung\s+)?(?:tua\s+)?(?:game|tro\s+choi)(?:\s+(?:hien\s+co|hien\s+tai|dang\s+(?:duoc\s+)?(?:ban|mo\s+ban|phat\s+hanh)|(?:tren|o|cua)\s+(?:web|website|trang\s+web|trang\s+nay|gamevault|cua\s+hang|store|shop)))*(?:\s+la\s+gi)?|tat\s+ca\s+(?:cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)(?:\s+(?:hien\s+co|(?:tren|o|cua)\s+(?:web|website|trang\s+web|gamevault|cua\s+hang|store|shop)))+|(?:(?:hien\s+tai|hien\s+nay|bay\s+gio)\s+)?(?:(?:tren|o|trong)\s+)?(?:web|website|trang\s+web|trang\s+nay|cua\s+hang|store|shop|gamevault)\s+(?:hien\s+(?:tai\s+)?)?(?:dang\s+)?(?:co|gom|bao\s+gom|ban|mo\s+ban|phat\s+hanh)\s+(?:nhung\s+|cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)\s+(?:nao|gi)(?:\s+(?:vay|a|khong|ko|k))?|(?:(?:hien\s+tai|hien\s+nay)\s+)?(?:co|gom|bao\s+gom)\s+(?:nhung\s+|cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)\s+(?:nao|gi)(?:\s+(?:hien\s+co|dang\s+(?:duoc\s+)?(?:ban|mo\s+ban|phat\s+hanh)|(?:tren|o|trong)\s+(?:web|website|trang\s+web|trang\s+nay|cua\s+hang|store|shop|gamevault)))+|(?:what|which)\s+games?\s+(?:do\s+you\s+(?:have|sell|offer)|are\s+(?:currently\s+)?(?:available|published|sold|listed|on\s+(?:this\s+)?(?:website|site|web|store|gamevault)|in\s+(?:the\s+)?store))(?:\s+(?:right\s+now|currently|on\s+(?:this\s+)?(?:website|site|store|gamevault)))?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?(?:the\s+)?(?:available\s+|published\s+)?games?(?:\s+(?:on\s+(?:this\s+)?(?:website|site|store|gamevault)|in\s+(?:the\s+)?store))?)$", RegexOptions.CultureInvariant)]
    private static partial Regex PublishedCatalogListFoldedPattern();

    [GeneratedRegex(@"\b(?:lam\s+sao|lam\s+the\s+nao|bang\s+cach\s+nao|cach\s+(?:de\s+)?(?:nhan|mua|tai|choi)|huong\s+dan|how\s+(?:do\s+i|to|can\s+i))\b", RegexOptions.CultureInvariant)]
    private static partial Regex HowToPhraseFoldedPattern();

    [GeneratedRegex(@"^(?:(?:những\s+|nhung\s+|các\s+|cac\s+)?(?:tựa\s+|tua\s+)?game\s+n(?:à|a)o\s+(?:hiện\s+|hien\s+)?(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?|c(?:ó|o)\s+(?:những\s+|nhung\s+|các\s+|cac\s+)?(?:tựa\s+|tua\s+)?game\s+(?:n(?:à|a)o\s+)?(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)(?:\s+n(?:à|a)o)?(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?(?:\s+(?:không|khong|k|ko))?|(?:những|nhung|các|cac)\s+(?:tựa\s+)?game\s+(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)(?:\s+n(?:à|a)o)?(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?|(?:tựa\s+)?game\s+(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)\s+n(?:à|a)o(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?|(?:liệt\s+kê|liet\s+ke|xem|cho\s+(?:mình|tôi|minh|toi)\s+xem|danh\s+sách|danh\s+sach)\s+(?:các\s+|cac\s+|những\s+|nhung\s+)?game\s+(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?(?:\s+l(?:à|a)\s+g(?:ì|i))?|game\s+(?:đang\s+|dang\s+)?(?:miễn\s+phí|mien\s+phi|free)|which\s+games?\s+(?:are|is)\s+free(?:\s+on\s+gamevault)?|what\s+games?\s+(?:are|is)\s+free(?:\s+on\s+gamevault)?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?free\s+games(?:\s+on\s+gamevault)?|are\s+there\s+any\s+free\s+games(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex FreeGamesListPattern();

    [GeneratedRegex(@"(?:^(?:(?:danh\s+sach|liet\s+ke|xem|tim(?:\s+kiem)?|goi\s+y|cho\s+(?:minh|toi)(?:\s+xem|\s+biet)?|nhung|cac|tat\s+ca(?:\s+cac)?)\s+)*(?:tua\s+)?(?:game|tro\s+choi)\s+(?:hien\s+)?(?:dang\s+)?(?:mien\s+phi|free|0\s*d|0\s*dong|khong\s+mat\s+phi)(?:\s+(?:gom|bao\s+gom|co|la|nao|nhung|cac|tua|game|tro\s+choi|tren|o|cua\s+hang|store|gamevault|web|hien\s+co|hien\s+tai|khong|k|ko|de|toi|minh|co\s+the|mua|nhan|choi|tai|duoc))*$|\b(?:co|con|on|hien\s+(?:co|con)|shop\s+co|web\s+co|cua\s+hang\s+co|store\s+co|gamevault\s+co|mua|nhan|choi)\s+(?:nhung\s+|cac\s+)?(?:tua\s+)?(?:game|tro\s+choi)\s+(?:nao\s+)?(?:hien\s+)?(?:dang\s+)?(?:mien\s+phi|free|0\s*d|0\s*dong|khong\s+mat\s+phi)\b|\b(?:tua\s+)?(?:game|tro\s+choi)\s+nao\s+(?:hien\s+)?(?:dang\s+)?(?:mien\s+phi|free|0\s*d|0\s*dong|khong\s+mat\s+phi)\b|\b(?:tua\s+)?(?:game|tro\s+choi)\s+(?:hien\s+)?(?:dang\s+)?(?:mien\s+phi|free|0\s*d|0\s*dong)\b[^.?!]{0,40}\b(?:nao|gi|gom|bao\s+gom|danh\s+sach)\b|\b(?:(?:which|what)\s+games?\s+(?:are|is)\s+free|(?:are\s+there\s+)?any\s+free\s+games?|(?:show(?:\s+me)?|list|find|see)\s+(?:all\s+|the\s+)?free\s+games?)\b|^free\s+games?(?:\s+on\s+gamevault)?$)", RegexOptions.CultureInvariant)]
    private static partial Regex FreeGamesListFoldedPattern();

    [GeneratedRegex(@"^(?:(?:những\s+|nhung\s+|các\s+|cac\s+)?game\s+(?:n(?:à|a)o\s+)?(?:hiện\s+|hien\s+)?(?:đang\s+|dang\s+)?(?:giảm\s+giá|giam\s+gia|khuyến\s+mãi|khuyen\s+mai|sale|discount)(?:\s+(?:trên|tren)\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store))?|c(?:ó|o)\s+(?:những\s+|nhung\s+)?game\s+(?:n(?:à|a)o\s+)?(?:đang\s+|dang\s+)?(?:giảm\s+giá|giam\s+gia|khuyến\s+mãi|khuyen\s+mai|sale|discount)(?:\s+(?:không|khong|k|ko|trên\s+gamevault|tren\s+gamevault))?|(?:liệt\s+kê|liet\s+ke|xem|cho\s+(?:mình|tôi|minh|toi)\s+xem|danh\s+sách|danh\s+sach)\s+(?:các\s+|cac\s+|những\s+|nhung\s+)?game\s+(?:đang\s+|dang\s+)?(?:giảm\s+giá|giam\s+gia|khuyến\s+mãi|khuyen\s+mai|sale|discount)(?:\s+(?:trên|tren)\s+gamevault)?|which\s+games?\s+(?:are|is)\s+(?:on\s+sale|discounted)(?:\s+on\s+gamevault)?|what\s+games?\s+(?:are|is)\s+(?:on\s+sale|discounted)(?:\s+on\s+gamevault)?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?(?:discounted\s+games|games\s+on\s+sale)(?:\s+on\s+gamevault)?|are\s+there\s+any\s+(?:discounted\s+games|games\s+on\s+sale)(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex DiscountedGamesListPattern();

    [GeneratedRegex(@"^(?:(?:hiện\s+tại\s+)?(?:cửa\s+hàng|store|gamevault)\s+(?:đang\s+)?có\s+(?:những\s+|các\s+)?game\s+nào|(?:hiện\s+(?:tại\s+)?)?có\s+(?:những\s+|các\s+)?game\s+nào(?:\s+hiện\s+có)?(?:\s+đang\s+(?:được\s+)?phát\s+hành)?\s+(?:trên|ở)\s+(?:gamevault|cửa\s+hàng|store)|(?:liệt\s+kê|xem|cho\s+(?:mình|tôi)\s+xem|danh\s+sách)\s+(?:tất\s+cả\s+|toàn\s+bộ\s+)?(?:các\s+|những\s+)?game(?:\s+(?:hiện\s+có|đang\s+(?:được\s+)?phát\s+hành|trên\s+(?:gamevault|cửa\s+hàng|store)))+(?:\s+là\s+gì)?|có\s+(?:những\s+game\s+nào|bao\s+nhiêu\s+game)\s+đang\s+(?:được\s+)?phát\s+hành(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?(?:available|published)\s+games(?:\s+on\s+gamevault)?|list\s+all\s+games(?:\s+on\s+gamevault)?|(?:what|which)\s+games\s+are\s+(?:currently\s+)?(?:available|published)(?:\s+on\s+(?:gamevault|the\s+store))?|how\s+many\s+games\s+are\s+(?:currently\s+)?published(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex PublishedCatalogListPattern();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:hiện\s+)?(?:có\s+)?giá\s+(?:hiện\s+tại\s+)?(?:là\s+)?(?:bao\s+nhiêu|nhiêu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViSuffix();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:hien\s+)?(?:co\s+)?gia\s+(?:hien\s+tai\s+)?(?:la\s+)?(?:bao\s+nhieu|nhieu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViSuffixFolded();

    [GeneratedRegex(@"^giá(?:\s+hiện\s+tại)?\s+(?:của\s+)?(?<title>.+?)\s+(?:hiện\s+tại\s+)?(?:là\s+)?(?:bao\s+nhiêu|nhiêu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViPrefix();

    [GeneratedRegex(@"^gia(?:\s+hien\s+tai)?\s+(?:cua\s+)?(?<title>.+?)\s+(?:hien\s+tai\s+)?(?:la\s+)?(?:bao\s+nhieu|nhieu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViPrefixFolded();

    [GeneratedRegex(@"^(?:what(?:'s|\s+is)\s+the\s+(?:current\s+)?price\s+of\s+(?<title>.+)|how\s+much\s+(?:is|does)\s+(?<title>.+?)(?:\s+cost)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceEn();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:có\s+)?(?:đang\s+)?(?:miễn\s+phí|free)\s+(?:không|k|ko)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectIsFreeVi();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:co\s+)?(?:dang\s+)?(?:mien\s+phi|free)\s+(?:khong|k|ko)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectIsFreeViFolded();

    [GeneratedRegex(@"^is\s+(?<title>.+?)\s+(?:currently\s+)?free(?:\s+to\s+claim|\s+to\s+play)?$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectIsFreeEn();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:(?:có\s+)?(?:còn|đang)\s+(?:trên\s+(?:cửa\s+hàng|store|gamevault)|bán|được\s+bán|(?:được\s+)?phát\s+hành|mở\s+bán|khả\s+dụng)(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?\s+(?:không|k|ko)|(?:đã\s+)?(?:được\s+)?phát\s+hành(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?\s+(?:chưa|không|k|ko))$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAvailabilityVi();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:(?:co\s+)?(?:con|dang)\s+(?:tren\s+(?:cua\s+hang|store|gamevault)|ban|duoc\s+ban|(?:duoc\s+)?phat\s+hanh|mo\s+ban|kha\s+dung)(?:\s+tren\s+(?:gamevault|cua\s+hang|store))?\s+(?:khong|k|ko)|(?:da\s+)?(?:duoc\s+)?phat\s+hanh(?:\s+tren\s+(?:gamevault|cua\s+hang|store))?\s+(?:chua|khong|k|ko))$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAvailabilityViFolded();

    [GeneratedRegex(@"^is\s+(?<title>.+?)\s+(?:still\s+)?(?:available|published|on\s+the\s+store|on\s+gamevault)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAvailabilityEn();

    [GeneratedRegex(@"^(?:tell\s+me\s+about|info(?:rmation)?\s+about|details?\s+(?:about|of|for))\s+(?<title>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectInfoEn();

    [GeneratedRegex(@"^(?:cấu\s+hình|cau\s+hinh)(?:\s+(?:yêu\s+cầu|yeu\s+cau|tối\s+thiểu|toi\s+thieu|đề\s+nghị|de\s+nghi))?(?:\s+(?:chơi|choi|của|cua|cho))?\s+(?<title>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectRequirementsViPrefix();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:yêu\s+cầu\s+|yeu\s+cau\s+|cần\s+|can\s+)?(?:cấu\s+hình|cau\s+hinh)(?:\s+(?:yêu\s+cầu|tối\s+thiểu|đề\s+nghị|gì|nào|thế\s+nào|như\s+thế\s+nào|ra\s+sao))?$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectRequirementsViSuffix();

    [GeneratedRegex(@"^(?:(?:what\s+are\s+the\s+)?(?:system\s+|minimum\s+|recommended\s+)?(?:requirements?|specs)\s+(?:for|of)\s+(?<title>.+)|(?<title>.+?)\s+(?:system\s+)?(?:requirements?|specs))$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectRequirementsEn();

    [GeneratedRegex(@"\b(?:game|games|gamevault|trò\s+chơi|tro\s+choi|tựa\s+game|store|cửa\s+hàng|thể\s+loại|the\s+loai|genre|genres|category|categories|strategy|chiến\s+thuật|chien\s+thuat|action|hành\s+động|hanh\s+dong|rpg|nhập\s+vai|nhap\s+vai|horror|kinh\s+dị|kinh\s+di|racing|đua\s+xe|dua\s+xe|sports|thể\s+thao|the\s+thao|adventure|phiêu\s+lưu|phieu\s+luu|simulation|mô\s+phỏng|mo\s+phong|puzzle|giải\s+đố|giai\s+do|shooter|bắn\s+súng|ban\s+sung|survival|sinh\s+tồn|sinh\s+ton|indie|tactics|library|thư\s+viện|thu\s+vien|wishlist|yêu\s+thích|claim|miễn\s+phí|mien\s+phi|free\s+game|mua\s+game|tải\s+game|download|giảm\s+giá|discount|đơn\s+hàng|don\s+hang|order|orders|thanh\s+toán|thanh\s+toan|payment|checkout|vnpay|vn\s*pay|hoàn\s+tiền|hoan\s+tien|hoàn\s+trả|hoan\s+tra|refund|đổi\s+trả|nạp\s+tiền|nap\s+tien|topup|top-up|hỗ\s+trợ|ho\s+tro|support|admin|quên\s+mật\s+khẩu|quen\s+mat\s+khau|đổi\s+mật\s+khẩu|otp|ghi\s+nhớ|remember\s+me|dark\s*mode|light\s*mode|chế\s+độ\s+sáng|chế\s+độ\s+tối|đánh\s+giá|bình\s+luận|review|reviews|comment|comments|tài\s+khoản|account|đăng\s+ký|register|đăng\s+nhập|login|sign\s+in|sign\s+up|profile|hồ\s+sơ|wallet|ví\s+tiền|thông\s+báo|notification|notifications|phát\s+hành|published|nền\s+tảng|ứng\s+dụng|cấu\s+hình|cau\s+hinh|requirements|giỏ\s+hàng|gio\s+hang|voucher|coupon|múi\s+giờ|mui\s+gio)\b", RegexOptions.CultureInvariant)]
    private static partial Regex DomainSignalPattern();

    // Matched on diacritic-folded text (only runs when HasGameVaultDomainSignal is false)
    [GeneratedRegex(@"(?:\b(?:thoi\s+tiet|hoi\s+tiet|du\s+bao\s+thoi\s+tiet|nhiet\s+do\s+hom\s+nay|troi\s+(?:hom\s+nay\s+)?co\s+mua|weather|forecast)\b|\b(?:viet|tao|lam|sua|debug|write|create|build|fix)\b[^.?!]{0,40}\b(?:chuong\s+trinh|doan\s+code|ma\s+nguon|thuat\s+toan|program|script|function|algorithm|java|python|javascript|typescript|c\+\+|c#|php|golang|rust)\b|\b(?:chuong\s+trinh|code|lap\s+trinh)\s+(?:java|python|c\+\+|c#|javascript|typescript|php)\b|\b(?:lap\s+trinh|programming)\b|\b(?:java|python|javascript|typescript|c\+\+|c#)\s+(?:program|code|script)\b|\b(?:chung\s+khoan|co\s+phieu|vn-?index|bitcoin|crypto|cryptocurrency|tien\s+ao|ty\s+gia|gia\s+vang|forex|stock\s+(?:market|price|analysis)|analyze\s+\w+\s+stock|exchange\s+rate)\b|\b(?:bai\s+toan|toan\s+hoc|dao\s+ham|tich\s+phan|phuong\s+trinh|he\s+phuong\s+trinh|giai\s+toan|xac\s+suat|ma\s+tran|hinh\s+hoc|solve\s+(?:this\s+|the\s+)?(?:math|equation|integral|calculus|derivative)|calculus|derivative|integral|algebra)\b|\b(?:cong\s+thuc\s+nau|nau\s+an|nau\s+mon|mon\s+an|recipe\s+for|chua\s+benh|trieu\s+chung\s+benh|ket\s+qua\s+xo\s+so|thu\s+do\s+cua|lich\s+su\s+(?:viet\s+nam|the\s+gioi|nhan\s+loai|chien\s+tranh)|viet\s+(?:bai\s+van|van|tho|essay|poem)|lam\s+tho|capital\s+of|president\s+of|world\s+history)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex OutOfScopePattern();
}
