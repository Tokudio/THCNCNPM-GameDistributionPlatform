using System.Text.RegularExpressions;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed record Bm25Document(string Key, string Title, string Content);
public sealed record Bm25Hit(string Key, double Score, int MatchedTerms);

/// <summary>
/// Pure C# Okapi BM25 lexical scorer (k1 = 1.5, b = 0.75) supporting both accented Vietnamese
/// and diacritic-folded ASCII tokenization.
/// </summary>
public static partial class Bm25Scorer
{
    public const double DefaultK1 = 1.5;
    public const double DefaultB = 0.75;

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        // Vietnamese function words (folded)
        "la", "cua", "cho", "toi", "minh", "ban", "co", "khong", "nao", "gi", "ve", "va", "hay", "hoac",
        "voi", "trong", "tren", "de", "duoc", "mot", "cac", "nhung", "nay", "do", "thi", "ma", "nhu",
        "the", "ra", "sao", "can", "muon", "tim", "xem", "goi", "tu", "den", "tuong", "oi", "nha", "nhe",
        "da", "dang", "se", "bi", "rat", "qua", "nhieu", "it", "hon", "nhat", "tai", "vao", "khoi",
        // English function words
        "a", "an", "is", "are", "was", "were", "be", "of", "for", "to", "in", "on", "at", "by", "and",
        "or", "with", "me", "my", "i", "you", "your", "can", "do", "does", "what", "which", "how",
        "about", "from", "this", "that", "it", "its", "any", "some", "please", "recommend", "suggest"
    };

    /// <summary>
    /// Tokenizes text into diacritic-folded tokens plus exact accented bonus tokens for Vietnamese words,
    /// preserving brand names, abbreviations, and numbers (e.g. VNPay, OTP, 2D, Echoes of Aether).
    /// </summary>
    public static IReadOnlyList<string> Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var tokens = new List<string>();
        foreach (Match match in WordPattern().Matches(text.ToLowerInvariant()))
        {
            var raw = match.Value;
            if (raw.Length < 2)
                continue;

            var folded = AiIntentClassifier.FoldVietnamese(raw);
            if (folded.Length < 2 || StopWords.Contains(folded))
                continue;

            tokens.Add(folded);
            if (!string.Equals(raw, folded, StringComparison.Ordinal))
            {
                // Preserve exact accented signal alongside folded token for Vietnamese precision.
                tokens.Add("~" + raw);
            }
        }

        return tokens;
    }

    public static IReadOnlyList<Bm25Hit> Score(
        string query,
        IReadOnlyList<Bm25Document> documents,
        double k1 = DefaultK1,
        double b = DefaultB)
    {
        if (string.IsNullOrWhiteSpace(query) || documents.Count == 0)
            return [];

        var queryTerms = Tokenize(query).Distinct(StringComparer.Ordinal).ToArray();
        if (queryTerms.Length == 0)
            return [];

        var docCount = documents.Count;
        var docTermFreqs = new Dictionary<string, int>[docCount];
        var docLengths = new int[docCount];
        var docFreq = new Dictionary<string, int>(StringComparer.Ordinal);
        long totalLength = 0;

        for (var i = 0; i < docCount; i++)
        {
            var doc = documents[i];
            var titleTokens = Tokenize(doc.Title);
            var contentTokens = Tokenize(doc.Content);

            // Title terms receive 2x weight to prioritize exact game/guide name matches.
            var freqs = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var token in titleTokens)
            {
                freqs[token] = freqs.GetValueOrDefault(token) + 2;
            }
            foreach (var token in contentTokens)
            {
                freqs[token] = freqs.GetValueOrDefault(token) + 1;
            }

            var length = (titleTokens.Count * 2) + contentTokens.Count;
            docTermFreqs[i] = freqs;
            docLengths[i] = length;
            totalLength += length;

            foreach (var term in freqs.Keys)
            {
                docFreq[term] = docFreq.GetValueOrDefault(term) + 1;
            }
        }

        var avgDocLen = totalLength > 0 ? (double)totalLength / docCount : 1d;
        var hits = new List<Bm25Hit>();

        for (var i = 0; i < docCount; i++)
        {
            if (docLengths[i] == 0)
                continue;

            var freqs = docTermFreqs[i];
            var lengthNorm = 1d - b + (b * (docLengths[i] / avgDocLen));
            double score = 0d;
            var matchedFoldedTerms = new HashSet<string>(StringComparer.Ordinal);

            foreach (var term in queryTerms)
            {
                if (!freqs.TryGetValue(term, out var tf) || tf <= 0)
                    continue;

                var df = docFreq.GetValueOrDefault(term);
                // Lucene non-negative IDF variant: ln(1 + (N - df + 0.5) / (df + 0.5))
                var idf = Math.Log(1d + ((docCount - df + 0.5d) / (df + 0.5d)));
                var termWeight = term.StartsWith('~') ? 0.35d : 1.0d;
                var numerator = tf * (k1 + 1d);
                var denominator = tf + (k1 * lengthNorm);
                score += termWeight * idf * (numerator / denominator);

                if (!term.StartsWith('~'))
                    matchedFoldedTerms.Add(term);
            }

            if (score > 0d && matchedFoldedTerms.Count > 0)
            {
                hits.Add(new Bm25Hit(documents[i].Key, score, matchedFoldedTerms.Count));
            }
        }

        return hits
            .OrderByDescending(hit => Math.Round(hit.Score, 10))
            .ThenByDescending(hit => hit.MatchedTerms)
            .ThenBy(hit => hit.Key, StringComparer.Ordinal)
            .ToArray();
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}

