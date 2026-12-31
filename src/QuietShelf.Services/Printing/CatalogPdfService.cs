using System.Globalization;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using SkiaSharp;

namespace QuietShelf.Services.Printing;

/// <summary>
/// Renders a paginated landscape PDF preservation report of the filtered catalog using SkiaSharp.
/// </summary>
public sealed class CatalogPdfService : ICatalogPdfService
{
    private const float PageWidth = 792f;   // US Letter Landscape (11 in * 72)
    private const float PageHeight = 612f;  // US Letter Landscape (8.5 in * 72)
    private const float Margin = 36f;

    public Task GenerateCatalogReportAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPdfPath,
        string reportTitle = "QuietShelf Physical Game Preservation Report",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPdfPath);
        cancellationToken.ThrowIfCancellationRequested();

        string tempPath = destinationPdfPath + ".tmp";

        var metadata = new SKDocumentPdfMetadata
        {
            Title = reportTitle,
            Author = "QuietShelf",
            Creator = "QuietShelf (Network Optional)"
        };

        using (var stream = File.Create(tempPath))
        using (SKDocument document = SKDocument.CreatePdf(stream, metadata))
        using (var titleFont = new SKFont(SKTypeface.Default, 16f))
        using (var subFont = new SKFont(SKTypeface.Default, 10f))
        using (var headerFont = new SKFont(SKTypeface.Default, 9.5f))
        using (var bodyFont = new SKFont(SKTypeface.Default, 9f))
        using (var textPaint = new SKPaint { Color = SKColors.Black, IsAntialias = true })
        using (var mutedPaint = new SKPaint { Color = new SKColor(90, 90, 90), IsAntialias = true })
        using (var linePaint = new SKPaint { Color = new SKColor(200, 200, 200), StrokeWidth = 1f })
        using (var headerBgPaint = new SKPaint { Color = new SKColor(235, 238, 242), Style = SKPaintStyle.Fill })
        {
            int offlineYes = rows.Count(r => r.OfflinePlayable == PreservationStatus.Yes);
            int totalTitles = rows.Select(r => r.GameTitleId).Distinct().Count();
            string summaryLine = $"Generated {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} | {rows.Count} physical copies across {totalTitles} titles | {offlineYes} verified offline playable";

            const float rowHeight = 20f;
            int rowsPerPage = Math.Max(1, (int)((PageHeight - Margin * 2 - 74f) / rowHeight));
            int totalPages = Math.Max(1, (int)Math.Ceiling((double)rows.Count / rowsPerPage));

            for (int page = 0; page < totalPages; page++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                SKCanvas canvas = document.BeginPage(PageWidth, PageHeight);
                float y = Margin + 14f;

                canvas.DrawText(reportTitle, Margin, y, SKTextAlign.Left, titleFont, textPaint);
                y += 16f;
                canvas.DrawText(summaryLine, Margin, y, SKTextAlign.Left, subFont, mutedPaint);
                y += 14f;

                // Table header
                canvas.DrawRect(Margin, y, PageWidth - Margin * 2, 20f, headerBgPaint);
                float headerTextY = y + 14f;
                DrawColumns(canvas, headerTextY, headerFont, textPaint,
                    "Title", "Platform", "Copy", "Offline", "Download", "Account", "Condition", "Status", "Price");
                y += 22f;

                int start = page * rowsPerPage;
                int end = Math.Min(rows.Count, start + rowsPerPage);

                if (rows.Count == 0)
                {
                    canvas.DrawText("No physical games in this view.", Margin + 4f, y + 14f, SKTextAlign.Left, bodyFont, mutedPaint);
                }
                else
                {
                    for (int i = start; i < end; i++)
                    {
                        CatalogRow row = rows[i];
                        float textY = y + 13f;
                        DrawColumns(canvas, textY, bodyFont, textPaint,
                            Truncate(row.Title, 34),
                            Truncate(row.PlatformText, 13),
                            Truncate(row.CopyPurpose, 13),
                            row.OfflineText,
                            row.DownloadText,
                            row.AccountText,
                            row.Condition.ToString(),
                            row.PlayStatus.ToString(),
                            row.PriceText);

                        canvas.DrawLine(Margin, y + rowHeight - 2f, PageWidth - Margin, y + rowHeight - 2f, linePaint);
                        y += rowHeight;
                    }
                }

                // Footer
                canvas.DrawText(
                    $"QuietShelf | Network Optional | Page {page + 1} of {totalPages}",
                    Margin,
                    PageHeight - Margin + 10f,
                    SKTextAlign.Left,
                    subFont,
                    mutedPaint);

                document.EndPage();
            }

            document.Close();
        }

        File.Move(tempPath, destinationPdfPath, overwrite: true);
        return Task.CompletedTask;
    }

    private static void DrawColumns(
        SKCanvas canvas,
        float y,
        SKFont font,
        SKPaint paint,
        string c1,
        string c2,
        string c3,
        string c4,
        string c5,
        string c6,
        string c7,
        string c8,
        string c9)
    {
        canvas.DrawText(c1, Margin + 4f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c2, Margin + 210f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c3, Margin + 295f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c4, Margin + 380f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c5, Margin + 435f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c6, Margin + 495f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c7, Margin + 550f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c8, Margin + 615f, y, SKTextAlign.Left, font, paint);
        canvas.DrawText(c9, Margin + 675f, y, SKTextAlign.Left, font, paint);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..(maxLength - 3)] + "...";
    }
}
