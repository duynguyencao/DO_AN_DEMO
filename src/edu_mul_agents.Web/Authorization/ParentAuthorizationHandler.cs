using Microsoft.AspNetCore.Authorization;
using edu_mul_agents.ApplicationCore.Interfaces;

namespace edu_mul_agents.Web.Authorization;

/// <summary>
/// Handler xử lý ParentRequirement.
/// Kiểm tra user đã authenticate có userId nằm trong danh sách Parent hay không.
/// </summary>
public class ParentAuthorizationHandler : AuthorizationHandler<ParentRequirement>
{
    private readonly IParentAuthorizationService _parentAuthService;

    public ParentAuthorizationHandler(IParentAuthorizationService parentAuthService)
    {
        _parentAuthService = parentAuthService;
    }

    /// <summary>
    /// Xử lý authorization request.
    /// Lấy userId từ claim "http://schemas.microsoft.com/identity/claims/objectidentifier" (oid)
    /// của Microsoft Entra ID và kiểm tra với danh sách Parent.
    /// </summary>
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ParentRequirement requirement)
    {
        // Lấy userId từ claim - Microsoft Entra ID dùng "oid" claim cho object ID
        var userId = context.User.FindFirst("http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value;

        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        var isParent = await _parentAuthService.IsAuthorizedParentAsync(userId);

        if (isParent)
        {
            context.Succeed(requirement);
        }
    }
}

