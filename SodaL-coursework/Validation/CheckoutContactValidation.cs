using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace SodaL_coursework.Validation;

// Validate the length of the value that checkout will actually persist.
public sealed class TrimmedStringLengthAttribute(int maximumLength) : StringLengthAttribute(maximumLength)
{
    public override bool IsValid(object? value) => base.IsValid(value is string text ? text.Trim() : value);
}

public sealed class CustomerNameAttribute : ValidationAttribute
{
    public CustomerNameAttribute() : base("Ім'я має містити літери. Дозволені літери будь-якої мови, пробіли, дефіс і апостроф.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true; // Required handles missing values.
        if (value is not string text) return false;
        var runes = text.Trim().EnumerateRunes();
        return runes.Any(Rune.IsLetter) && runes.All(rune => Rune.IsLetter(rune)
            // Combining marks are part of ordinary names in many writing systems.
            || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpaceSeparator
            || rune.Value is '-' or '\'' or '’');
    }
}

public sealed class InternationalPhoneAttribute : ValidationAttribute
{
    public InternationalPhoneAttribute() : base("Вкажіть телефон із 7–15 цифр. Дозволені початковий +, пробіли, дужки та дефіси.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        if (value is not string text) return false;
        text = text.Trim();
        var digits = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character is >= '0' and <= '9') digits++;
            else if (character == '+' && index == 0) continue;
            else if (character is '(' or ')' or '-' || char.GetUnicodeCategory(character) == UnicodeCategory.SpaceSeparator) continue;
            else return false;
        }
        return digits is >= 7 and <= 15;
    }
}

public sealed class ContainsUnicodeLetterAttribute : ValidationAttribute
{
    public ContainsUnicodeLetterAttribute() : base("Адреса має містити хоча б одну літеру, а не лише цифри чи знаки пунктуації.") { }

    public override bool IsValid(object? value) =>
        value is null || value is string text && text.EnumerateRunes().Any(Rune.IsLetter);
}
