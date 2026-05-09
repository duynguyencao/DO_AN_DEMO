# Authentication and Identity

## Identity Provider

**Microsoft Entra ID** (formerly Azure AD).
- **Library**: `Microsoft.Identity.Web`.
- **Primary ID**: `oid` (Object ID) claim.
- **Tenant ID**: `tid` claim.

## Authorization (Parent-Only)

Current implementation uses **MockData** JSON files to authorize specific Parents.
- **Rules**: User must exist in `MockData/parents.json`.
- **Policy**: `ParentOnly` enforced on all Razor components via `Program.cs`.
- **Access Denied**: Redirects to `/access-denied`.

## Microsoft Graph & Education API

The app integrates with two types of Graph API endpoints:

| Feature | Endpoint | Permission Type | Scopes |
|---------|----------|-----------------|--------|
| User Profile | `/me` | **Delegated** | `User.Read` |
| Student Data | `/education` | **Application** | `User.Read.All`, `EduRoster.Read.All`, `EduAssignments.Read.All` |

### Why Application Permissions?
Parent users are **guest accounts** and are not members of student's classes. Application permissions (Client Credentials flow) allow the app to bridge this gap.

## Implementation Reference

| Layer | Key Files |
|-------|-----------|
| **Web** | `Program.cs`, `Authorization/`, `LoginDisplay.razor`, `RedirectToLogin.razor` |
| **Infrastructure** | `CurrentUserService.cs`, `StudentService.cs`, `EducationGraphClientFactory.cs`, `ParentAuthorizationService.cs` |
| **ApplicationCore**| `IParentAuthorizationService.cs`, `IStudentService.cs`, `MockData/MockDataProvider.cs`, `MockData/*.json` |

> [!NOTE]
> MockData is temporary for v1 and will be replaced by a database in future versions.

