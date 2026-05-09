# edu_mul_agents

A demo-first, tenant-based enterprise application that authenticates users via Microsoft Entra ID, displays data from Microsoft Graph API, and provides an interactive **AI Assistant** for user queries with real-time results via SignalR.

## Technology Stack

- **.NET 8** (LTS)
- **Blazor Server** for UI with real-time updates
- **SignalR** for real-time communication
- **Microsoft Entra ID** for authentication
- **Microsoft Graph API** for tenant data access
- **Azure App Service** for hosting
- **Bootstrap** for responsive design

## Version

This is **v1** – a working prototype to validate architecture and flow.

## Documentation

All project rules, architecture decisions, and coding standards are documented in `/docs`. Consult these files for authoritative guidance before making changes.

### For Users

- **[Hướng dẫn sử dụng](docs/12-user-guide.md)**: Hướng dẫn chi tiết về cách sử dụng ứng dụng cho phụ huynh (tiếng Việt)

### For Developers

- **00-project-overview.md**: What this project is and isn't, target users, core flow
- **01-architecture.md**: Clean Architecture layers, responsibilities, and dependency rules
- **02-technology-decisions.md**: Chosen technologies and rationale for decisions
- **03-auth-and-identity.md**: Authentication and identity management approach
- **04-agent-and-realtime.md**: Agent implementation and real-time communication
- **05-coding-rules.md**: Coding standards and rules for each layer
- **06-folder-structure.md**: Project organization and folder conventions
- **07-non-goals-and-constraints.md**: What is intentionally not included in v1
- **08-deployment-guide.md**: Step-by-step deployment guide for Azure App Service
- **10-voice-tools.md**: Voice function calling tools and streaming implementation
- **11-education-graph-api.md**: Microsoft Graph Education API reference
