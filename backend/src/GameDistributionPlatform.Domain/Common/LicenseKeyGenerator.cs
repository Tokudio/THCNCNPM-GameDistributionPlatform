using System.Security.Cryptography;

namespace GameDistributionPlatform.Domain.Common;

public static class LicenseKeyGenerator
{
    // Bỏ các ký tự dễ nhầm lẫn (O, 0, I, 1) để người dùng dễ đọc và nhập lại.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate()
    {
        Span<char> buffer = stackalloc char[19];
        buffer[0] = 'G';
        buffer[1] = 'V';
        buffer[2] = 'L';
        buffer[3] = 'T';
        buffer[4] = '-';
        FillSegment(buffer.Slice(5, 4));
        buffer[9] = '-';
        FillSegment(buffer.Slice(10, 4));
        buffer[14] = '-';
        FillSegment(buffer.Slice(15, 4));
        return new string(buffer);
    }

    private static void FillSegment(Span<char> segment)
    {
        for (var i = 0; i < segment.Length; i++)
        {
            segment[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
    }
}

