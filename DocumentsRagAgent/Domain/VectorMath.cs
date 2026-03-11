namespace DocumentsRagAgent.Domain;

internal static class VectorMath
{
    public static float[] Normalize(float[] vector)
    {
        double squaredNorm = 0;
        for (int i = 0; i < vector.Length; i++)
        {
            squaredNorm += vector[i] * vector[i];
        }

        if (squaredNorm <= 0)
        {
            return vector;
        }

        float norm = (float)Math.Sqrt(squaredNorm);
        float[] normalized = new float[vector.Length];

        for (int i = 0; i < vector.Length; i++)
        {
            normalized[i] = vector[i] / norm;
        }

        return normalized;
    }

    public static float Dot(float[] left, float[] right)
    {
        if (left.Length != right.Length)
        {
            throw new InvalidOperationException($"Vector dimensions differ: {left.Length} vs {right.Length}.");
        }

        float score = 0;
        for (int i = 0; i < left.Length; i++)
        {
            score += left[i] * right[i];
        }

        return score;
    }
}
