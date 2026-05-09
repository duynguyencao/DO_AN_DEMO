using Microsoft.Graph;
using edu_mul_agents.ApplicationCore.Interfaces;
using edu_mul_agents.ApplicationCore.Models;
using edu_mul_agents.ApplicationCore.MockData;

// Alias to avoid ambiguity with Microsoft.Graph.EducationClass
using EduClass = edu_mul_agents.ApplicationCore.Models.EducationClass;

namespace edu_mul_agents.Infrastructure.Services;

/// <summary>
/// Service để lấy thông tin Student và Assignments.
/// Sử dụng Application permissions (Client Credentials) cho Education API
/// vì Parent không phải member của class.
/// </summary>
public class StudentService : IStudentService
{
    private readonly EducationGraphClientFactory _educationClientFactory;

    public StudentService(EducationGraphClientFactory educationClientFactory)
    {
        _educationClientFactory = educationClientFactory;
    }

    /// <inheritdoc />
    public Task<List<string>> GetStudentIdsForParentAsync(string parentUserId)
    {
        var studentIds = MockDataProvider.GetStudentIdsForParent(parentUserId);
        return Task.FromResult(studentIds);
    }

    /// <inheritdoc />
    public async Task<StudentProfile?> GetStudentProfileAsync(string studentId)
    {
        var graphClient = _educationClientFactory.GetClient();
        
        try
        {
            
            // Dùng SDK v4 syntax: .Request().GetAsync()
            var user = await graphClient.Users[studentId]
                .Request()
                .Select("id,displayName,mail,userPrincipalName,mobilePhone")
                .GetAsync();

            if (user == null)
            {
                return null;
            }

            return new StudentProfile
            {
                Id = user.Id ?? string.Empty,
                DisplayName = user.DisplayName ?? "Unknown",
                Email = user.Mail ?? user.UserPrincipalName ?? string.Empty,
                MobilePhone = user.MobilePhone
            };
        }
        catch (ServiceException ex)
        {
            return new StudentProfile
            {
                Id = studentId,
                DisplayName = "Student (Error)",
                Email = string.Empty
            };
        }
    }

