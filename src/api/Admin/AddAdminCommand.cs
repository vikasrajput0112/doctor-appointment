using System.Text;

namespace DoctorAppointment.Api.Admin;

/// <summary>
/// Command line: <c>dotnet run --project src/api -- add-admin NAME</c>.
/// Asks for the password, so it is never written in code, settings or command history.
/// </summary>
public static class AddAdminCommand
{
    public static async Task<int> RunAsync(IServiceProvider services, string username)
    {
        Console.Write($"Password for {username}: ");
        var password = Console.IsInputRedirected ? Console.ReadLine() ?? "" : ReadHidden();
        try
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AdminAccounts>().SetPasswordAsync(username, password);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        Console.WriteLine($"Admin {username} is ready to sign in.");
        return 0;
    }

    private static string ReadHidden()
    {
        var text = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace) { if (text.Length > 0) text.Length--; }
            else if (!char.IsControl(key.KeyChar)) text.Append(key.KeyChar);
        }
        Console.WriteLine();
        return text.ToString();
    }
}
