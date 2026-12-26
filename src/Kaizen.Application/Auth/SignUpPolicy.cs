namespace Kaizen.Application.Auth;

/// <summary>Tells whether a sign-in method may create an account. Existing accounts sign in anyway.</summary>
public sealed record SignUpPolicy(bool IsOpen);
