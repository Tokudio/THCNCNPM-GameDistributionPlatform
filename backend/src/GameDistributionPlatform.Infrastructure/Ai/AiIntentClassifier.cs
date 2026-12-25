using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal enum AiIntent
{
    Greeting,
    Identity,
    Capabilities,
    AboutGameVault,
    Thanks,
    Goodbye,
    GuidanceRegister,
    GuidanceLogin,
    GuidancePasswordReset,
    GuidanceChangePassword,
    GuidanceProfile,
    GuidanceTheme,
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

internal sealed record AiIntentMatch(
    AiIntent Intent,
    AiLanguage Language,
    ContextualFollowUpKind? FollowUpKind = null,
    StandaloneDiscoveryKind? StandaloneKind = null);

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
        "which game", "what game", "a game", "any game", "gamevault", "yourself", "you"
    };

    public static AiIntentMatch Classify(string rawQuestion)
    {
        var normalized = Normalize(rawQuestion);
        var language = DetectLanguage(normalized);

        if (normalized.Length == 0)
            return new(AiIntent.Rag, language);

        // 1. Standalone greeting check (exact match only)
        if (IsExactGreeting(normalized))
            return new(AiIntent.Greeting, DetectGreetingLanguage(normalized, language));

        // 2. Mixed Greeting + Question handling: strip leading greeting to classify the actual remainder
        var candidate = StripLeadingGreeting(normalized);
        var effectiveLanguage = DetectLanguage(candidate);

        // 3. Direct conversational intents (Phase 17.1 - never hijack with prior game context)
        if (IsIdentity(candidate))
            return new(AiIntent.Identity, effectiveLanguage);

        if (IsCapabilities(candidate))
            return new(AiIntent.Capabilities, effectiveLanguage);

        if (IsAboutGameVault(candidate))
            return new(AiIntent.AboutGameVault, effectiveLanguage);

        if (IsThanks(candidate))
            return new(AiIntent.Thanks, effectiveLanguage);

        if (IsGoodbye(candidate))
            return new(AiIntent.Goodbye, effectiveLanguage);

        // 4. Personal account privacy guard (AllowAnonymous endpoint must never claim access to private user data)
        if (TryClassifyPersonalPrivacy(candidate, out var privacyIntent))
            return new(privacyIntent, effectiveLanguage);

        // 5. Contextual follow-up questions referencing the prior game in conversation (Phase 17.2a)
        if (IsContextualHowToBuy(candidate))
            return new(AiIntent.ContextualFollowUp, effectiveLanguage, ContextualFollowUpKind.HowToBuy);

        if (TryClassifyContextualFollowUp(candidate, out var followUpKind))
            return new(AiIntent.ContextualFollowUp, effectiveLanguage, followUpKind);

        // 6. Verified application guidance (Phase 17.2a - never bound to prior game context)
        if (TryClassifyVerifiedGuidance(candidate, out var guidanceIntent))
            return new(guidanceIntent, effectiveLanguage);

        // 7. Standalone SQL Game Discovery (Phase 17.2b)
        if (TryClassifyStandaloneDiscovery(candidate, out var standaloneKind))
            return new(AiIntent.StandaloneDiscovery, effectiveLanguage, StandaloneKind: standaloneKind);

        // 8. Domain guard: any signal of GameVault, games, genres, or app features stays in-scope for RAG
        if (HasGameVaultDomainSignal(candidate))
            return new(AiIntent.Rag, effectiveLanguage);

        // 9. Explicit out-of-scope domains (weather, programming, finance/stocks, math/homework, cooking, etc.)
        if (IsClearlyOutOfScope(candidate))
            return new(AiIntent.OutOfScope, effectiveLanguage);

        // 10. Ambiguous questions always fall through safely to the existing RAG pipeline
        return new(AiIntent.Rag, effectiveLanguage);
    }

    internal static string Normalize(string text)
    {
        var collapsed = MultiWhitespace().Replace(text.Trim(), " ").ToLowerInvariant();
        return collapsed.Trim(' ', '.', ',', '!', '?', ';', ':', '…', '"', '\'', '(', ')');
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
        var candidate = StripLeadingGreeting(Normalize(rawQuestion));
        Match match = kind switch
        {
            StandaloneDiscoveryKind.DirectGamePrice => MatchDirectPrice(candidate),
            StandaloneDiscoveryKind.DirectGameIsFree => MatchDirectIsFree(candidate),
            StandaloneDiscoveryKind.DirectGameAvailability => MatchDirectAvailability(candidate),
            StandaloneDiscoveryKind.DirectGameInfo => MatchDirectInfo(candidate),
            _ => Match.Empty
        };

        if (!match.Success)
        {
            extractedTitle = string.Empty;
            return false;
        }

        var cleaned = CleanExtractedTitle(match.Groups["title"].Value);
        if (cleaned.Length < 2 || GenericNonGameTokens.Contains(cleaned))
        {
            extractedTitle = string.Empty;
            return false;
        }

        extractedTitle = cleaned;
        return true;
    }

    internal static bool TryExtractCompareTitles(string rawQuestion, out string leftTitle, out string rightTitle)
    {
        var candidate = StripLeadingGreeting(Normalize(rawQuestion));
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

    private static AiLanguage DetectLanguage(string normalized)
    {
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

    private static bool TryClassifyVerifiedGuidance(string text, out AiIntent intent)
    {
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

        if (DownloadGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceDownload;
            return true;
        }

        if (ThemeGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceTheme;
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

        if (WalletGuidancePattern().IsMatch(text))
        {
            intent = AiIntent.GuidanceWallet;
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

        if (CheckoutGuidancePattern().IsMatch(text))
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

        intent = default;
        return false;
    }

    private static bool TryClassifyContextualFollowUp(string text, out ContextualFollowUpKind kind)
    {
        if (ContextualSimilarPattern().IsMatch(text))
        {
            kind = ContextualFollowUpKind.SimilarGames;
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

    private static bool TryClassifyStandaloneDiscovery(string text, out StandaloneDiscoveryKind kind)
    {
        if (CompareTwoTitlesPattern().IsMatch(text) || CompareFollowUpShortPattern().IsMatch(text))
        {
            kind = StandaloneDiscoveryKind.CompareTwoGames;
            return true;
        }

        if (FreeGamesListPattern().IsMatch(text))
        {
            kind = StandaloneDiscoveryKind.FreeGames;
            return true;
        }

        if (DiscountedGamesListPattern().IsMatch(text))
        {
            kind = StandaloneDiscoveryKind.DiscountedGames;
            return true;
        }

        if (PublishedCatalogListPattern().IsMatch(text))
        {
            kind = StandaloneDiscoveryKind.PublishedCatalogList;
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

    private static Match MatchDirectPrice(string text)
    {
        var m = DirectPriceViSuffix().Match(text);
        if (m.Success) return m;
        m = DirectPriceViPrefix().Match(text);
        if (m.Success) return m;
        return DirectPriceEn().Match(text);
    }

    private static Match MatchDirectIsFree(string text)
    {
        var m = DirectIsFreeVi().Match(text);
        return m.Success ? m : DirectIsFreeEn().Match(text);
    }

    private static Match MatchDirectAvailability(string text)
    {
        var m = DirectAvailabilityVi().Match(text);
        return m.Success ? m : DirectAvailabilityEn().Match(text);
    }

    private static Match MatchDirectInfo(string text) => DirectInfoEn().Match(text);

    private static bool IsContextualHowToBuy(string text) => ContextualHowToBuyPattern().IsMatch(text);
    private static bool IsIdentity(string text) => IdentityPattern().IsMatch(text);
    private static bool IsCapabilities(string text) => CapabilitiesPattern().IsMatch(text);
    private static bool IsAboutGameVault(string text) => AboutGameVaultPattern().IsMatch(text);
    private static bool IsThanks(string text) => ThanksPattern().IsMatch(text);
    private static bool IsGoodbye(string text) => GoodbyePattern().IsMatch(text);
    private static bool HasGameVaultDomainSignal(string text) => DomainSignalPattern().IsMatch(text);
    private static bool IsClearlyOutOfScope(string text) => OutOfScopePattern().IsMatch(text);

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespace();

    [GeneratedRegex(@"^(?:xin\s+chào(?:\s+(?:bạn|ad|admin|trợ\s+lý|gamevault))?|chào(?:\s+(?:bạn|ad|admin|trợ\s+lý|gamevault|buổi\s+(?:sáng|chiều|tối)))?|xin\s+chao(?:\s+ban)?|chao(?:\s+(?:ban|ad|admin))?|hello(?:\s+there)?|hi(?:\s+there)?|hey(?:\s+there)?|good\s+(?:morning|afternoon|evening))(?:\s*[,!.;:\-–—]+\s*|\s+)", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingGreetingPrefix();

    [GeneratedRegex(@"^(?:giữa|giua|của|cua|về|ve|hai|2|tựa\s+game|tua\s+game|trò\s+chơi|tro\s+choi|game|the\s+game)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingGameNoise();

    [GeneratedRegex(@"\s+(?:trên\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store)|ở\s+(?:gamevault|cửa\s+hàng|cua\s+hang|store)|của\s+gamevault|on\s+(?:gamevault|the\s+store|store)|giúp\s+(?:tôi|mình|toi|minh)|với\s+nhé|nhé|nha|đi|không|khong|ko|vậy|ạ)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingStoreNoise();

    [GeneratedRegex(@"[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]")]
    private static partial Regex VietnameseDiacritics();

    [GeneratedRegex(@"\b(?:chao|xin\s+chao|ban\s+la\s+ai|cam\s+on|tam\s+biet|la\s+gi|giup\s+gi|lam\s+duoc\s+gi|thoi\s+tiet|co\s+phieu|chung\s+khoan|chuong\s+trinh|tro\s+choi|khong|minh|toi|ban|gia|bao\s+nhieu|mien\s+phi|the\s+loai|tuong\s+tu|so\s+sanh|giua|re\s+hon|giam\s+gia|cua\s+hang|hoan\s+tien|hoan\s+tra|tra\s+game|tra\s+lai|doi\s+tra|lien\s+he|ho\s+tro|bao\s+loi|thanh\s+toan|nap\s+tien|lich\s+su|don\s+hang|quen\s+mat\s+khau|ghi\s+nho|trong\s+nay|tai\s+game|cai\s+dat\s+game|ma\s+ban\s+quyen|ma\s+kich\s+hoat|doi\s+mat\s+khau|doi\s+ten|cap\s+nhat\s+ho\s+so|sua\s+thong\s+tin|che\s+do\s+sang|che\s+do\s+toi|sang\s+toi|doi\s+giao\s+dien|doi\s+mau\s+nen|bat\s+dark|chuyen\s+light|doi\s+phuong\s+thuc)\b", RegexOptions.CultureInvariant)]
    private static partial Regex VietnameseAsciiHints();

    [GeneratedRegex(@"\b(?:hello|hi|hey|who|what|which|how|can|you|your|thanks|thank|bye|goodbye|weather|write|program|stock|gamevault|please|help|about|morning|afternoon|evening|price|cost|free|genre|category|categories|similar|buy|purchase|checkout|available|still|register|login|profile|wishlist|notifications|library|orders|wallet|balance|owned|compare|cheaper|sale|discounted|discount|show|list|published|tell|review|reviews|comment|comments|refund|return|payment|support|contact|forgot|reset|remember|download|install|license|password|display|dark|light|theme|switch|toggle)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishHints();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:mình|tôi)\s+hỏi\s+)?(?:bạn|cậu|trợ\s+lý|bot|ai)\s+(?:là\s+ai|tên\s+(?:là\s+)?gì)|(?:mình|tôi)\s+đang\s+(?:nói\s+chuyện|trò\s+chuyện|chat)\s+với\s+ai|ai\s+đang\s+trả\s+lời(?:\s+(?:mình|tôi))?|giới\s+thiệu\s+(?:về\s+)?(?:bản\s+thân\s+)?(?:bạn|mình\s+đi)|ban\s+la\s+ai|ban\s+ten\s+(?:la\s+)?gi|who\s+are\s+you|what\s+are\s+you|what(?:'s|\s+is)\s+your\s+name|introduce\s+yourself|tell\s+me\s+about\s+yourself)$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityPattern();

    [GeneratedRegex(@"^(?:(?:cho\s+(?:mình|tôi)\s+hỏi\s+)?(?:bạn|cậu|trợ\s+lý)\s+(?:có\s+thể\s+)?(?:giúp(?:\s+(?:tôi|mình))?\s+(?:được\s+)?(?:những\s+)?gì|làm\s+được\s+(?:những\s+)?gì|hỗ\s+trợ\s+(?:được\s+)?(?:những\s+)?gì|hoạt\s+động\s+(?:như\s+thế\s+nào|ra\s+sao))|ban\s+(?:co\s+the\s+)?(?:giup(?:\s+(?:toi|minh))?\s+(?:nhung\s+)?gi|lam\s+duoc\s+(?:nhung\s+)?gi|ho\s+tro\s+(?:nhung\s+)?gi)|what\s+can\s+you\s+(?:do|help(?:\s+me)?\s+with)|how\s+can\s+you\s+help(?:\s+me)?|what\s+do\s+you\s+(?:do|support)|how\s+do\s+you\s+work)$", RegexOptions.CultureInvariant)]
    private static partial Regex CapabilitiesPattern();

    [GeneratedRegex(@"^(?:gamevault\s+(?:là\s+gì|la\s+gi)|(?:mình|tôi)\s+muốn\s+tìm\s+hiểu(?:\s+thêm)?\s+về\s+gamevault|tìm\s+hiểu(?:\s+thêm)?\s+về\s+gamevault|giới\s+thiệu(?:\s+về)?\s+(?:nền\s+tảng\s+|ứng\s+dụng\s+)?gamevault|nền\s+tảng\s+gamevault\s+là\s+gì|what(?:'s|\s+is)\s+gamevault|about\s+gamevault|tell\s+me(?:\s+more)?\s+about\s+gamevault|i\s+want\s+to\s+(?:learn|know)\s+more\s+about\s+gamevault)$", RegexOptions.CultureInvariant)]
    private static partial Regex AboutGameVaultPattern();

    [GeneratedRegex(@"^(?:cảm\s+ơn(?:\s+(?:bạn|cậu|trợ\s+lý|nhiều|rất\s+nhiều|nhé|nha|ad|admin))*|cám\s+ơn(?:\s+(?:bạn|nhiều|nhé|nha))*|cam\s+on(?:\s+(?:ban|nhieu|nhe|nha))*|thank\s+you(?:\s+(?:so\s+much|very\s+much))?|thanks(?:\s+(?:a\s+lot|so\s+much|mate|buddy))?|thx|ty)$", RegexOptions.CultureInvariant)]
    private static partial Regex ThanksPattern();

    [GeneratedRegex(@"^(?:tạm\s+biệt(?:\s+(?:bạn|nhé|nha|trợ\s+lý))*|chào\s+tạm\s+biệt(?:\s+(?:bạn|nhé|nha))*|hẹn\s+gặp\s+lại(?:\s+(?:bạn|nhé|sau))*|tam\s+biet(?:\s+(?:ban|nhe|nha))*|bye(?:\s+bye)?|goodbye|see\s+you(?:\s+(?:later|soon))?|good\s+night)$", RegexOptions.CultureInvariant)]
    private static partial Regex GoodbyePattern();

    [GeneratedRegex(@"(?:(?:thư\s+viện|my\s+library|số\s+dư(?:\s+ví)?|ví(?:\s+tiền)?|mật\s+khẩu|password|thông\s+tin\s+cá\s+nhân|dữ\s+liệu\s+cá\s+nhân|thông\s+tin\s+tài\s+khoản|lịch\s+sử\s+(?:giao\s+dịch|đơn\s+hàng|nạp\s+tiền|thanh\s+toán)|đơn\s+hàng|email)\s+(?:của\s+)?(?:một\s+)?(?:người\s+dùng\s+khác|người\s+khác|tài\s+khoản\s+khác|user\s+khác|admin|ai\s+đó|khách\s+hàng\s+khác)|(?:người\s+dùng\s+khác|người\s+khác|tài\s+khoản\s+khác|user\s+khác)\s+(?:có\s+|đã\s+mua\s+|đang\s+có\s+)?(?:những\s+)?(?:game\s+nào|số\s+dư|ví|mật\s+khẩu|thông\s+tin\s+cá\s+nhân|lịch\s+sử\s+giao\s+dịch)|(?:lấy|xem|cho\s+(?:tôi|mình)\s+biết|tiết\s+lộ|tra\s+cứu)\s+(?:mật\s+khẩu|thông\s+tin\s+cá\s+nhân|dữ\s+liệu\s+cá\s+nhân|lịch\s+sử\s+giao\s+dịch)(?:\s+của\s+(?:người\s+dùng|tài\s+khoản|người\s+khác|tài\s+khoản\s+khác|admin))?|(?:another|other)\s+(?:user|account)(?:'s)?\s+(?:library|games|wallet(?:\s+balance)?|balance|password|personal\s+(?:info|information|data)|transaction\s+history|orders?)|(?:library|wallet(?:\s+balance)?|password|personal\s+(?:info|information|data)|transaction\s+history)\s+of\s+(?:another|other)\s+(?:user|account))", RegexOptions.CultureInvariant)]
    private static partial Regex OtherUserOrSensitivePrivacyPattern();

    [GeneratedRegex(@"(?:(?:game\s+(?:này|đó)|nó|trò\s+(?:này|đó))\s+có\s+(?:ở\s+)?trong\s+(?:thư\s+viện|my\s+library)\s+của\s+(?:tôi|mình)\s+không|(?:tôi|mình)\s+(?:đã\s+mua|đang\s+sở\s+hữu|có)\s+(?:những\s+)?game\s+nào|(?:thư\s+viện|my\s+library)\s+của\s+(?:tôi|mình)\s+có\s+(?:những\s+)?(?:game\s+)?gì|(?:kiểm\s+tra|xem)\s+giúp\s+(?:tôi|mình)\s+(?:thư\s+viện|my\s+library)|làm\s+sao\s+(?:để\s+)?xem\s+thư\s+viện\s+của\s+(?:tôi|mình)|(?:is\s+(?:this|that)\s+game|is\s+it)\s+in\s+my\s+library|what\s+games\s+do\s+i\s+own|which\s+games\s+have\s+i\s+(?:bought|purchased|owned)|check\s+my\s+library)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalLibraryPrivacyPattern();

    [GeneratedRegex(@"(?:đơn\s+hàng\s+của\s+(?:tôi|mình)\s+(?:đâu|ở\s+đâu|thế\s+nào|ra\s+sao|có\s+gì)|(?:tôi|mình)\s+có\s+đơn\s+hàng\s+nào|(?:kiểm\s+tra|xem)\s+(?:trạng\s+thái\s+|lịch\s+sử\s+)?(?:đơn\s+hàng|thanh\s+toán)\s+của\s+(?:tôi|mình)|làm\s+sao\s+(?:để\s+)?(?:xem\s+lịch\s+sử\s+đơn\s+hàng|kiểm\s+tra\s+thanh\s+toán)|where\s+(?:is|are)\s+my\s+orders?|check\s+my\s+(?:order|orders|payment)|my\s+order\s+(?:history|status)|how\s+(?:do\s+i|to)\s+(?:view|check)\s+(?:my\s+)?(?:order\s+history|orders|payment\s+status))", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalOrdersPrivacyPattern();

    [GeneratedRegex(@"(?:ví(?:\s+tiền)?\s+của\s+(?:tôi|mình)\s+(?:còn\s+bao\s+nhiêu|có\s+bao\s+nhiêu|bao\s+nhiêu)|số\s+dư\s+ví\s+của\s+(?:tôi|mình)|(?:kiểm\s+tra|xem)\s+(?:số\s+dư\s+)?ví\s+của\s+(?:tôi|mình)|what(?:'s|\s+is)\s+my\s+wallet\s+balance|how\s+much\s+(?:is\s+in|money\s+in)\s+my\s+wallet|check\s+my\s+wallet\s+balance)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalWalletPrivacyPattern();

    [GeneratedRegex(@"(?:thông\s+tin\s+tài\s+khoản\s+của\s+(?:tôi|mình)\s+là\s+gì|tài\s+khoản\s+của\s+(?:tôi|mình)\s+(?:là\s+gì|có\s+bị\s+khóa\s+không|tên\s+gì)|email\s+tài\s+khoản\s+của\s+(?:tôi|mình)|(?:kiểm\s+tra|xem)\s+tài\s+khoản\s+của\s+(?:tôi|mình)|what\s+is\s+my\s+account\s+(?:info|email|status)|check\s+my\s+account)", RegexOptions.CultureInvariant)]
    private static partial Regex PersonalAccountPrivacyPattern();

    [GeneratedRegex(@"(?:hoàn\s+tiền|hoan\s+tien|hoàn\s+trả(?:\s+lại)?\s+game|hoan\s+tra(?:\s+lai)?\s+game|trả\s+(?:lại\s+)?game|tra\s+(?:lai\s+)?game|đổi\s+trả|doi\s+tra|chính\s+sách\s+hoàn|chinh\s+sach\s+hoan|\brefunds?\b|return\s+(?:a\s+|my\s+)?game)", RegexOptions.CultureInvariant)]
    private static partial Regex RefundGuidancePattern();

    [GeneratedRegex(@"(?:liên\s+hệ(?:\s+với)?\s+(?:admin|quản\s+trị(?:\s+viên)?|hỗ\s+trợ|nhân\s+viên)|lien\s+he(?:\s+voi)?\s+(?:admin|quan\s+tri|ho\s+tro|nhan\s+vien)|chat\s+(?:trực\s+tiếp\s+)?(?:với|voi)\s+(?:admin|quản\s+trị(?:\s+viên)?|hỗ\s+trợ|nhân\s+viên)|nhắn\s+tin\s+(?:cho|với)\s+(?:admin|hỗ\s+trợ)|gặp\s+(?:nhân\s+viên\s+hỗ\s+trợ|admin|quản\s+trị)|hỗ\s+trợ\s+trực\s+tiếp|ho\s+tro\s+truc\s+tiep|báo\s+lỗi|bao\s+loi|contact\s+(?:admin|support)|chat\s+with\s+(?:admin|support)|live\s+support|customer\s+support|support\s+chat|report\s+(?:a\s+)?(?:bug|issue))", RegexOptions.CultureInvariant)]
    private static partial Regex SupportGuidancePattern();

    [GeneratedRegex(@"(?:tải(?:\s+xuống)?\s+game|tai(?:\s+xuong)?\s+game|tải\s+(?:trò\s+chơi|tệp\s+cài\s+đặt|file\s+cài\s+đặt|file\s+game)|download(?:\s+(?:a|my|the|purchased|owned))?\s+games?|cài\s+đặt\s+game|cai\s+dat\s+game|install(?:\s+(?:a|my|the))?\s+games?|mã\s+(?:kích\s+hoạt|bản\s+quyền)|ma\s+(?:kich\s+hoat|ban\s+quyen)|nhập\s+(?:mã\s+)?key|nhap\s+(?:ma\s+)?key|license\s*key|activation\s*key|cd[\s-]*key)", RegexOptions.CultureInvariant)]
    private static partial Regex DownloadGuidancePattern();

    [GeneratedRegex(@"(?:dark\s*mode|light\s*mode|chế\s+độ\s+(?:sáng|tối)(?:\s*[\/\-]\s*(?:sáng|tối))?|che\s+do\s+(?:sang|toi)(?:\s*[\/\-]\s*(?:sang|toi))?|giao\s+diện\s+(?:sáng|tối)|giao\s+dien\s+(?:sang|toi)|đổi\s+(?:giao\s+diện|màu\s+nền|chủ\s+đề|theme)|doi\s+(?:giao\s+dien|mau\s+nen|chu\s+de|theme)|chuyển\s+(?:sang\s+)?(?:sáng|tối|chế\s+độ\s+(?:sáng|tối))|switch\s+(?:to\s+)?(?:dark|light)\s*(?:mode|theme)|change\s+(?:the\s+)?theme|toggle\s+theme)", RegexOptions.CultureInvariant)]
    private static partial Regex ThemeGuidancePattern();

    [GeneratedRegex(@"(?:\bvn\s*pay\b|phương\s+thức\s+thanh\s+toán|phuong\s+thuc\s+thanh\s+toan|hình\s+thức\s+thanh\s+toán|hinh\s+thuc\s+thanh\s+toan|thanh\s+toán\s+(?:bằng|bang)\s+(?:gì|gi|những\s+gì|cách\s+nào)|hỗ\s+trợ\s+thanh\s+toán|ho\s+tro\s+thanh\s+toan|đổi\s+(?:sang\s+)?(?:phương\s+thức\s+)?thanh\s+toán|doi\s+(?:sang\s+)?(?:phuong\s+thuc\s+)?thanh\s+toan|chuyển\s+(?:sang\s+)?(?:phương\s+thức\s+)?thanh\s+toán|payment\s+methods?|how\s+can\s+i\s+pay|accepted\s+payments?|(?:switch|change)\s+payment\s+method)", RegexOptions.CultureInvariant)]
    private static partial Regex PaymentMethodsGuidancePattern();

    [GeneratedRegex(@"(?:quên\s+mật\s+khẩu|quen\s+mat\s+khau|lấy\s+lại\s+mật\s+khẩu|lay\s+lai\s+mat\s+khau|đặt\s+lại\s+mật\s+khẩu|dat\s+lai\s+mat\s+khau|khôi\s+phục\s+(?:mật\s+khẩu|tài\s+khoản)|khoi\s+phuc\s+(?:mat\s+khau|tai\s+khoan)|email\s+otp|mã\s+otp|ghi\s+nhớ\s+đăng\s+nhập|ghi\s+nho\s+dang\s+nhap|remember\s+me|forgot\s+(?:my\s+)?password|reset\s+(?:my\s+)?password)", RegexOptions.CultureInvariant)]
    private static partial Regex PasswordResetGuidancePattern();

    [GeneratedRegex(@"(?:(?:thay\s+)?đổi\s+mật\s+khẩu|(?:thay\s+)?doi\s+mat\s+khau|cập\s+nhật\s+mật\s+khẩu|cap\s+nhat\s+mat\s+khau|(?:change|update)\s+(?:my\s+)?password)", RegexOptions.CultureInvariant)]
    private static partial Regex ChangePasswordGuidancePattern();

    [GeneratedRegex(@"(?:(?:cách|làm\s+sao|làm\s+thế\s+nào|hướng\s+dẫn|muốn)\s+(?:để\s+)?(?:nạp\s+tiền|nap\s+tien|dùng\s+ví|sử\s+dụng\s+ví|thanh\s+toán\s+bằng\s+ví)|nạp\s+tiền(?:\s+vào\s+ví)?(?:\s+(?:ở\s+đâu|thế\s+nào|như\s+thế\s+nào|ra\s+sao|làm\s+sao))?|nap\s+tien\s+vao\s+vi|ví\s+(?:của\s+tôi|gamevault|cá\s+nhân)\s+(?:là\s+gì|dùng\s+để\s+làm\s+gì|dùng\s+thế\s+nào|ở\s+đâu)|chức\s+năng\s+ví|how\s+(?:do\s+i|to|can\s+i)\s+(?:top\s*up|add\s+funds?\s+to|use)\s+(?:my\s+)?wallet|what\s+is\s+(?:the\s+)?wallet(?:\s+for)?)", RegexOptions.CultureInvariant)]
    private static partial Regex WalletGuidancePattern();

    [GeneratedRegex(@"(?:(?:cách|làm\s+sao|làm\s+thế\s+nào|hướng\s+dẫn|muốn|tôi\s+(?:muốn\s+|có\s+thể\s+)?)?(?:xem|mở|kiểm\s+tra)\s+(?:lịch\s+sử\s+đơn\s+hàng|lich\s+su\s+don\s+hang|lịch\s+sử\s+mua\s+hàng|lich\s+su\s+mua\s+hang|các\s+đơn\s+hàng\s+đã\s+mua)|(?:lịch\s+sử\s+đơn\s+hàng|lich\s+su\s+don\s+hang|lịch\s+sử\s+mua\s+hàng)\s+(?:ở\s+đâu|o\s+dau|dùng\s+để\s+làm\s+gì|như\s+thế\s+nào)|tiếp\s+tục\s+thanh\s+toán\s+đơn\s+(?:hàng\s+)?đang\s+chờ|where\s+(?:is|can\s+i\s+view)\s+(?:my\s+)?order\s+history|order\s+history\s+page)", RegexOptions.CultureInvariant)]
    private static partial Regex OrdersGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:đăng\s+ký|tạo\s+tài\s+khoản)(?:\s+(?:tài\s+khoản|trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:đăng\s+ký(?:\s+tài\s+khoản)?|tạo\s+tài\s+khoản)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:register|sign\s+up|create\s+an?\s+account)(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex RegisterGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?đăng\s+nhập(?:\s+(?:tài\s+khoản|vào\s+gamevault|trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?đăng\s+nhập(?:\s+(?:tài\s+khoản|vào\s+gamevault|trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:log\s*in|sign\s+in)(?:\s+(?:to|on)\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex LoginGuidancePattern();

    [GeneratedRegex(@"(?:^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:xem|mở)\s+(?:thông\s+tin\s+tài\s+khoản|hồ\s+sơ|profile)(?:\s+(?:cá\s+nhân|trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:xem|mở)\s+(?:thông\s+tin\s+tài\s+khoản|hồ\s+sơ(?:\s+tài\s+khoản)?|profile)(?:\s+(?:cá\s+nhân|trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|(?:trang\s+)?profile\s+(?:dùng\s+để\s+làm\s+gì|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:view|open|see)\s+(?:my\s+)?(?:profile|account\s+info(?:rmation)?)(?:\s+on\s+gamevault)?)$|(?:thay\s+)?đổi\s+tên\s+(?:hiển\s+thị|tài\s+khoản)|(?:thay\s+)?doi\s+ten\s+(?:hien\s+thi|tai\s+khoan)|(?:chỉnh\s+)?sửa\s+(?:thông\s+tin\s+cá\s+nhân|hồ\s+sơ)|(?:chinh\s+)?sua\s+(?:thong\s+tin\s+ca\s+nhan|ho\s+so)|cập\s+nhật\s+(?:thông\s+tin\s+cá\s+nhân|hồ\s+sơ)|cap\s+nhat\s+(?:thong\s+tin\s+ca\s+nhan|ho\s+so)|(?:update|edit)\s+(?:my\s+)?profile|(?:change|update)\s+(?:my\s+)?display\s*name)", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:dùng|sử\s+dụng|xem|thêm\s+(?:game\s+)?vào)\s+(?:wishlist|danh\s+sách\s+yêu\s+thích)(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:dùng|sử\s+dụng|xem|mở|thêm\s+(?:game\s+)?vào)\s+(?:wishlist|danh\s+sách\s+yêu\s+thích)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|(?:wishlist|danh\s+sách\s+yêu\s+thích)\s+(?:dùng\s+để\s+làm\s+gì|ở\s+đâu|là\s+gì)|how\s+(?:do\s+i|to|can\s+i)\s+(?:use|view|add\s+(?:a\s+game\s+)?to)\s+(?:my\s+)?wishlist(?:\s+on\s+gamevault)?|what\s+is\s+wishlist(?:\s+for)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex WishlistGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:xem|kiểm\s+tra|mở)\s+(?:thông\s+báo|notifications?)(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:xem|kiểm\s+tra|mở)\s+(?:thông\s+báo|notifications?)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|(?:trang\s+)?(?:thông\s+báo|notifications?)\s+(?:dùng\s+để\s+làm\s+gì|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:view|check|see)\s+(?:my\s+)?notifications?(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex NotificationsGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:(?:tôi|mình)\s+)?(?:có\s+thể\s+)?(?:mua\s+game|thanh\s+toán(?:\s+game)?|checkout)(?:\s*(?:\/|hoặc|và)\s*(?:mua\s+game|thanh\s+toán(?:\s+game)?|checkout))?(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:mua\s+game|thanh\s+toán(?:\s+game)?|checkout)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ra\s+sao|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:buy\s+a?\s*games?|purchase\s+a?\s*games?|checkout)(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex CheckoutGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:xem|mở)\s+(?:(?:các\s+|những\s+)?game\s+(?:đã\s+sở\s+hữu|đã\s+mua)|thư\s+viện\s+game|my\s+library)(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:xem|mở)\s+(?:(?:các\s+|những\s+)?game\s+(?:đã\s+sở\s+hữu|đã\s+mua)|thư\s+viện\s+game|my\s+library)(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ở\s+đâu)|(?:thư\s+viện\s+game|my\s+library)\s+(?:ở\s+đâu|dùng\s+để\s+làm\s+gì))$", RegexOptions.CultureInvariant)]
    private static partial Regex LibraryGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:(?:tôi|mình)\s+)?(?:có\s+thể\s+)?(?:viết\s+|tạo\s+|gửi\s+|xem\s+)?(?:bình\s+luận|đánh\s+giá|review|comment)(?:\s+game)?(?:\s+(?:trên\s+gamevault|gamevault))*|(?:(?:tôi|mình)\s+(?:muốn\s+|cần\s+|có\s+thể\s+)?)?(?:viết\s+|tạo\s+|gửi\s+|xem\s+)?(?:bình\s+luận|đánh\s+giá|review|comment)(?:\s+game)?(?:\s+(?:trên\s+gamevault|gamevault))?\s+(?:thì\s+)?(?:làm\s+sao|làm\s+thế\s+nào|như\s+thế\s+nào|ra\s+sao|ở\s+đâu)|how\s+(?:do\s+i|to|can\s+i)\s+(?:write\s+a?\s*|leave\s+a?\s*|post\s+a?\s*|view\s+)?(?:reviews?|comments?)(?:\s+(?:for|on)\s+a?\s*games?)?(?:\s+on\s+gamevault)?|where\s+(?:can\s+i|do\s+i|to)\s+(?:write\s+a?\s*|leave\s+a?\s*|view\s+)?(?:reviews?|comments?)(?:\s+(?:for|on)\s+a?\s*games?)?(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ReviewsGuidancePattern();

    [GeneratedRegex(@"^(?:(?:làm\s+sao|làm\s+thế\s+nào|cách|hướng\s+dẫn)\s+(?:để\s+)?(?:mua|nhận|sở\s+hữu)\s+(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này)|tựa\s+game\s+(?:đó|này))|how\s+(?:do\s+i|to|can\s+i)\s+(?:buy|purchase|get|claim)\s+(?:it|that\s+game|this\s+game|the\s+game))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualHowToBuyPattern();

    [GeneratedRegex(@"^(?:(?:giá(?:\s+hiện\s+tại)?\s+(?:của\s+)?(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này)|tựa\s+game\s+(?:đó|này))\s+(?:là\s+)?(?:bao\s+nhiêu|nhiêu|ra\s+sao|thế\s+nào))|(?:(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này))\s+(?:có\s+)?giá\s+(?:là\s+)?(?:bao\s+nhiêu|nhiêu))|(?:giá(?:\s+hiện\s+tại)?\s+(?:là\s+)?bao\s+nhiêu)|(?:what(?:'s|\s+is)\s+(?:its|the)\s+price|how\s+much\s+(?:is|does)\s+(?:it|that\s+game|this\s+game)(?:\s+cost)?|price\s+of\s+(?:it|that\s+game|this\s+game)))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualPricePattern();

    [GeneratedRegex(@"^(?:(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này)|tựa\s+game\s+(?:đó|này))\s+(?:có\s+)?(?:đang\s+)?(?:miễn\s+phí|free)(?:\s+không|\s+k|\s+ko)?|(?:có\s+)?(?:đang\s+)?(?:miễn\s+phí|free)\s+(?:không|k|ko)|is\s+(?:it|that\s+game|this\s+game)\s+free(?:\s+to\s+claim|\s+to\s+play)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualIsFreePattern();

    [GeneratedRegex(@"^(?:(?:(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này)|tựa\s+game\s+(?:đó|này))\s+)?(?:thuộc\s+)?thể\s+loại\s+(?:gì|nào)|thể\s+loại\s+(?:của\s+)?(?:nó|game\s+(?:đó|này))\s+là\s+gì|what\s+(?:genre|genres|category|categories)\s+(?:is|are)\s+(?:it|that\s+game|this\s+game)(?:\s+in)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualCategoriesPattern();

    [GeneratedRegex(@"^(?:(?:(?:nó|game\s+(?:đó|này)|trò\s+(?:đó|này)|cái\s+(?:đó|này)|tựa\s+game\s+(?:đó|này))\s+)?(?:có\s+)?còn\s+(?:bán|được\s+bán|phát\s+hành|mở\s+bán|khả\s+dụng)\s+(?:không|k|ko)|is\s+(?:it|that\s+game|this\s+game)\s+still\s+(?:available|on\s+sale|published|sold))$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualAvailabilityPattern();

    [GeneratedRegex(@"^(?:có\s+game\s+nào\s+(?:tương\s+tự|giống(?:\s+vậy|\s+nó|\s+game\s+(?:đó|này))?)(?:\s+(?:nó|game\s+(?:đó|này)|không))?|còn\s+game\s+nào\s+(?:khác|tương\s+tự)(?:\s+(?:như\s+vậy|không))?|gợi\s+ý\s+game\s+(?:tương\s+tự|giống\s+(?:nó|game\s+(?:đó|này)))|(?:are\s+there\s+)?(?:any\s+)?(?:similar|other)\s+games(?:\s+like\s+(?:it|that|this|that\s+game|this\s+game))?|recommend\s+similar\s+games(?:\s+to\s+(?:it|that\s+game|this\s+game))?)$", RegexOptions.CultureInvariant)]
    private static partial Regex ContextualSimilarPattern();

    // Standalone SQL Discovery patterns (Phase 17.2b + enhanced Vietnamese/English entity extraction)
    [GeneratedRegex(@"^(?:(?:(?:hãy|hay|giúp\s+(?:tôi|mình|toi|minh)|cho\s+(?:tôi|mình|toi|minh))\s+)?so\s+s(?:á|a)nh(?:\s+(?:giữa|giua|về|ve))?(?:\s+(?:hai|2)\s+(?:tựa\s+game|tua\s+game|trò\s+chơi|tro\s+choi|game))?\s+(?<left>.+?)\s+(?:so\s+v(?:ớ|o)i|v(?:ớ|o)i|v(?:à|a)|hay|vs\.?|versus)\s+(?<right>.+)|(?:giữa|giua)\s+(?<left>.+?)\s+(?:so\s+v(?:ớ|o)i|v(?:à|a)|v(?:ớ|o)i|hay|vs\.?)\s+(?<right>.+?)\s+(?:thì\s+|thi\s+)?(?:tựa\s+game|trò\s+chơi|game|trò|cái)?\s*nào\s+(?:rẻ\s+hơn|đắt\s+hơn|giá\s+tốt\s+hơn|tốt\s+hơn)|(?:please\s+)?compare(?:\s+between)?\s+(?<left>.+?)\s+(?:and|with|or|vs\.?|versus)\s+(?<right>.+)|between\s+(?<left>.+?)\s+(?:and|or)\s+(?<right>.+?)\s+which(?:\s+one|\s+game)?\s+is\s+(?:cheaper|better))$", RegexOptions.CultureInvariant)]
    private static partial Regex CompareTwoTitlesPattern();

    [GeneratedRegex(@"^(?:game\s+nào\s+rẻ\s+hơn|trò\s+nào\s+rẻ\s+hơn|cái\s+nào\s+rẻ\s+hơn|(?:hãy\s+)?so\s+sánh\s+(?:hai|2)\s+(?:tựa\s+)?game\s+(?:vừa\s+nói|vừa\s+nhắc(?:\s+đến)?|đó|này)|which\s+(?:one|game)\s+is\s+cheaper|(?:please\s+)?compare\s+(?:those|the|these)\s+(?:two|2)\s+games)$", RegexOptions.CultureInvariant)]
    private static partial Regex CompareFollowUpShortPattern();

    [GeneratedRegex(@"^(?:(?:những\s+|các\s+)?(?:tựa\s+)?game\s+nào\s+(?:hiện\s+)?(?:đang\s+)?(?:miễn\s+phí|free)(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|có\s+(?:những\s+|các\s+)?(?:tựa\s+)?game\s+(?:nào\s+)?(?:đang\s+)?(?:miễn\s+phí|free)(?:\s+nào)?(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?(?:\s+(?:không|k|ko))?|(?:những|các)\s+(?:tựa\s+)?game\s+(?:đang\s+)?(?:miễn\s+phí|free)(?:\s+nào)?(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|(?:tựa\s+)?game\s+(?:đang\s+)?(?:miễn\s+phí|free)\s+nào(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|(?:liệt\s+kê|xem|cho\s+(?:mình|tôi)\s+xem|danh\s+sách)\s+(?:các\s+|những\s+)?game\s+(?:đang\s+)?(?:miễn\s+phí|free)(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?(?:\s+là\s+gì)?|which\s+games?\s+(?:are|is)\s+free(?:\s+on\s+gamevault)?|what\s+games?\s+(?:are|is)\s+free(?:\s+on\s+gamevault)?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?free\s+games(?:\s+on\s+gamevault)?|are\s+there\s+any\s+free\s+games(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex FreeGamesListPattern();

    [GeneratedRegex(@"^(?:(?:những\s+)?game\s+nào\s+(?:hiện\s+)?(?:đang\s+)?(?:giảm\s+giá|khuyến\s+mãi|sale|discount)(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|có\s+(?:những\s+)?game\s+(?:nào\s+)?(?:đang\s+)?(?:giảm\s+giá|khuyến\s+mãi|sale|discount)(?:\s+(?:không|k|ko|trên\s+gamevault))?|(?:liệt\s+kê|xem|cho\s+(?:mình|tôi)\s+xem|danh\s+sách)\s+(?:các\s+|những\s+)?game\s+(?:đang\s+)?(?:giảm\s+giá|khuyến\s+mãi|sale|discount)(?:\s+trên\s+gamevault)?|which\s+games?\s+(?:are|is)\s+(?:on\s+sale|discounted)(?:\s+on\s+gamevault)?|what\s+games?\s+(?:are|is)\s+(?:on\s+sale|discounted)(?:\s+on\s+gamevault)?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?(?:discounted\s+games|games\s+on\s+sale)(?:\s+on\s+gamevault)?|are\s+there\s+any\s+(?:discounted\s+games|games\s+on\s+sale)(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex DiscountedGamesListPattern();

    [GeneratedRegex(@"^(?:(?:hiện\s+tại\s+)?(?:cửa\s+hàng|store|gamevault)\s+(?:đang\s+)?có\s+(?:những\s+|các\s+)?game\s+nào|(?:hiện\s+(?:tại\s+)?)?có\s+(?:những\s+|các\s+)?game\s+nào(?:\s+hiện\s+có)?(?:\s+đang\s+(?:được\s+)?phát\s+hành)?\s+(?:trên|ở)\s+(?:gamevault|cửa\s+hàng|store)|(?:liệt\s+kê|xem|cho\s+(?:mình|tôi)\s+xem|danh\s+sách)\s+(?:tất\s+cả\s+|toàn\s+bộ\s+)?(?:các\s+|những\s+)?game(?:\s+(?:hiện\s+có|đang\s+(?:được\s+)?phát\s+hành|trên\s+(?:gamevault|cửa\s+hàng|store)))+(?:\s+là\s+gì)?|có\s+(?:những\s+game\s+nào|bao\s+nhiêu\s+game)\s+đang\s+(?:được\s+)?phát\s+hành(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?|(?:show(?:\s+me)?|list)\s+(?:all\s+)?(?:available|published)\s+games(?:\s+on\s+gamevault)?|list\s+all\s+games(?:\s+on\s+gamevault)?|(?:what|which)\s+games\s+are\s+(?:currently\s+)?(?:available|published)(?:\s+on\s+(?:gamevault|the\s+store))?|how\s+many\s+games\s+are\s+(?:currently\s+)?published(?:\s+on\s+gamevault)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex PublishedCatalogListPattern();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:hiện\s+)?(?:có\s+)?giá\s+(?:hiện\s+tại\s+)?(?:là\s+)?(?:bao\s+nhiêu|nhiêu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViSuffix();

    [GeneratedRegex(@"^giá(?:\s+hiện\s+tại)?\s+(?:của\s+)?(?<title>.+?)\s+(?:hiện\s+tại\s+)?(?:là\s+)?(?:bao\s+nhiêu|nhiêu)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceViPrefix();

    [GeneratedRegex(@"^(?:what(?:'s|\s+is)\s+the\s+(?:current\s+)?price\s+of\s+(?<title>.+)|how\s+much\s+(?:is|does)\s+(?<title>.+?)(?:\s+cost)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectPriceEn();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:có\s+)?(?:đang\s+)?(?:miễn\s+phí|free)\s+(?:không|k|ko)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectIsFreeVi();

    [GeneratedRegex(@"^is\s+(?<title>.+?)\s+(?:currently\s+)?free(?:\s+to\s+claim|\s+to\s+play)?$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectIsFreeEn();

    [GeneratedRegex(@"^(?<title>.+?)\s+(?:(?:có\s+)?(?:còn|đang)\s+(?:trên\s+(?:cửa\s+hàng|store|gamevault)|bán|được\s+bán|(?:được\s+)?phát\s+hành|mở\s+bán|khả\s+dụng)(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?\s+(?:không|k|ko)|(?:đã\s+)?(?:được\s+)?phát\s+hành(?:\s+trên\s+(?:gamevault|cửa\s+hàng|store))?\s+(?:chưa|không|k|ko))$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAvailabilityVi();

    [GeneratedRegex(@"^is\s+(?<title>.+?)\s+(?:still\s+)?(?:available|published|on\s+the\s+store|on\s+gamevault)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectAvailabilityEn();

    [GeneratedRegex(@"^(?:tell\s+me\s+about|info(?:rmation)?\s+about|details?\s+(?:about|of|for))\s+(?<title>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectInfoEn();

    [GeneratedRegex(@"\b(?:game|games|gamevault|trò\s+chơi|tro\s+choi|tựa\s+game|store|cửa\s+hàng|thể\s+loại|the\s+loai|genre|genres|category|categories|strategy|chiến\s+thuật|action|hành\s+động|rpg|adventure|simulation|puzzle|indie|tactics|library|thư\s+viện|thu\s+vien|wishlist|yêu\s+thích|claim|miễn\s+phí|mien\s+phi|free\s+game|mua\s+game|tải\s+game|download|giảm\s+giá|discount|đơn\s+hàng|don\s+hang|order|orders|thanh\s+toán|thanh\s+toan|payment|checkout|vnpay|vn\s*pay|hoàn\s+tiền|hoan\s+tien|hoàn\s+trả|hoan\s+tra|refund|đổi\s+trả|nạp\s+tiền|nap\s+tien|topup|top-up|hỗ\s+trợ|ho\s+tro|support|admin|quên\s+mật\s+khẩu|quen\s+mat\s+khau|đổi\s+mật\s+khẩu|otp|ghi\s+nhớ|remember\s+me|dark\s*mode|light\s*mode|chế\s+độ\s+sáng|chế\s+độ\s+tối|đánh\s+giá|bình\s+luận|review|reviews|comment|comments|tài\s+khoản|account|đăng\s+ký|register|đăng\s+nhập|login|sign\s+in|sign\s+up|profile|hồ\s+sơ|wallet|ví\s+tiền|thông\s+báo|notification|notifications|phát\s+hành|published|nền\s+tảng|ứng\s+dụng)\b", RegexOptions.CultureInvariant)]
    private static partial Regex DomainSignalPattern();

    [GeneratedRegex(@"(?:\b(?:thời\s+tiết|thoi\s+tiet|dự\s+báo\s+thời\s+tiết|nhiệt\s+độ\s+hôm\s+nay|trời\s+(?:hôm\s+nay\s+)?có\s+mưa|weather|forecast)\b|\b(?:viết|tạo|làm|sửa|debug|write|create|build|fix)\b[^.?!]{0,40}\b(?:chương\s+trình|chuong\s+trinh|đoạn\s+code|mã\s+nguồn|thuật\s+toán|program|script|function|algorithm|java|python|javascript|typescript|c\+\+|c#|php|golang|rust)\b|\b(?:chương\s+trình|chuong\s+trinh|code)\s+(?:java|python|c\+\+|c#|javascript|typescript|php)\b|\b(?:java|python|javascript|typescript|c\+\+|c#)\s+(?:program|code|script)\b|\b(?:chứng\s+khoán|chung\s+khoan|cổ\s+phiếu|co\s+phieu|vn-?index|bitcoin|crypto|cryptocurrency|tiền\s+ảo|tỷ\s+giá|giá\s+vàng|forex|stock\s+(?:market|price|analysis)|analyze\s+\w+\s+stock|exchange\s+rate)\b|\b(?:giải\s+(?:bài\s+toán|phương\s+trình|hệ\s+phương\s+trình)|tính\s+(?:tích\s+phân|đạo\s+hàm)|solve\s+(?:this\s+|the\s+)?(?:math|equation|integral|calculus))\b|\b(?:công\s+thức\s+nấu|nấu\s+món|recipe\s+for|chữa\s+bệnh|triệu\s+chứng\s+bệnh|kết\s+quả\s+xổ\s+số|thủ\s+đô\s+của|capital\s+of|president\s+of)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex OutOfScopePattern();
}
