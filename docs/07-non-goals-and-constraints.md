# Non-Goals and Constraints

## Out of Scope (v1)

- **Features**: Multi-tenancy, RBAC, Caching, DB, Offline support, Mobile UI, AI/ML integration.
- **Operations**: CI/CD, Automated testing, Monitoring, Infrastructure as Code, Disaster recovery.

## Technical Constraints

| Category | MUST Use | MUST NOT Use |
|----------|----------|--------------|
| **Stack**| Microsoft only, .NET 8, Blazor Server, SignalR | Third-party Auth, Non-Microsoft Cloud, Client-side frameworks (React/Vue) |
| **Data** | Entra ID, Microsoft Graph API | Message brokers, NoSQL/SQL Databases |
| **Hosting**| Azure App Service | Background workers (as separate services) |

## Design Philosophy

- **Validate Architecture**: v1 focuses on proving Blazor + SignalR + Entra ID + Graph API integration.
- **No Premature Optimization**: Focus on v1 delivery; defer performance and security hardening.
