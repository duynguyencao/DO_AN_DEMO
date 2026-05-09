using Microsoft.AspNetCore.Authorization;

namespace edu_mul_agents.Web.Authorization;

/// <summary>
/// Authorization requirement cho Parent-only access.
/// Kết hợp với ParentAuthorizationHandler để enforce policy.
/// </summary>
public class ParentRequirement : IAuthorizationRequirement
{
    // Marker class - không cần properties vì logic nằm trong Handler
}
