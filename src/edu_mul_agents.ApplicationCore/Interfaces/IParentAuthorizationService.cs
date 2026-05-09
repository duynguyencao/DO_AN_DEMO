namespace edu_mul_agents.ApplicationCore.Interfaces;

/// <summary>
/// Service để kiểm tra user có phải là Parent được phép truy cập app hay không.
/// Dùng cho authorization flow với mock data.
/// </summary>
public interface IParentAuthorizationService
{
    /// <summary>
    /// Kiểm tra userId có trong danh sách Parent được authorize hay không.
    /// </summary>
    /// <param name="userId">User ID từ Microsoft Entra ID (Graph API user.Id)</param>
    /// <returns>True nếu user là Parent, False nếu không phải</returns>
    Task<bool> IsAuthorizedParentAsync(string userId);
}
