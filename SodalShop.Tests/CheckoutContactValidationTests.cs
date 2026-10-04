using System.ComponentModel.DataAnnotations;
using SodaL_coursework.ViewModels;
using Xunit;

namespace SodalShop.Tests;

public class CheckoutContactValidationTests
{
    [Theory]
    [InlineData("Vladyslav Antonov")]
    [InlineData("Владислав Антонов")]
    [InlineData("Jean-Pierre O'Connor")]
    [InlineData("О’Connor")]
    [InlineData("李 明")]
    [InlineData("अनिता शर्मा")]
    [InlineData("Jose\u0301 Alvarez")]
    [InlineData("𐐀𐐨")]
    [InlineData("  Vladyslav Antonov  ")]
    public void NameAcceptsInternationalLettersAndNormalSeparators(string name)
    {
        var input = ValidInput();
        input.CustomerName = name;
        Assert.Empty(Errors(input));
    }

    [Theory]
    [InlineData("1234121")]
    [InlineData("---''’")]
    [InlineData("Vlad123")]
    [InlineData("Vlad@Antonov")]
    [InlineData("  A  ")]
    [InlineData(" ")]
    [InlineData("")]
    public void NameRejectsMissingShortOrInvalidCharacters(string name)
    {
        var input = ValidInput();
        input.CustomerName = name;
        AssertFieldError(input, nameof(input.CustomerName));
    }

    [Theory]
    [InlineData("+49 151 12345678")]
    [InlineData("+380 (67) 123-45-67")]
    [InlineData("0671234567")]
    [InlineData("1234567")]
    [InlineData("+123456789012345")]
    [InlineData("  +49 151 12345678  ")]
    [InlineData("+49\u00a0151\u00a012345678")]
    public void PhoneAcceptsInternationalFormattingAndDigitBoundaries(string phone)
    {
        var input = ValidInput();
        input.PhoneNumber = phone;
        Assert.Empty(Errors(input));
        Assert.Equal(phone, input.PhoneNumber); // Validation must not rewrite formatting.
    }

    [Theory]
    [InlineData("abc123")]
    [InlineData("123")]
    [InlineData("123456")]
    [InlineData("1234567890123456")]
    [InlineData("++49abc")]
    [InlineData("++4915112345678")]
    [InlineData("49+15112345678")]
    [InlineData("1234567/89")]
    [InlineData("1234567.89")]
    [InlineData("1234567\n89")]
    [InlineData("１２３４５６７")]
    [InlineData(" ")]
    public void PhoneRejectsInvalidDigitCountsLettersAndPunctuation(string phone)
    {
        var input = ValidInput();
        input.PhoneNumber = phone;
        AssertFieldError(input, nameof(input.PhoneNumber));
    }

    [Theory]
    [InlineData("Hauptstraße 12")]
    [InlineData("вул. Дерибасівська, 10")]
    [InlineData("221B Baker Street")]
    [InlineData("東京都 新宿区 1-2-3")]
    [InlineData("  Apt. 4/B, 221B Baker Street  ")]
    public void AddressAcceptsUnicodeNumbersAndOrdinaryPunctuation(string address)
    {
        var input = ValidInput();
        input.Address = address;
        Assert.Empty(Errors(input));
    }

    [Theory]
    [InlineData("1231423123123")]
    [InlineData("--- , / ()")]
    [InlineData("  A1  ")]
    [InlineData(" ")]
    [InlineData("")]
    public void AddressRejectsMissingShortOrLetterlessValues(string address)
    {
        var input = ValidInput();
        input.Address = address;
        AssertFieldError(input, nameof(input.Address));
    }

    [Fact]
    public void LengthLimitsApplyToTrimmedValues()
    {
        var input = ValidInput();
        input.CustomerName = "  " + new string('A', 50) + "  ";
        input.Address = "  " + new string('A', 200) + "  ";
        Assert.Empty(Errors(input));
        input.CustomerName = new string('A', 51);
        input.Address = new string('A', 201);
        input.PhoneNumber = "1234567" + new string(' ', 34) + "8";
        AssertFieldError(input, nameof(input.CustomerName));
        AssertFieldError(input, nameof(input.Address));
        AssertFieldError(input, nameof(input.PhoneNumber));
    }

    private static CheckoutInput ValidInput() => new()
    {
        CheckoutToken = new string('A', 64), CustomerName = "Vladyslav Antonov",
        PhoneNumber = "+380 (67) 123-45-67", Address = "221B Baker Street"
    };

    private static List<ValidationResult> Errors(CheckoutInput input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results;
    }

    private static void AssertFieldError(CheckoutInput input, string field) =>
        Assert.Contains(Errors(input), result => result.MemberNames.Contains(field));
}