    /// <inheritdoc />
    public async Task<List<Assignment>> GetStudentAssignmentsAsync(string studentId)
    {
        var assignments = new List<Assignment>();
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            // SDK v4 syntax
            var classes = await graphClient.Education.Users[studentId].Classes
                .Request()
                .Select("id,displayName")
                .GetAsync();

            if (classes == null)
            {
                Console.WriteLine($"[StudentService] No classes returned (null)");
                return assignments;
            }

            foreach (var educationClass in classes.CurrentPage)
            {
                Console.WriteLine($"[StudentService] Fetching assignments for class: {educationClass.DisplayName} (ID: {educationClass.Id})");
                
                try
                {
                    var classAssignments = await graphClient.Education.Classes[educationClass.Id].Assignments
                        .Request()
                        .Select("id,displayName,instructions,dueDateTime,status")
                        .GetAsync();

                    if (classAssignments != null)
                    {
                        
                        foreach (var assignment in classAssignments.CurrentPage)
                        {
                            
                            assignments.Add(new Assignment
                            {
                                Id = assignment.Id ?? string.Empty,
                                DisplayName = assignment.DisplayName ?? "Untitled",
                                Instructions = assignment.Instructions?.Content,
                                DueDateTime = assignment.DueDateTime?.DateTime,
                                Status = assignment.Status?.ToString(),
                                ClassName = educationClass.DisplayName,
                                ClassId = educationClass.Id
                            });
                        }
                    }
                    else
                    {
                    }
                }
                catch (ServiceException ex)
                {
                    continue;
                }
            }
        }
        catch (ServiceException ex)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[StudentService] UNEXPECTED ERROR: {ex.GetType().Name} - {ex.Message}");
        }
        return assignments;
    }

    /// <inheritdoc />
    public async Task<List<StudentProfile>> GetStudentsForParentAsync(string parentUserId)
    {
        var students = new List<StudentProfile>();
        var studentIds = await GetStudentIdsForParentAsync(parentUserId);

        foreach (var studentId in studentIds)
        {
            var profile = await GetStudentProfileAsync(studentId);
            if (profile != null)
            {
                students.Add(profile);
            }
        }

        return students;
    }

    // =====================================================
    // Voice Tool Functions - Added for RealtimeVoiceService
    // =====================================================

    /// <inheritdoc />
    public async Task<List<EduClass>> GetStudentClassesAsync(string studentId)
    {
        var result = new List<EduClass>();
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            var classes = await graphClient.Education.Users[studentId].Classes
                .Request()
                .Select("id,displayName,description,classCode,mailNickname")
                .GetAsync();

            if (classes?.CurrentPage != null)
            {
                foreach (var c in classes.CurrentPage)
                {
                    result.Add(new EduClass
                    {
                        Id = c.Id ?? string.Empty,
                        DisplayName = c.DisplayName ?? "Unknown",
                        Description = c.Description,
                        ClassCode = c.ClassCode,
                        MailNickname = c.MailNickname
                    });
                }
            }
        }
        catch (ServiceException ex)
        {
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<EduClass?> GetClassDetailsAsync(string classId)
    {
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            var educationClass = await graphClient.Education.Classes[classId]
                .Request()
                .Select("id,displayName,description,classCode,mailNickname")
                .GetAsync();

            if (educationClass != null)
            {
                return new EduClass
                {
                    Id = educationClass.Id ?? string.Empty,
                    DisplayName = educationClass.DisplayName ?? "Unknown",
                    Description = educationClass.Description,
                    ClassCode = educationClass.ClassCode,
                    MailNickname = educationClass.MailNickname
                };
            }
        }
        catch (ServiceException ex)
        {
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<List<Assignment>> GetClassAssignmentsAsync(string classId, int limit = 10)
    {
        var result = new List<Assignment>();
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            // Lấy assignments, sort by dueDateTime desc, limit số lượng
            var assignments = await graphClient.Education.Classes[classId].Assignments
                .Request()
                .Select("id,displayName,instructions,dueDateTime,status")
                .OrderBy("dueDateTime desc")
                .Top(limit)
                .GetAsync();

            if (assignments?.CurrentPage != null)
            {
                // Lấy tên class để gắn vào assignment
                var classInfo = await GetClassDetailsAsync(classId);
                var className = classInfo?.DisplayName;

                foreach (var a in assignments.CurrentPage)
                {
                    result.Add(new Assignment
                    {
                        Id = a.Id ?? string.Empty,
                        DisplayName = a.DisplayName ?? "Untitled",
                        Instructions = a.Instructions?.Content,
                        DueDateTime = a.DueDateTime?.DateTime,
                        Status = a.Status?.ToString(),
                        ClassName = className,
                        ClassId = classId
                    });
                }
            }
        }
        catch (ServiceException ex)
        {
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<AssignmentGrade?> GetAssignmentGradeAsync(string classId, string assignmentId, string studentId)
    {
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            // Lấy submissions của assignment, filter by student, EXPAND outcomes để lấy điểm
            var submissions = await graphClient.Education.Classes[classId]
                .Assignments[assignmentId]
                .Submissions
                .Request()
                .Filter($"submittedBy/user/id eq '{studentId}'")
                .Expand("outcomes")  // CRITICAL: cần expand để lấy points
                .GetAsync();

            if (submissions?.CurrentPage != null && submissions.CurrentPage.Count > 0)
            {
                var submission = submissions.CurrentPage[0];
                
                // Parse points từ outcomes
                decimal? points = null;
                int? maxPoints = null;
                string? feedback = null;
                
                if (submission.Outcomes != null)
                {
                    foreach (var outcome in submission.Outcomes)
                    {
                        Console.WriteLine($"[GetAssignmentGradeAsync] Outcome type: {outcome.GetType().Name}");
                        
                        if (outcome is Microsoft.Graph.EducationPointsOutcome pointsOutcome)
                        {
                            points = (decimal?)pointsOutcome.Points?.Points;
                            // PublishedPoints là điểm đã công bố cho student
                            var publishedPoints = pointsOutcome.PublishedPoints?.Points;
                            
                            // Ưu tiên publishedPoints nếu có
                            if (publishedPoints.HasValue)
                            {
                                points = (decimal?)publishedPoints;
                            }
                        }
                        
                        if (outcome is Microsoft.Graph.EducationFeedbackOutcome feedbackOutcome)
                        {
                            var feedbackText = feedbackOutcome.PublishedFeedback?.Text?.Content 
                                            ?? feedbackOutcome.Feedback?.Text?.Content;
                                            
                            if (!string.IsNullOrEmpty(feedbackText))
                            {
                                feedback = feedbackText;
                            }
                        }
                    }
                }

                var grade = new AssignmentGrade
                {
                    SubmissionId = submission.Id ?? string.Empty,
                    AssignmentId = assignmentId,
                    Status = submission.Status?.ToString() ?? "unknown",
                    Points = points,
                    MaxPoints = maxPoints,
                    SubmittedDateTime = submission.SubmittedDateTime?.DateTime,
                    ReturnedDateTime = submission.ReturnedDateTime?.DateTime,
                    Feedback = feedback
                };
                return grade;
            }
        }
        catch (ServiceException ex)
        {
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<List<Teacher>> GetClassTeachersAsync(string classId)
    {
        var result = new List<Teacher>();
        var graphClient = _educationClientFactory.GetClient();

        try
        {
            
            // API: GET /education/classes/{id}/teachers
            var teachers = await graphClient.Education.Classes[classId].Teachers
                .Request()
                .Select("id,displayName,mail,mobilePhone")
                .GetAsync();

            if (teachers?.CurrentPage != null)
            {
                foreach (var t in teachers.CurrentPage)
                {
                    result.Add(new Teacher
                    {
                        Id = t.Id ?? string.Empty,
                        DisplayName = t.DisplayName ?? "Unknown",
                        Email = t.Mail,
                        MobilePhone = t.MobilePhone
                    });
                }
            }
        }
        catch (ServiceException ex)
        {
        }

        return result;
    }
}

