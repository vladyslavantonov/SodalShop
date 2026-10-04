namespace SodaL_coursework.Security;

public static class AppRoles
{
    public const string Customer = "Customer";
    public const string Manager = "Manager";
    public const string Admin = "Admin";
    public const string OrderStaff = Admin + "," + Manager;
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Customer, Manager, Admin });
}
