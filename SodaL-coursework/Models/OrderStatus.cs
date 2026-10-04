namespace SodaL_coursework.Models;

public static class OrderStatus
{
    public const string New = "New";
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { New, Processing, Completed, Cancelled });
    public static bool CanTransition(string from, string to) => from switch
    {
        New => to is Processing or Completed or Cancelled,
        Processing => to is Completed or Cancelled,
        _ => false
    };
    public static string DisplayName(string status) => status switch
    {
        New => "Нове", Processing => "В обробці", Completed => "Виконано", Cancelled => "Скасовано",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
