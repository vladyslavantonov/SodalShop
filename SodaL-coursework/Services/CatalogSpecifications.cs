using System.Globalization;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Services;

// Pure validation/mapping shared by the product workflow and focused tests.
public static class CatalogSpecifications
{
    public static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static List<(string Key, string Message)> Parse(int categoryId,
        IReadOnlyList<AttributeDefinition> definitions, IReadOnlyList<SpecificationInput> inputs,
        out List<ProductAttributeValue> values)
    {
        values = [];
        var errors = new List<(string, string)>();
        var byId = definitions.Where(d => d.CategoryId == categoryId).ToDictionary(d => d.Id);
        var seen = new HashSet<int>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            var key = $"Specifications[{i}].Value";
            if (!seen.Add(input.AttributeDefinitionId))
            {
                errors.Add((key, "Характеристику передано повторно."));
                continue;
            }
            if (!byId.TryGetValue(input.AttributeDefinitionId, out var definition))
            {
                errors.Add((key, "Характеристика не належить обраній категорії. Завантажте її характеристики."));
                continue;
            }
            if (!Enum.IsDefined(definition.DataType))
            {
                errors.Add((key, "Непідтримуваний тип характеристики."));
                continue;
            }
            var raw = OptionalText(input.Value);
            if (raw == null) continue; // Missing specifications are allowed; blank removes an existing value.
            var value = new ProductAttributeValue { AttributeDefinitionId = definition.Id };
            switch (definition.DataType)
            {
                case AttributeDataType.Text when raw.Length <= 2000:
                    value.TextValue = raw;
                    break;
                case AttributeDataType.Number when TryParseNumber(raw, out var number):
                    value.NumberValue = number;
                    break;
                case AttributeDataType.Boolean when bool.TryParse(raw, out var boolean):
                    value.BooleanValue = boolean;
                    break;
                default:
                    errors.Add((key, $"Некоректне значення ({definition.DataType}); число вводьте з крапкою (до 28 цифр і 28 дробових знаків), текст — до 2000 символів."));
                    continue;
            }
            values.Add(value);
        }
        return errors;
    }

    internal static bool TryParseNumber(string raw, out decimal number)
    {
        // Decimal.TryParse otherwise rounds overly precise inputs. Reject them explicitly.
        number = default;
        var digits = raw.TrimStart('+', '-').Replace(".", "").TrimStart('0');
        var point = raw.IndexOf('.');
        return digits.Length <= 28 && (point < 0 || raw.Length - point - 1 <= 28)
            && decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out number);
    }

    // Replace only current specifications. OrderItem snapshots are never involved.
    public static void Apply(Product product, int categoryId, IEnumerable<ProductAttributeValue> values)
    {
        var replacements = values.ToDictionary(v => v.AttributeDefinitionId);
        foreach (var current in product.AttributeValues.ToList())
        {
            if (!replacements.Remove(current.AttributeDefinitionId, out var replacement))
                product.AttributeValues.Remove(current);
            else
            {
                current.TextValue = replacement.TextValue;
                current.NumberValue = replacement.NumberValue;
                current.BooleanValue = replacement.BooleanValue;
            }
        }
        product.CategoryId = categoryId;
        product.AttributeValues.AddRange(replacements.Values);
    }

    public static string Format(ProductAttributeValue value) => value.TextValue
        ?? value.NumberValue?.ToString(CultureInfo.InvariantCulture)
        ?? (value.BooleanValue.HasValue ? (value.BooleanValue.Value ? "true" : "false") : string.Empty);
}
