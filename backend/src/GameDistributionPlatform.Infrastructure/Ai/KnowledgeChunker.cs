using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Controlled bilingual taxonomy for GameVault store categories (English <-> Vietnamese)
/// used for both semantic document enrichment and structured metadata filtering.
/// </summary>
public static class BilingualGenreTaxonomy
{
    public sealed record GenreEntry(
        string CanonicalKey,
        string EnglishName,
        string VietnameseName,
        IReadOnlyList<string> FoldedAliases);

    public static readonly IReadOnlyList<GenreEntry> Entries =
    [
        new("action", "Action", "Hành động", ["action", "hanh dong", "chat chem", "hanh-dong"]),
        new("adventure", "Adventure", "Phiêu lưu", ["adventure", "phieu luu", "tham hiem"]),
        new("horror", "Horror", "Kinh dị", ["horror", "kinh di", "rung ron", "ma quai"]),
        new("racing", "Racing", "Đua xe", ["racing", "dua xe", "toc do"]),
        new("rpg", "RPG", "Nhập vai", ["rpg", "role-playing", "role playing", "nhap vai"]),
        new("simulation", "Simulation", "Mô phỏng", ["simulation", "mo phong", "sim"]),
        new("sports", "Sports", "Thể thao", ["sports", "sport", "the thao"]),
        new("strategy", "Strategy", "Chiến thuật", ["strategy", "tactics", "tactical", "chien thuat"]),
        new("puzzle", "Puzzle", "Giải đố", ["puzzle", "giai do"]),
        new("shooter", "Shooter", "Bắn súng", ["shooter", "fps", "tps", "ban sung"]),
        new("survival", "Survival", "Sinh tồn", ["survival", "sinh ton"]),
        new("indie", "Indie", "Indie", ["indie"])
    ];

    private static readonly Dictionary<string, GenreEntry> ByCanonical =
        Entries.ToDictionary(entry => entry.CanonicalKey, StringComparer.OrdinalIgnoreCase);

    public static GenreEntry? TryResolveCategory(string rawCategoryName)
    {
        var folded = AiIntentClassifier.FoldVietnamese(rawCategoryName);
        if (folded.Length == 0) return null;

        foreach (var entry in Entries)
        {
            if (string.Equals(folded, entry.CanonicalKey, StringComparison.Ordinal) ||
                string.Equals(folded, AiIntentClassifier.FoldVietnamese(entry.EnglishName), StringComparison.Ordinal) ||
                string.Equals(folded, AiIntentClassifier.FoldVietnamese(entry.VietnameseName), StringComparison.Ordinal) ||
                entry.FoldedAliases.Any(alias =>
                    string.Equals(folded, alias, StringComparison.Ordinal) ||
                    AiContextResolver.ContainsWholePhrase(folded, alias)))
            {
                return entry;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> NormalizeCategoryKeys(IEnumerable<string> rawCategories)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in rawCategories)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var entry = TryResolveCategory(raw);
            var key = entry?.CanonicalKey ?? AiIntentClassifier.FoldVietnamese(raw);
            if (key.Length > 0 && seen.Add(key))
                keys.Add(key);
        }
        return keys;
    }

    /// <summary>
    /// Controlled bilingual enrichment for semantic embedding text only (no technical metadata noise).
    /// E.g., "Horror" -> "Horror (Kinh dị)", "RPG" -> "RPG (Nhập vai)".
    /// </summary>
    public static string FormatBilingualCategoryList(IEnumerable<string> rawCategories, int maxCount = 6)
    {
        var formatted = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawCategories.Take(maxCount))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var trimmed = raw.Trim();
            var entry = TryResolveCategory(trimmed);
            string display;
            if (entry is null || string.Equals(entry.EnglishName, entry.VietnameseName, StringComparison.OrdinalIgnoreCase))
            {
                display = trimmed;
            }
            else if (string.Equals(AiIntentClassifier.FoldVietnamese(trimmed), AiIntentClassifier.FoldVietnamese(entry.VietnameseName), StringComparison.Ordinal))
            {
                display = $"{entry.VietnameseName} ({entry.EnglishName})";
            }
            else
            {
                display = $"{trimmed} ({entry.VietnameseName})";
            }

