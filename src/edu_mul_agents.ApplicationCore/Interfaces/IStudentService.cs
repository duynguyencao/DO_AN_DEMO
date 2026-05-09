using edu_mul_agents.ApplicationCore.Models;

namespace edu_mul_agents.ApplicationCore.Interfaces;

/// <summary>
/// Service để lấy thông tin Student và Assignments.
/// Dùng cho Parent portal để xem students được mapping.
/// </summary>
public interface IStudentService
{
    /// <summary>
    /// Lấy danh sách Student IDs được mapping với Parent.
    /// Đọc từ MockData parent-student-mapping.json.
    /// </summary>
    /// <param name="parentUserId">Azure AD user ID của Parent</param>
    /// <returns>List student IDs, rỗng nếu không có mapping</returns>
    Task<List<string>> GetStudentIdsForParentAsync(string parentUserId);
    
    /// <summary>
    /// Lấy profile của student từ Microsoft Graph API.
    /// </summary>
    /// <param name="studentId">Azure AD user ID của Student</param>
    /// <returns>StudentProfile hoặc null nếu không tìm thấy</returns>
    Task<StudentProfile?> GetStudentProfileAsync(string studentId);
    
    /// <summary>
    /// Lấy danh sách assignments của student từ Education API.
    /// </summary>
    /// <param name="studentId">Azure AD user ID của Student</param>
    /// <returns>List assignments, rỗng nếu không có</returns>
    Task<List<Assignment>> GetStudentAssignmentsAsync(string studentId);
    
    /// <summary>
    /// Lấy tất cả student profiles cho một parent.
    /// Convenience method để load students khi parent login.
    /// </summary>
    /// <param name="parentUserId">Azure AD user ID của Parent</param>
    /// <returns>List StudentProfiles</returns>
    Task<List<StudentProfile>> GetStudentsForParentAsync(string parentUserId);
    
    // =====================================================
    // Voice Tool Functions - Added for RealtimeVoiceService
    // =====================================================
    
    /// <summary>
    /// Lấy danh sách lớp học của student.
    /// Used by voice tool: get_classes
    /// </summary>
    /// <param name="studentId">Azure AD user ID của Student</param>
    /// <returns>List EducationClass từ Graph Education API</returns>
    Task<List<EducationClass>> GetStudentClassesAsync(string studentId);
    
    /// <summary>
    /// Lấy thông tin chi tiết của một lớp.
    /// Used by voice tool: get_class_info
    /// </summary>
    /// <param name="classId">ID của lớp từ Education API</param>
    /// <returns>EducationClass hoặc null nếu không tìm thấy</returns>
    Task<EducationClass?> GetClassDetailsAsync(string classId);
    
    /// <summary>
    /// Lấy assignments của một lớp, sắp xếp theo deadline gần nhất.
    /// Used by voice tools: get_recent_assignments, get_latest_assignment
    /// </summary>
    /// <param name="classId">ID của lớp</param>
    /// <param name="limit">Số lượng tối đa (default 10)</param>
    /// <returns>List Assignment sorted by DueDateTime desc</returns>
    Task<List<Assignment>> GetClassAssignmentsAsync(string classId, int limit = 10);
    
    /// <summary>
    /// Lấy điểm của một assignment submission của student.
    /// Used by voice tool: get_assignment_grade
    /// </summary>
    /// <param name="classId">ID của lớp</param>
    /// <param name="assignmentId">ID của assignment</param>
    /// <param name="studentId">ID của student</param>
    /// <returns>AssignmentGrade hoặc null nếu chưa nộp</returns>
    Task<AssignmentGrade?> GetAssignmentGradeAsync(string classId, string assignmentId, string studentId);
    
    /// <summary>
    /// Lấy danh sách giáo viên của một lớp.
    /// API: GET /education/classes/{id}/teachers
    /// </summary>
    /// <param name="classId">ID của lớp từ Education API</param>
    /// <returns>List Teacher, rỗng nếu không có</returns>
    Task<List<Teacher>> GetClassTeachersAsync(string classId);
}

