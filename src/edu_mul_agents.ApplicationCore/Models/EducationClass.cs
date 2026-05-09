namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Class/Course information from Microsoft Graph Education API.
/// Maps to educationClass resource.
/// Used by voice tools: get_classes, get_class_info
/// </summary>
public class EducationClass
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    
    /// <summary>
    /// Class description (syllabus, overview).
    /// </summary>
    public string? Description { get; set; }
    
    /// <summary>
    /// Unique code for the class (e.g., "MATH101").
    /// </summary>
    public string? ClassCode { get; set; }
    
    /// <summary>
    /// Mail nickname for the class's Microsoft 365 group.
    /// </summary>
    public string? MailNickname { get; set; }
}
