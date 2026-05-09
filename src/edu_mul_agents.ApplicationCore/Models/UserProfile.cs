namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Domain model representing user profile information from Microsoft Graph API.
/// </summary>
public class UserProfile
{
    // Core identity
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? UserPrincipalName { get; set; }
    
    // Work info
    public string? JobTitle { get; set; }
    public string? Department { get; set; }
    public string? OfficeLocation { get; set; }
    public string? CompanyName { get; set; }
    
    // Contact info
    public string? MobilePhone { get; set; }
    public string? BusinessPhones { get; set; }
    
    // Location
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }
    public string? StreetAddress { get; set; }
    public string? State { get; set; }
    
    // Additional
    public string? EmployeeId { get; set; }
    public string? PreferredLanguage { get; set; }
}
