using System.Text;
using DocumentsRagAgent.Application.Abstractions;

namespace DocumentsRagAgent.Infrastructure.Text;

internal sealed class FixedSizeTextChunker : ITextChunker
{
    private readonly int _chunkSize;
    private readonly int _chunkOverlap;

    public FixedSizeTextChunker(int chunkSize, int chunkOverlap)
    {
        _chunkSize = chunkSize;
        _chunkOverlap = chunkOverlap;
    }

    public IReadOnlyList<string> Split(string text)
    {
        string normalized = NormalizeWhitespace(text);

        if (normalized.Length <= _chunkSize)
        {
            return [normalized];
        }

        var chunks = new List<string>();
        int stride = Math.Max(1, _chunkSize - Math.Max(0, _chunkOverlap));

        for (int start = 0; start < normalized.Length; start += stride)
        {
            int length = Math.Min(_chunkSize, normalized.Length - start);
            string candidate = normalized.Substring(start, length).Trim();

            if (!string.IsNullOrWhiteSpace(candidate))
            {
                chunks.Add(candidate);
            }

            if (start + length >= normalized.Length)
            {
                break;
            }
        }

        return chunks;
    }

    private static string NormalizeWhitespace(string input)
    {
        var builder = new StringBuilder(input.Length);
        bool previousWasWhitespace = false;

        foreach (char character in input)
        {
            if (char.IsWhiteSpace(character))
            {
                if (!previousWasWhitespace)
                {
                    builder.Append(' ');
                    previousWasWhitespace = true;
                }
            }
            else
            {
                builder.Append(character);
                previousWasWhitespace = false;
            }
        }

        return builder.ToString().Trim();
    }
}