            if (seen.Add(display))
                formatted.Add(display);
        }
        return string.Join(", ", formatted);
    }

    public static string GetDisplayLabel(string canonicalKey, bool isEnglish = false)
    {
        if (ByCanonical.TryGetValue(canonicalKey, out var entry))
        {
            if (isEnglish || string.Equals(entry.EnglishName, entry.VietnameseName, StringComparison.OrdinalIgnoreCase))
                return entry.EnglishName;
            return $"{entry.VietnameseName} ({entry.EnglishName})";
        }
        return canonicalKey;
    }

    public static string FormatEnglishCategoryList(IEnumerable<string> rawCategories, int maxCount = 6)
    {
        var formatted = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawCategories.Take(maxCount))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var entry = TryResolveCategory(raw);
            var display = entry?.EnglishName ?? raw.Trim();
            if (seen.Add(display))
                formatted.Add(display);
        }
        return string.Join(", ", formatted);
    }
}

/// <summary>
/// Structure-aware + recursive text chunker with controlled overlap (15%, within 10-20%)
/// and preserved HeadingPath at the top of every chunk.
/// Guarantees every chunk fits safely inside SQL Server nvarchar(1100).
/// </summary>
public static class KnowledgeChunker
{
    public const int TargetBodySize = 680;
    public const int OverlapChars = 100; // ~14.7% overlap (within 10-20%)
    public const int MaxPersistedContentLength = 1080;

    public static IReadOnlyList<StructuredKnowledgeChunk> SplitToStructuredChunks(
        string sourceType,
        Guid documentId,
        string title,
        string content,
        string sourceUrl,
        RagDocType docType,
        IReadOnlyList<string>? categories = null,
        decimal? priceVnd = null,
        string documentStatus = "Published",
        RagAccessGroup accessGroup = RagAccessGroup.Public,
        string version = "v1",
        string? slug = null)
    {
        var document = new KnowledgeDocument(
            sourceType,
            documentId,
            title,
            content,
            sourceUrl,
            docType,
            categories,
            priceVnd,
            documentStatus,
            accessGroup,
            DateTime.UtcNow,
            slug);
        return Split(document).Select(part => KnowledgeCatalog.ToStructuredChunk(part, version)).ToArray();
    }

    internal static IReadOnlyList<KnowledgePart> Split(KnowledgeDocument document)
    {
        var combinedContent = document.Type == KnowledgeCatalog.Guide && !string.IsNullOrWhiteSpace(document.EnglishContent)
            ? $"{document.Content.Trim()}\nEnglish ({document.EnglishTitle ?? document.Title}): {document.EnglishContent.Trim()}"
            : document.Content;

        var normalized = NormalizeLineEndings(combinedContent).Trim();
        if (normalized.Length == 0)
            return [];

        var sections = ExtractSections(document.Title, normalized);
        var parts = new List<KnowledgePart>();
        var ordinal = 0;

        foreach (var (headingPath, body) in sections)
        {
            var bodyCap = document.Type == KnowledgeCatalog.Guide ? 980 : TargetBodySize;
            var maxBodyLen = Math.Max(200, Math.Min(bodyCap, MaxPersistedContentLength - headingPath.Length - 2));
            var overlap = Math.Clamp((int)Math.Round(maxBodyLen * 0.15), 40, Math.Min(OverlapChars, maxBodyLen / 3));

            var slices = RecursiveSlice(body, maxBodyLen, overlap);
            foreach (var slice in slices)
            {
                var content = $"{headingPath}\n{slice}";
                if (content.Length > MaxPersistedContentLength)
                    content = SafeTruncate(content, MaxPersistedContentLength);

                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{document.Url}\n{content}")));
                parts.Add(new KnowledgePart(document, ordinal++, content, hash, headingPath));
            }
        }

        return parts;
    }

