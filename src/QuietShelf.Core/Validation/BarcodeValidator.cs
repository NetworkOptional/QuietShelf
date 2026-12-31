namespace QuietShelf.Core.Validation;

public sealed record BarcodeValidationResult(bool IsValid, string Normalized, string? Format, string? Error);

/// <summary>
/// Normalizes and validates retail UPC-A (12 digits), EAN-13 (13 digits) and EAN-8 (8 digits) check digits.
/// </summary>
public static class BarcodeValidator
{
    public static BarcodeValidationResult Validate(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return new BarcodeValidationResult(false, string.Empty, null, "Barcode cannot be empty.");
        }

        Span<char> buffer = stackalloc char[rawInput.Length];
        int length = 0;

        foreach (char ch in rawInput)
        {
            if (char.IsWhiteSpace(ch) || ch == '-')
            {
                continue;
            }

            if (!char.IsAsciiDigit(ch))
            {
                return new BarcodeValidationResult(false, string.Empty, null, "Barcode must contain only digits.");
            }

            buffer[length++] = ch;
        }

        string normalized = new(buffer[..length]);

        return normalized.Length switch
        {
            12 when HasValidGtinCheckDigit(normalized) => new BarcodeValidationResult(true, normalized, "UPC-A", null),
            13 when HasValidGtinCheckDigit(normalized) => new BarcodeValidationResult(true, normalized, "EAN-13", null),
            8 when HasValidGtinCheckDigit(normalized) => new BarcodeValidationResult(true, normalized, "EAN-8", null),
            12 or 13 or 8 => new BarcodeValidationResult(false, normalized, null, "Barcode check digit is invalid."),
            _ => new BarcodeValidationResult(false, normalized, null, "Barcode must be 8, 12 or 13 digits (EAN-8, UPC-A or EAN-13).")
        };
    }

    private static bool HasValidGtinCheckDigit(string digits)
    {
        int sum = 0;
        int weightIndex = 0;

        for (int i = digits.Length - 2; i >= 0; i--)
        {
            int digit = digits[i] - '0';
            int weight = (weightIndex % 2 == 0) ? 3 : 1;
            sum += digit * weight;
            weightIndex++;
        }

        int expectedCheck = (10 - (sum % 10)) % 10;
        int actualCheck = digits[^1] - '0';
        return expectedCheck == actualCheck;
    }
}
