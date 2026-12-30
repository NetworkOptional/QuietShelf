using QuietShelf.Core.Validation;

namespace QuietShelf.Tests;

public sealed class BarcodeValidatorTests
{
    [Theory]
    [InlineData("045496590420", "045496590420", "UPC-A")]
    [InlineData("045496-590420", "045496590420", "UPC-A")]
    [InlineData("0 45496 59042 0", "045496590420", "UPC-A")]
    [InlineData("0045496590420", "0045496590420", "EAN-13")]
    [InlineData("96385074", "96385074", "EAN-8")]
    public void Validate_ValidBarcodes_ReturnsSuccess(string input, string expectedNormalized, string expectedFormat)
    {
        BarcodeValidationResult result = BarcodeValidator.Validate(input);

        Assert.True(result.IsValid);
        Assert.Equal(expectedNormalized, result.Normalized);
        Assert.Equal(expectedFormat, result.Format);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("045496590421")] // bad check digit
    [InlineData("12345")] // invalid length
    [InlineData("04549659042A")] // non-digit
    public void Validate_InvalidBarcodes_ReturnsFailure(string input)
    {
        BarcodeValidationResult result = BarcodeValidator.Validate(input);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }
}
