using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kaizen.IntegrationTests;

/// <summary>What the next ID token says. The defaults are a valid Gmail account.</summary>
public sealed record GoogleToken(string Subject = "subject-a", string Email = "ana@gmail.com")
{
    public bool EmailVerified { get; init; } = true;

    public string? HostedDomain { get; init; }

    public string Issuer { get; init; } = "https://accounts.google.com";

    public string Audience { get; init; } = FakeGoogle.ClientId;

    public string? Nonce { get; init; }

    public TimeSpan Age { get; init; }

    public bool HasForeignSignature { get; init; }
}

/// <summary>
/// Answers the calls that the API makes to Google: configuration, keys, and the code exchange. It checks the
/// client, the redirect URI, and PKCE as Google does, and signs real tokens.
/// </summary>
public sealed class FakeGoogle : HttpMessageHandler
{
    public const string ClientId = "client.apps.googleusercontent.com";
    public const string ClientSecret = "fake-google-client-secret";

    private const string Origin = "https://accounts.google.com";
    private static readonly RsaSecurityKey _key = CreateKey();
    private static readonly RsaSecurityKey _foreignKey = CreateKey();
    private readonly Dictionary<string, (GoogleToken Token, Dictionary<string, string> Request)> _codes = [];

    public bool IsDown { get; set; }

    public string? LastIdToken { get; private set; }

    /// <summary>Plays the consent page: returns the address where Google sends the browser.</summary>
    public string Approve(Uri authorizationUrl, GoogleToken token)
    {
        var request = QueryHelpers.ParseQuery(authorizationUrl.Query).ToDictionary(item => item.Key, item => item.Value.ToString());
        var code = $"code-{Guid.NewGuid():N}";
        _codes[code] = (token, request);

        return $"/auth/google/callback?state={Uri.EscapeDataString(request["state"])}&code={code}";
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (IsDown)
        {
            throw new HttpRequestException("Google does not answer.");
        }

        return request.RequestUri!.AbsolutePath switch
        {
            "/.well-known/openid-configuration" => Json(new Dictionary<string, object>
            {
                ["issuer"] = Origin,
                ["authorization_endpoint"] = $"{Origin}/o/oauth2/v2/auth",
                ["token_endpoint"] = $"{Origin}/token",
                ["jwks_uri"] = $"{Origin}/certs",
            }),
            "/certs" => Json(new { keys = new[] { CreateJwk() } }),
            "/token" => Exchange(QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
                .ToDictionary(item => item.Key, item => item.Value.ToString())),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private HttpResponseMessage Exchange(Dictionary<string, string> form)
    {
        if (!_codes.Remove(form["code"], out var issued)
            || form["client_id"] != ClientId
            || form["client_secret"] != ClientSecret
            || form["redirect_uri"] != issued.Request["redirect_uri"]
            || Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"])))
                != issued.Request["code_challenge"])
        {
            return Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
        }

        LastIdToken = Sign(issued.Token, issued.Token.Nonce ?? issued.Request["nonce"]);

        return Json(new { access_token = "fake-access-token", id_token = LastIdToken, token_type = "Bearer", expires_in = 3600 });
    }

    private static string Sign(GoogleToken token, string nonce)
    {
        var issuedAt = DateTime.UtcNow - token.Age;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = token.Subject,
            ["email"] = token.Email,
            ["email_verified"] = token.EmailVerified,
            ["nonce"] = nonce,
        };

        if (token.HostedDomain is { } domain)
        {
            claims["hd"] = domain;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = token.Issuer,
            Audience = token.Audience,
            Claims = claims,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = issuedAt.AddHours(1),
            SigningCredentials = new SigningCredentials(
                token.HasForeignSignature ? _foreignKey : _key,
                SecurityAlgorithms.RsaSha256),
        });
    }

    private static object CreateJwk()
    {
        var parameters = _key.Parameters;

        return new
        {
            kty = "RSA",
            use = "sig",
            alg = "RS256",
            kid = _key.KeyId,
            n = Base64UrlEncoder.Encode(parameters.Modulus),
            e = Base64UrlEncoder.Encode(parameters.Exponent),
        };
    }

    // The same ID on both keys, so only the signature tells them apart.
    private static RsaSecurityKey CreateKey()
    {
        // RSA creates its key at the first use, so without the export two parallel tests would create two.
        using var rsa = RSA.Create(2048);

        return new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: true)) { KeyId = "key-1" };
    }

    private static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = JsonContent.Create(body) };
}
