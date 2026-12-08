using Microsoft.AspNetCore.Identity;

namespace MotoGarage.Data;

public static class IdentitySeed
{
    public const string User = "User";
    public const string Administrator = "Administrator";

    public static async Task RunAsync(IServiceProvider services, IConfiguration config)
    {
        await EnsureRolesAsync(services);

        var email = config["Admin:Email"];
        var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrEmpty(password))
            return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Set both Admin:Email and Admin:Password.");

        Check(await ProvisionAdministratorAsync(services, email, password));
    }

    public static async Task EnsureRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { User, Administrator })
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)));
    }

    public static async Task<IdentityResult> ProvisionAdministratorAsync(
        IServiceProvider services, string email, string password)
    {
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new IdentityUser { Email = email, UserName = email };
            var created = await users.CreateAsync(admin, password);
            if (!created.Succeeded)
                return created;
        }
        else if (!await users.CheckPasswordAsync(admin, password))
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "InvalidAdministratorCredentials",
                Description = "За този имейл има акаунт. Въведи текущата му парола или използвай друг имейл."
            });
        }

        var missingRoles = new List<string>();
        foreach (var role in new[] { User, Administrator })
            if (!await users.IsInRoleAsync(admin, role))
                missingRoles.Add(role);

        return missingRoles.Count == 0 ? IdentityResult.Success : await users.AddToRolesAsync(admin, missingRoles);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
    }
}
