using Kaizen.Domain.Auth;

namespace Kaizen.Application.Auth;

public interface ILinkSender
{
    Task SendAsync(
        ChallengePurpose purpose,
        string email,
        string token,
        LinkLanguage language,
        CancellationToken cancellationToken);
}
