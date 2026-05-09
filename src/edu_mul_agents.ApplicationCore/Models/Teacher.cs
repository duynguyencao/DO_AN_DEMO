namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Teacher/Instructor từ Microsoft Graph Education API.
/// Maps to educationUser với primaryRole = "teacher".
/// Dùng để hiển thị giáo viên phụ trách lớp học.
/// </summary>
public class Teacher
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    
    /// <summary>
    /// Email liên hệ của giáo viên.
    /// </summary>
    public string? Email { get; set; }
    
    /// <summary>
    /// Số điện thoại di động (nếu có).
    /// </summary>
    public string? MobilePhone { get; set; }
}
