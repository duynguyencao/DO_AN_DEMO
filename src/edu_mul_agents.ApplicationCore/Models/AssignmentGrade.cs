namespace edu_mul_agents.ApplicationCore.Models;

/// <summary>
/// Assignment submission grade from Microsoft Graph Education API.
/// Maps to educationSubmission resource.
/// Used by voice tool: get_assignment_grade
/// </summary>
public class AssignmentGrade
{
    public string SubmissionId { get; set; } = string.Empty;
    public string AssignmentId { get; set; } = string.Empty;
    
    /// <summary>
    /// Submission status: submitted, returned, working, etc.
    /// </summary>
    public string Status { get; set; } = string.Empty;
    
    /// <summary>
    /// Points awarded by teacher (null if not graded yet).
    /// </summary>
    public decimal? Points { get; set; }
    
    /// <summary>
    /// Maximum possible points for the assignment.
    /// </summary>
    public int? MaxPoints { get; set; }

    /// <summary>
    /// Teacher feedback text (if any).
    /// </summary>
    public string? Feedback { get; set; }
    
    public DateTime? SubmittedDateTime { get; set; }
    public DateTime? ReturnedDateTime { get; set; }
}
