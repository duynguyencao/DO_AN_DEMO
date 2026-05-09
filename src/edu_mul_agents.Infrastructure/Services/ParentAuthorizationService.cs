using edu_mul_agents.ApplicationCore.Interfaces;
using edu_mul_agents.ApplicationCore.MockData;

namespace edu_mul_agents.Infrastructure.Services;

/// <summary>
/// Implementation của IParentAuthorizationService.
/// Kiểm tra userId có trong danh sách Parent từ mock data.
/// </summary>
public class ParentAuthorizationService : IParentAuthorizationService
{
    /// <inheritdoc/>
    public Task<bool> IsAuthorizedParentAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Task.FromResult(false);
        }

        var parentUserIds = MockDataProvider.GetParentUserIds();
        var isParent = parentUserIds.Contains(userId, StringComparer.OrdinalIgnoreCase);

        return Task.FromResult(isParent);
    }
}
