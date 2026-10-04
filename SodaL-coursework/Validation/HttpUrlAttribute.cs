using System.ComponentModel.DataAnnotations;

namespace SodaL_coursework.Validation;

public sealed class HttpUrlAttribute : ValidationAttribute
{
    public HttpUrlAttribute() : base("Введіть абсолютне посилання http:// або https:// без облікових даних.") { }

    public override bool IsValid(object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return true;
        return value is string url && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrEmpty(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);
    }
}
