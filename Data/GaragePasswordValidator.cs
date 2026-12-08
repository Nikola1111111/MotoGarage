using Microsoft.AspNetCore.Identity;

namespace MotoGarage.Data;

public sealed class GaragePasswordValidator : IPasswordValidator<IdentityUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<IdentityUser> manager, IdentityUser user, string? password)
    {
        if (password is null || password.Length is < 12 or > 128 ||
            !password.Any(char.IsAsciiLetter) || !password.Any(char.IsAsciiDigit))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "GaragePasswordFormat",
                Description = "Паролата трябва да е от 12 до 128 знака и да съдържа поне една латинска буква и една цифра."
            }));
        }
        return Task.FromResult(IdentityResult.Success);
    }
}
