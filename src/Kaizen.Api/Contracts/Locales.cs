using Kaizen.Application.Auth;

namespace Kaizen.Api.Contracts;

/// <summary>The locale codes of the web app.</summary>
internal static class Locales
{
    public const string Portuguese = "pt-BR";
    public const string English = "en";

    /// <summary>Returns English, the default of the web app, for every other value.</summary>
    public static LinkLanguage Read(string? locale) =>
        locale == Portuguese ? LinkLanguage.Portuguese : LinkLanguage.English;
}
