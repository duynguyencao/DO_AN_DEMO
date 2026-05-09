using edu_mul_agents.ApplicationCore.Models;

namespace edu_mul_agents.ApplicationCore.Interfaces;

/// <summary>
/// Service interface for retrieving current authenticated user information.
/// Implementation uses Microsoft Graph API.
/// </summary>
public interface ICurrentUserService
{
    /// <summary>
    /// Gets the profile of the currently authenticated user.
    /// </summary>
    /// <returns>User profile information</returns>
    Task<UserProfile> GetCurrentUserProfileAsync();
}
