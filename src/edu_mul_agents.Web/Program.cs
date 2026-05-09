using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using edu_mul_agents.Web.Components;
using edu_mul_agents.Web.Authorization;
using edu_mul_agents.ApplicationCore.Interfaces;
using edu_mul_agents.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// Graph API scopes - User.Read cho profile, Education scopes cho student data
// Note: Education scopes cần admin consent hoặc user consent
var graphScopes = new[] { 
    "User.Read",           // Đọc profile người dùng hiện tại
    "User.Read.All",       // Đọc profile students (cần admin consent)
    "EduRoster.Read",      // Đọc education roster info
    "EduAssignments.Read"  // Đọc assignments của students
};

// Add Entra ID authentication with Graph API support
builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"))
    .EnableTokenAcquisitionToCallDownstreamApi(graphScopes)
    .AddMicrosoftGraph(builder.Configuration.GetSection("Graph"))
    .AddInMemoryTokenCaches();

// Configure cookie để redirect đến custom AccessDenied page
// Tránh redirect loop với Microsoft Identity UI default path
builder.Services.Configure<CookieAuthenticationOptions>(
    CookieAuthenticationDefaults.AuthenticationScheme,
    options =>
    {
        options.AccessDeniedPath = "/access-denied";
    });

// Register application services
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IParentAuthorizationService, ParentAuthorizationService>();

// Register EducationGraphClientFactory cho Application permissions
// Dùng Client Credentials flow để access Education API (classes, assignments)
// vì Parent không phải member của class, không thể dùng Delegated permissions
var azureAdConfig = builder.Configuration.GetSection("AzureAd");
builder.Services.AddSingleton(sp => new EducationGraphClientFactory(
    azureAdConfig["TenantId"]!,
    azureAdConfig["ClientId"]!,
    azureAdConfig["ClientSecret"]!
));

// Register StudentService với EducationGraphClientFactory
builder.Services.AddScoped<IStudentService, StudentService>();

// Register RealtimeVoiceService for Azure OpenAI Realtime voice-to-voice
// Scoped: each user session gets its own WebSocket connection
// TODO: Consider SignalR Hub for better streaming if latency issues occur
builder.Services.AddScoped<IRealtimeVoiceService, RealtimeVoiceService>();

// Register authorization handler cho Parent policy
builder.Services.AddScoped<IAuthorizationHandler, ParentAuthorizationHandler>();

// Add authorization với ParentOnly policy
// KHÔNG dùng FallbackPolicy vì sẽ apply cho cả Microsoft Identity controllers
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ParentOnly", policy =>
        policy.Requirements.Add(new ParentRequirement()));
});

// Add controllers for Microsoft Identity UI (login/logout endpoints)
builder.Services.AddControllersWithViews()
    .AddMicrosoftIdentityUI();

// Add Blazor Server services
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Add cascading authentication state for Blazor components
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// Authentication and Authorization middleware (order matters!)
app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// Map controllers cho Microsoft Identity UI - KHÔNG apply authorization
// để tránh redirect loop (login/logout/accessdenied cần accessible)
app.MapControllers();

// Map Razor components với ParentOnly policy
// Chỉ apply authorization cho app pages, không phải identity endpoints
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .RequireAuthorization("ParentOnly");

app.Run();

