using System.Threading;
using System.Threading.Tasks;

namespace Invokable.WebService.Abstractions.Authentication;

/// <summary>Validates dashboard credentials. The host application implements this against its user store.</summary>
public interface IDashboardCredentialValidator
{
    /// <summary>Validates a user name and password combination.</summary>
    /// <param name="userName">The user name from the request.</param>
    /// <param name="password">The password from the request.</param>
    /// <param name="cancellationToken">A token that can cancel the validation.</param>
    /// <returns><see langword="true"/> when the credentials are valid.</returns>
    Task<bool> ValidateAsync(string userName, string password, CancellationToken cancellationToken = default);
}
