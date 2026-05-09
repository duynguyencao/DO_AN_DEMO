namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Student profile from Microsoft Graph API.
/// Includes education-specific fields như grade, school.
/// </summary>
public class StudentProfile
{
    // Core identity from Azure AD
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    
    // Education-specific fields (from educationUser endpoint)
    public string? Grade { get; set; }
    public string? ExternalId { get; set; }  // Student ID in school system
    
    // School info
    public string? SchoolName { get; set; }
    
    // Contact info
    public string? MobilePhone { get; set; }
}
