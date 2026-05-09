# Technology Decisions

## Chosen Technologies (v1)

| Technology | Role | Rationale |
|------------|------|-----------|
| **.NET 8 (LTS)** | Core Framework | Stable, long-term support. |
| **Blazor Server** | UI Framework | Native SignalR, no separate API needed. |
| **SignalR (In-Process)** | Real-time | Built-in, no external broker required. |
| **Microsoft Entra ID** | Identity | Standard for enterprise, guest support. |
| **Microsoft Graph API**| Data Source | Access to tenant data via Entra ID context. |
| **Azure App Service** | Hosting | Managed platform, native .NET support. |
| **Bootstrap** | Styling | Responsive, no additional build tools. |

## Key Decisions

- **Data Packaging**: Copy `MockData/*.json` to output directory to support v1 without a database.
- **Constraints**: Use **Microsoft technologies only** for v1 to proof the architecture.

## Out of Scope (v1)

- **Blazor WebAssembly**: Unnecessary complexity (requires separate API).
- **Azure Functions / Queues**: Over-engineering; in-process tasks are sufficient.
- **Custom Auth**: Violates security best practices (use Entra ID).
