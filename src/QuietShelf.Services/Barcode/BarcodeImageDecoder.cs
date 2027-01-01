using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Validation;
using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace QuietShelf.Services.Barcode;

/// <summary>
/// Uses SkiaSharp and ZXing.Net to read UPC/EAN barcodes from a temporary local image file without retaining the photo.
/// </summary>
public sealed class BarcodeImageDecoder : IBarcodeDecoder
{
    public const long MaxImageBytes = 15L * 1024L * 1024L;

    public async Task<string?> DecodeFromImageAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);

        if (!File.Exists(imagePath))
        {
            throw new FileNotFoundException("Selected barcode image does not exist.", imagePath);
        }

        var fileInfo = new FileInfo(imagePath);
        if (fileInfo.Length == 0 || fileInfo.Length > MaxImageBytes)
        {
            throw new InvalidDataException("Barcode image file is empty or exceeds 15 MB.");
        }

        byte[] rawBytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        using SKData rawData = SKData.CreateCopy(rawBytes);
        using SKCodec? codec = SKCodec.Create(rawData);
        if (codec is null)
        {
            throw new InvalidDataException("Selected file is not a valid image.");
        }

        using SKBitmap? decoded = SKBitmap.Decode(codec);
        if (decoded is null)
        {
            throw new InvalidDataException("Selected file is not a valid image.");
        }

        var rgbaInfo = new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var rgbaBitmap = new SKBitmap(rgbaInfo);
        if (!decoded.CopyTo(rgbaBitmap, SKColorType.Rgba8888))
        {
            using var canvas = new SKCanvas(rgbaBitmap);
            using var image = SKImage.FromBitmap(decoded);
            canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        }

        byte[] pixelBytes = rgbaBitmap.Bytes;
        var luminanceSource = new RGBLuminanceSource(
            pixelBytes,
            rgbaBitmap.Width,
            rgbaBitmap.Height,
            RGBLuminanceSource.BitmapFormat.RGBA32);

        DecodingOptions options = new()
        {
            TryHarder = true,
            TryInverted = true,
            PossibleFormats =
            [
                BarcodeFormat.UPC_A,
                BarcodeFormat.EAN_13,
                BarcodeFormat.EAN_8,
                BarcodeFormat.UPC_E
            ]
        };

        var hybridReader = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = options
        };

        Result? result = hybridReader.Decode(luminanceSource);
        if (result is null || string.IsNullOrWhiteSpace(result.Text))
        {
            var globalReader = new BarcodeReaderGeneric(null, ls => new GlobalHistogramBinarizer(ls), null)
            {
                AutoRotate = true,
                Options = options
            };
            result = globalReader.Decode(luminanceSource);
        }

        if (result is null || string.IsNullOrWhiteSpace(result.Text))
        {
            return null;
        }

        BarcodeValidationResult validation = BarcodeValidator.Validate(result.Text);
        return validation.IsValid ? validation.Normalized : result.Text.Trim();
    }
}
