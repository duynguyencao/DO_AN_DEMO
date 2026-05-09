using Microsoft.Graph;
using edu_mul_agents.ApplicationCore.Interfaces;
using edu_mul_agents.ApplicationCore.Models;

namespace edu_mul_agents.Infrastructure.Services;

/// <summary>
/// Implementation of ICurrentUserService using Microsoft Graph API.
/// Retrieves current user information via GET /me endpoint.
/// </summary>
public class CurrentUserService : ICurrentUserService
{
    private readonly GraphServiceClient _graphClient;

    public CurrentUserService(GraphServiceClient graphClient)
    {
        _graphClient = graphClient;
    }

    public async Task<UserProfile> GetCurrentUserProfileAsync()
    {
        // Fetch all available user profile fields
        var user = await _graphClient.Me
            .Request()
            .Select(string.Join(",", new[]
            {
                "id",
                "displayName",
                "mail",
                "userPrincipalName",
                "jobTitle",
                "department",
                "officeLocation",
                "companyName",
                "mobilePhone",
                "businessPhones",
                "city",
                "country",
                "postalCode",
                "streetAddress",
                "state",
                "employeeId",
                "preferredLanguage"
            }))
            .GetAsync();

        if (user == null)
        {
            throw new InvalidOperationException("Unable to retrieve user profile from Microsoft Graph.");
        }

        return new UserProfile
        {
            Id = user.Id ?? string.Empty,
            DisplayName = user.DisplayName ?? string.Empty,
            Email = user.Mail ?? user.UserPrincipalName ?? string.Empty,
            UserPrincipalName = user.UserPrincipalName,
            JobTitle = user.JobTitle,
            Department = user.Department,
            OfficeLocation = user.OfficeLocation,
            CompanyName = user.CompanyName,
            MobilePhone = user.MobilePhone,
            BusinessPhones = user.BusinessPhones?.Any() == true ? string.Join(", ", user.BusinessPhones) : null,
            City = user.City,
            Country = user.Country,
            PostalCode = user.PostalCode,
            StreetAddress = user.StreetAddress,
            State = user.State,
            EmployeeId = user.EmployeeId,
            PreferredLanguage = user.PreferredLanguage
        };
    }
}