    private static List<(string HeadingPath, string Body)> ExtractSections(string rootTitle, string text)
    {
        var sections = new List<(string HeadingPath, string Body)>();
        var lines = text.Split('\n');
        var currentHeading = rootTitle;
        var buffer = new StringBuilder();

        void Flush()
        {
            var body = buffer.ToString().Trim();
            if (body.Length > 0)
                sections.Add((currentHeading, body));
            buffer.Clear();
        }

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("##", StringComparison.Ordinal))
            {
                Flush();
                var sub = trimmed.TrimStart('#').Trim();
                currentHeading = sub.Length > 0 ? $"{rootTitle} > {sub}" : rootTitle;
                continue;
            }

            if (buffer.Length > 0) buffer.Append('\n');
            buffer.Append(rawLine);
        }

        Flush();
        if (sections.Count == 0 && text.Length > 0)
            sections.Add((rootTitle, text));
        return sections;
    }

    private static List<string> RecursiveSlice(string text, int maxChunkSize, int overlap)
    {
        var trimmed = text.Trim();
        if (trimmed.Length <= maxChunkSize)
            return [trimmed];

        var results = new List<string>();
        var start = 0;

        while (start < trimmed.Length)
        {
            var remaining = trimmed.Length - start;
            if (remaining <= maxChunkSize)
            {
                var tail = trimmed[start..].Trim();
                if (tail.Length > 0) results.Add(tail);
                break;
            }

            var end = FindBestSplitIndex(trimmed, start, maxChunkSize);
            if (end <= start)
                end = start + maxChunkSize;
            if (end < trimmed.Length && char.IsHighSurrogate(trimmed[end - 1]))
                end--;

            var piece = trimmed[start..end].Trim();
            if (piece.Length > 0)
                results.Add(piece);

            if (end >= trimmed.Length)
                break;

            // Compute overlap start aligned on a word boundary to preserve cross-chunk continuity
            var nextStart = Math.Max(start + 1, end - overlap);
            if (nextStart > start && nextStart < trimmed.Length)
            {
                var wordStart = trimmed.IndexOfAny([' ', '\n', '\t'], nextStart, Math.Min(end - nextStart, 40));
                if (wordStart >= 0 && wordStart + 1 < end)
                    nextStart = wordStart + 1;
            }

            while (nextStart < trimmed.Length && char.IsWhiteSpace(trimmed[nextStart]))
                nextStart++;

            if (nextStart <= start)
                nextStart = end;

            start = nextStart;
        }

        return results;
    }

    private static int FindBestSplitIndex(string text, int start, int maxLength)
    {
        var limit = Math.Min(text.Length, start + maxLength);
        var minAcceptable = start + (maxLength / 2);

        // Priority 1: Paragraph break (\n\n)
        var paragraphBreak = text.LastIndexOf("\n\n", limit - 1, limit - start, StringComparison.Ordinal);
        if (paragraphBreak >= minAcceptable)
            return paragraphBreak;

        // Priority 2: Line break (\n)
        var lineBreak = text.LastIndexOf('\n', limit - 1, limit - start);
        if (lineBreak >= minAcceptable)
            return lineBreak;

        // Priority 3: Sentence boundary (. / ! / ? followed by space)
        for (var i = limit - 1; i >= minAcceptable; i--)
        {
            if (text[i] is '.' or '!' or '?' && (i + 1 >= text.Length || char.IsWhiteSpace(text[i + 1])))
                return i + 1;
        }

        // Priority 4: Whitespace boundary
        var space = text.LastIndexOfAny([' ', '\t', '\r', '\n'], limit - 1, limit - start);
        if (space >= minAcceptable)
            return space;

        return limit;
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static string SafeTruncate(string text, int maxLength) =>
        text.Length <= maxLength
            ? text
            : text[..(char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength)];
}
