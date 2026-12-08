using System.ComponentModel.DataAnnotations;
using System.Text;

namespace MotoGarage.Data;

internal static class AdminConsole
{
    public static async Task<int> RunAsync(IServiceProvider services)
    {
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Отвори Setup-Admin.cmd в интерактивен команден прозорец.");
            return 1;
        }

        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("MotoGarage | Настройване на администратор");
        Console.Write("Имейл: ");
        var email = Console.ReadLine()?.Trim();
        if (email is null or { Length: > 254 } || !new EmailAddressAttribute().IsValid(email))
        {
            Console.Error.WriteLine("Въведи валиден имейл адрес.");
            return 1;
        }

        Console.WriteLine("За нов акаунт използвай 12–128 знака с латинска буква и цифра.");
        var password = ReadPassword("Парола: ");
        var confirmation = ReadPassword("Повтори паролата: ");
        if (password.Length == 0 || password != confirmation)
        {
            Console.Error.WriteLine("Паролите са празни или се различават.");
            return 1;
        }

        var result = await IdentitySeed.ProvisionAdministratorAsync(services, email, password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                Console.Error.WriteLine(error.Description);
            return 1;
        }

        Console.WriteLine("Администраторът е готов. Отвори сайта и влез с въведения имейл и парола.");
        return 0;
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        var password = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace && password.Length > 0)
                password.Length--;
            else if (!char.IsControl(key.KeyChar))
                password.Append(key.KeyChar);
        }
        Console.WriteLine();
        return password.ToString();
    }
}
