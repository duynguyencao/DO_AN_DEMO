namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Assignment from Microsoft Graph Education API.
/// Maps to educationAssignment resource.
/// </summary>
public class Assignment
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    
    /// <summary>
    /// Assignment instructions/description (HTML content từ Graph API).
    /// </summary>
    public string? Instructions { get; set; }
    
    /// <summary>
    /// Due date/time của assignment.
    /// </summary>
    public DateTime? DueDateTime { get; set; }
    
    /// <summary>
    /// Status của assignment (draft, published, assigned, etc.).
    /// </summary>
    public string? Status { get; set; }
    
    /// <summary>
    /// Tên class chứa assignment này.
    /// </summary>
    public string? ClassName { get; set; }
    
    /// <summary>
    /// ID của class chứa assignment.
    /// </summary>
    public string? ClassId { get; set; }
    
    /// <summary>
    /// Điểm tối đa của assignment (nếu có).
    /// </summary>
    public int? MaxPoints { get; set; }
}
