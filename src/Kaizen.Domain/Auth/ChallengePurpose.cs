namespace Kaizen.Domain.Auth;

/// <summary>What an emailed link does. A link of one purpose never works for another.</summary>
public enum ChallengePurpose
{
    SignIn,

    /// <summary>Creates an account for a Google identity.</summary>
    GoogleSignup,

    /// <summary>Attaches a Google identity to an account that exists.</summary>
    GoogleLink,
}
