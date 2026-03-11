using System.Text;
using DocumentsRagAgent.Application.Abstractions;
using UglyToad.PdfPig;
using VersOne.Epub;

namespace DocumentsRagAgent.Infrastructure.Extraction;

internal sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    public async Task<string> ExtractTextAsync(string path, CancellationToken cancellationToken)
    {
        string extension = Path.GetExtension(path);

        return extension.ToLowerInvariant() switch
        {
            ".pdf" => ExtractPdf(path),
            ".epub" => await ExtractEpubAsync(path),
            ".txt" or ".md" => await File.ReadAllTextAsync(path, cancellationToken),
            _ => string.Empty,
        };
    }

    private static string ExtractPdf(string path)
    {
        try
        {
            using var document = PdfDocument.Open(path);
            var builder = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                builder.AppendLine(page.Text);
            }

            return builder.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    private static async Task<string> ExtractEpubAsync(string path)
    {
        try
        {
            var book = await EpubReader.ReadBookAsync(path);
            IEnumerable<string?> chapters = book.ReadingOrder.Select(chapter => chapter.Content);
            return string.Join("\n\n", chapters.Where(content => !string.IsNullOrWhiteSpace(content))!);
        }
        catch
        {
            return string.Empty;
        }
    }
}
