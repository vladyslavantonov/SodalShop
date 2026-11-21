namespace SodaL_coursework.ViewModels;

public sealed record ComparisonProduct(int Id, int CategoryId, string Category, string Name, string? Brand,
    string? SKU, decimal EffectivePrice, bool IsAvailable);

public sealed record ComparisonRow(string Name, IReadOnlyList<string> Values);

public sealed record ComparisonPage(IReadOnlyList<ComparisonProduct> Products, IReadOnlyList<ComparisonRow> Rows);
