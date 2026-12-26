using Kaizen.Application.Auth;
using Kaizen.Domain.Auth;

namespace Kaizen.Infrastructure.Email;

/// <summary>What the email of a link says. The texts have no character that needs an escape in HTML.</summary>
internal sealed record LinkText(string Subject, string Action, string Validity, string Warning)
{
    private static readonly string _minutes = $"{AuthChallenge.Lifetime.TotalMinutes}";

    public static LinkText Get(ChallengePurpose purpose, LinkLanguage language) =>
        language == LinkLanguage.English ? GetEnglish(purpose) : GetPortuguese(purpose);

    private static LinkText GetPortuguese(ChallengePurpose purpose)
    {
        var validity = $"O link vale por {_minutes} minutos e funciona uma única vez.";
        const string ignore = "Se você não pediu este link, ignore este e-mail.";

        return purpose switch
        {
            ChallengePurpose.SignIn => new("Seu link para entrar no Kaizen", "Entrar no Kaizen", validity, ignore),
            ChallengePurpose.GoogleSignup => new(
                "Confirme seu e-mail para criar sua conta no Kaizen",
                "Criar minha conta com o Google",
                validity,
                ignore),
            ChallengePurpose.GoogleLink => new(
                "Confirme a entrada com o Google na sua conta do Kaizen",
                "Permitir a entrada com o Google na minha conta",
                validity,
                "Se não foi você, não abra o link: ele daria acesso à sua conta a outra pessoa."),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unknown purpose."),
        };
    }

    private static LinkText GetEnglish(ChallengePurpose purpose)
    {
        var validity = $"The link lasts {_minutes} minutes and works only once.";
        const string ignore = "If you did not ask for this link, ignore this email.";

        return purpose switch
        {
            ChallengePurpose.SignIn => new("Your link to sign in to Kaizen", "Sign in to Kaizen", validity, ignore),
            ChallengePurpose.GoogleSignup => new(
                "Confirm your email to create your Kaizen account",
                "Create my account with Google",
                validity,
                ignore),
            ChallengePurpose.GoogleLink => new(
                "Confirm Google sign-in for your Kaizen account",
                "Allow Google sign-in to my account",
                validity,
                "If this was not you, do not open the link: it would give another person access to your account."),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unknown purpose."),
        };
    }
}
