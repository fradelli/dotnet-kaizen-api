using System.Globalization;

namespace Kaizen.Domain.Auth;

public static class EmailNormalizer
{
    private static readonly IdnMapping _domains = new() { UseStd3AsciiRules = true };

    /// <summary>
    /// Gives the only form in which an email is stored and compared: no outer spaces, lowercase, and the
    /// domain in ASCII. Dots and <c>+</c> stay, because their meaning depends on the provider.
    /// Returns null when the text has no valid domain.
    /// </summary>
    public static string? Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

#pragma warning disable CA1308 // An address is shown to people in lowercase.
        var text = email.Trim().ToLowerInvariant();
#pragma warning restore CA1308
        var at = text.LastIndexOf('@');

        if (at < 1 || at == text.Length - 1)
        {
            return null;
        }

        try
        {
            return $"{text[..at]}@{_domains.GetAscii(text[(at + 1)..])}";
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
