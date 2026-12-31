using QuietShelf.Core.Interfaces;
using QuietShelf.Data;
using SkiaSharp;

namespace QuietShelf.Services.Media;

/// <summary>
/// Decodes, resizes and re-encodes uploaded or downloaded cover art as local PNG files while blocking path traversal
/// and cleaning up unreferenced image files.
/// </summary>
public sealed class CoverArtService(StoragePaths paths) : ICoverArtService
{
    public const long MaxImageBytes = 15L * 1024L * 1024L;
    public const int MaxImageHeightPx = 900;

    public async Task<string> ImportCoverArtAsync(string sourceImagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceImagePath);

        if (!File.Exists(sourceImagePath))
        {
            throw new FileNotFoundException("Selected cover art image does not exist.", sourceImagePath);
        }

        var fileInfo = new FileInfo(sourceImagePath);
        if (fileInfo.Length == 0 || fileInfo.Length > MaxImageBytes)
        {
            throw new InvalidDataException($"Cover art file must be between 1 byte and {MaxImageBytes / (1024 * 1024)} MB.");
        }

        byte[] rawBytes = await File.ReadAllBytesAsync(sourceImagePath, cancellationToken);
        return await ImportCoverArtBytesAsync(rawBytes, cancellationToken);
    }

    public async Task<string> ImportCoverArtBytesAsync(byte[] rawBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rawBytes);

        if (rawBytes.Length == 0 || rawBytes.Length > MaxImageBytes)
        {
            throw new InvalidDataException($"Cover art file must be between 1 byte and {MaxImageBytes / (1024 * 1024)} MB.");
        }

        paths.EnsureDirectoriesExist();

        using SKData rawData = SKData.CreateCopy(rawBytes);
        using SKCodec codec = SKCodec.Create(rawData)
            ?? throw new InvalidDataException("Selected file is not a valid image.");
        using SKBitmap decoded = SKBitmap.Decode(codec)
            ?? throw new InvalidDataException("Selected file is not a valid image.");

        if (decoded.Width <= 0 || decoded.Height <= 0)
        {
            throw new InvalidDataException("Selected image has invalid dimensions.");
        }

        SKBitmap toEncode = decoded;
        SKBitmap? resized = null;

        try
        {
            if (decoded.Height > MaxImageHeightPx)
            {
                double scale = (double)MaxImageHeightPx / decoded.Height;
                int targetWidth = Math.Max(1, (int)Math.Round(decoded.Width * scale));
                var targetInfo = new SKImageInfo(targetWidth, MaxImageHeightPx, SKColorType.Rgba8888, SKAlphaType.Premul);
                resized = decoded.Resize(targetInfo, SKSamplingOptions.Default)
                    ?? throw new InvalidDataException("Failed to resize cover art image.");
                toEncode = resized;
            }

            using SKImage image = SKImage.FromBitmap(toEncode);
            using SKData pngData = image.Encode(SKEncodedImageFormat.Png, 90)
                ?? throw new InvalidDataException("Failed to encode sanitized cover art PNG.");

            string safeFileName = $"cover-{Guid.NewGuid():N}.png";
            string destinationPath = Path.Combine(paths.CoverArtDirectory, safeFileName);
            string tempPath = destinationPath + ".tmp";

            await File.WriteAllBytesAsync(tempPath, pngData.ToArray(), cancellationToken);
            File.Move(tempPath, destinationPath, overwrite: true);
            return safeFileName;
        }
        finally
        {
            resized?.Dispose();
        }
    }

    public string? ResolveCoverArtPath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        if (fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        string fullPath = Path.GetFullPath(Path.Combine(paths.CoverArtDirectory, fileName));
        string rootPath = Path.GetFullPath(paths.CoverArtDirectory) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPath, StringComparison.Ordinal))
        {
            return null;
        }

        return File.Exists(fullPath) ? fullPath : null;
    }

    public void DeleteCoverArtIfUnused(string? fileName, bool isStillReferenced)
    {
        if (isStillReferenced || string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }

        string? resolved = ResolveCoverArtPath(fileName);
        if (resolved is not null && File.Exists(resolved))
        {
            File.Delete(resolved);
        }
    }
}
