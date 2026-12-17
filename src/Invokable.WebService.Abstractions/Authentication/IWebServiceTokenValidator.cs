using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Validates bearer tokens for the REST API. The host application implements this with its token infrastructure, for example a JWT library.</summary>
public interface IWebServiceTokenValidator
{
    /// <summary>Validates a bearer token.</summary>
    /// <param name="token">The bearer token without the "Bearer" scheme prefix.</param>
    /// <param name="cancellationToken">A token that can cancel the validation.</param>
    /// <returns>The authenticated principal, or <see langword="null"/> when the token is invalid.</returns>
    Task<ClaimsPrincipal?> ValidateTokenAsync(string token, CancellationToken cancellationToken = default);
}
