using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;

namespace Kaizen.Api.Auth;

/// <summary>What an operator runs to set the owner. No output has the email.</summary>
internal static class OwnerCommands
{
    public const string Grant = "grant-owner";
    public const string Show = "show-owner";

    /// <summary>
    /// Reads the email from the input and not from an argument, which the shell history and the process list
    /// would show. Returns the exit code.
    /// </summary>
    public static async Task<int> GrantAsync(IServiceProvider services, TextReader input, TextWriter output)
    {
        await output.WriteAsync("Email of the owner: ");

        if (EmailNormalizer.Normalize(await input.ReadLineAsync() ?? string.Empty) is not { } email)
        {
            await output.WriteLineAsync("This is not an email.");

            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<GrantOwner>()
            .ExecuteAsync(email, CancellationToken.None);
        await output.WriteLineAsync(result.IsSuccess
            ? $"The owner can sign in with Google until {result.Value:u}. Then run {Show}."
            : result.Error.Message);

        return result.IsSuccess ? 0 : 1;
    }

    /// <summary>Shows the account ID, which Next.js needs to link the workspace.</summary>
    public static async Task<int> ShowAsync(IServiceProvider services, TextWriter output)
    {
        await using var scope = services.CreateAsyncScope();
        var owner = await scope.ServiceProvider.GetRequiredService<IOwnerGrantStore>()
            .FindOwnerAsync(CancellationToken.None);
        await output.WriteLineAsync(owner?.ToString() ?? "No owner yet.");

        return owner is null ? 1 : 0;
    }
}
