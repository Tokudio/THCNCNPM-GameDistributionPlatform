using System.Buffers.Binary;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal static class KnowledgeVectors
{
    public static bool IsValid(float[] vector, int dimensions) =>
        vector.Length == dimensions && vector.All(float.IsFinite) && vector.Any(value => value != 0);

    public static bool IsValid(byte[] data, int dimensions)
    {
        if (data.Length != dimensions * sizeof(float)) return false;
        var hasNonzero = false;
        for (var index = 0; index < dimensions; index++)
        {
            var value = BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(index * sizeof(float)));
            if (!float.IsFinite(value)) return false;
            hasNonzero |= value != 0;
        }
        return hasNonzero;
    }

    public static byte[] Encode(float[] vector)
    {
        var data = new byte[vector.Length * sizeof(float)];
        for (var index = 0; index < vector.Length; index++)
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(index * sizeof(float)), vector[index]);
        return data;
    }

    public static float[] Decode(byte[] data, int dimensions)
    {
        var vector = new float[dimensions];
        for (var index = 0; index < dimensions; index++)
            vector[index] = BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(index * sizeof(float)));
        return vector;
    }

    public static double Cosine(float[] query, byte[] stored)
    {
        if (stored.Length != query.Length * sizeof(float)) return -1;
        double product = 0, queryNorm = 0, storedNorm = 0;
        for (var index = 0; index < query.Length; index++)
        {
            var left = (double)query[index];
            var right = (double)BinaryPrimitives.ReadSingleLittleEndian(stored.AsSpan(index * sizeof(float)));
            if (!double.IsFinite(right)) return -1;
            product += left * right;
            queryNorm += left * left;
            storedNorm += right * right;
        }
        return queryNorm > 0 && storedNorm > 0 ? product / Math.Sqrt(queryNorm * storedNorm) : -1;
    }

    public static double Cosine(float[] left, float[] right)
    {
        if (left.Length == 0 || left.Length != right.Length) return 0d;
        double product = 0, leftNorm = 0, rightNorm = 0;
        for (var index = 0; index < left.Length; index++)
        {
            var l = (double)left[index];
            var r = (double)right[index];
            if (!double.IsFinite(l) || !double.IsFinite(r)) return 0d;
            product += l * r;
            leftNorm += l * l;
            rightNorm += r * r;
        }
        return leftNorm > 0 && rightNorm > 0 ? product / Math.Sqrt(leftNorm * rightNorm) : 0d;
    }
}
