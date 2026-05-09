using Azure.Core;
using Azure.Identity;
using Microsoft.Graph;

namespace edu_mul_agents.Infrastructure.Services;

/// <summary>
/// Factory để tạo GraphServiceClient với Client Credentials flow (Application permissions).
/// Cần thiết khi Parent muốn xem Education data của Student 
/// vì Parent không phải member của class.
/// </summary>
public class EducationGraphClientFactory
{
    private readonly string _tenantId;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly ClientSecretCredential _credential;
    private readonly string[] _scopes = new[] { "https://graph.microsoft.com/.default" };
    
    private GraphServiceClient? _cachedClient;
    private AccessToken? _cachedToken;

    public EducationGraphClientFactory(string tenantId, string clientId, string clientSecret)
    {
        _tenantId = tenantId;
        _clientId = clientId;
        _clientSecret = clientSecret;
        _credential = new ClientSecretCredential(tenantId, clientId, clientSecret);
    }

    /// <summary>
    /// Get cached access token, refresh only when expired or about to expire (5 min buffer).
    /// </summary>
    private async Task<string> GetAccessTokenAsync()
    {
        // Check if we have a valid cached token (with 5 minute buffer)
        if (_cachedToken.HasValue && _cachedToken.Value.ExpiresOn > DateTimeOffset.UtcNow.AddMinutes(5))
        {
            return _cachedToken.Value.Token;
        }

        // Get new token
        _cachedToken = await _credential.GetTokenAsync(new TokenRequestContext(_scopes));
        
        return _cachedToken.Value.Token;
    }

    /// <summary>
    /// Tạo hoặc lấy cached GraphServiceClient với Client Credentials.
    /// </summary>
    public GraphServiceClient GetClient()
    {
        if (_cachedClient != null)
        {
            return _cachedClient;
        }

        // Tạo GraphServiceClient với SDK v4 pattern
        _cachedClient = new GraphServiceClient(
            new DelegateAuthenticationProvider(async (request) =>
            {
                var token = await GetAccessTokenAsync();
                request.Headers.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }));
        
        return _cachedClient;
    }
}
