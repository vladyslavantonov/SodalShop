using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Security;

namespace SodaL_coursework.Data;

public static class IdentityInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentityInitializer));

        foreach (var name in AppRoles.All)
        {
            if (await roles.RoleExistsAsync(name)) continue;
            var result = await roles.CreateAsync(new IdentityRole(name));
            // Another instance may have created the same role concurrently.
            if (!result.Succeeded && !await roles.RoleExistsAsync(name))
                throw new InvalidOperationException("Application role initialization failed.");
        }

        var email = configuration["BootstrapAdmin:Email"];
        if (!string.IsNullOrWhiteSpace(email))
        {
            var normalizedEmail = users.NormalizeEmail(email.Trim());
            var matches = await users.Users.Where(u => u.NormalizedEmail == normalizedEmail).Take(2).ToListAsync();
            if (matches.Count != 1)
            {
                logger.LogWarning("BootstrapAdmin did not identify exactly one existing user. No administrator was provisioned. Verify the configured account, then restart.");
            }
            else if (!await users.IsInRoleAsync(matches[0], AppRoles.Admin))
            {
                await EnsureRoleAsync(users, matches[0], AppRoles.Admin);
                logger.LogInformation("The configured existing bootstrap account received the Admin role.");
            }
        }

        // Only backfill users without any application role; never remove staff roles.
        foreach (var user in await users.Users.ToListAsync())
        {
            var assigned = await users.GetRolesAsync(user);
            if (!assigned.Any(role => AppRoles.All.Contains(role, StringComparer.OrdinalIgnoreCase)))
                await EnsureRoleAsync(users, user, AppRoles.Customer);
        }
    }

    private static async Task EnsureRoleAsync(UserManager<IdentityUser> users, IdentityUser user, string role)
    {
        var result = await users.AddToRoleAsync(user, role);
        if (!result.Succeeded && !await users.IsInRoleAsync(user, role))
            throw new InvalidOperationException("Application role assignment failed.");
    }
}
