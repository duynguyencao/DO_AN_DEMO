# Folder Structure

## Solution Level

```
/edu_mul_agents
├─ edu_mul_agents.sln
├─ /src
│  ├─ edu_mul_agents.Web
│  ├─ edu_mul_agents.ApplicationCore
│  └─ edu_mul_agents.Infrastructure
├─ /docs
└─ README.md
```

MUST NOT:
- Add projects outside /src
- Create /tests folder until explicitly needed
- Add solution folders other than "src"

## Project: edu_mul_agents.Web

```
/edu_mul_agents.Web
├─ /Components
│  ├─ /Pages
│  ├─ /Layout
│  └─ /Shared
├─ /Authorization (policies & handlers)
├─ /Hubs
├─ /wwwroot
│  └─ /js (JavaScript modules for browser APIs)
├─ Program.cs
└─ appsettings.json
```

### Rules

- Blazor components go in /Components
- Pages go in /Components/Pages
- Layouts go in /Components/Layout
- Authorization logic goes in /Authorization
- SignalR Hubs go in /Hubs
- Static files go in /wwwroot

MUST NOT:
- Create /Services folder (use Application Core)
- Create /Models folder for business models (use Application Core)
- Create /Data folder

## Project: edu_mul_agents.ApplicationCore

```
/edu_mul_agents.ApplicationCore
├─ /Interfaces
├─ /Models
├─ /Services (business logic)
├─ /MockData (JSON files & provider)
└─ /Exceptions
```

### Rules

- Service interfaces go in /Interfaces
- Domain models go in /Models
- Business logic implementations go in /Services
- **MockData JSON and its Provider go in /MockData**
- Custom exceptions go in /Exceptions

MUST NOT:
- Create /Infrastructure folder
- Create /Data folder
- Add anything specific to external systems

## Project: edu_mul_agents.Infrastructure

```
/edu_mul_agents.Infrastructure
├─ /Services (ALL service implementations)
│   ├─ CurrentUserService.cs
│   ├─ EducationGraphClientFactory.cs
│   ├─ ParentAuthorizationService.cs
│   ├─ RealtimeVoiceService.cs
│   └─ StudentService.cs
└─ README.md
```

### Rules

- ALL service implementations go in /Services (including Graph API clients)
- Implements interfaces defined in ApplicationCore/Interfaces

MUST NOT:
- Create /Repositories folder (not using database in v1)
- Create /Data folder
- Create separate folders unless there are 5+ files of same type

## Adding New Files

Before adding:
1. Check if an appropriate folder exists
2. If not, verify the need with architecture rules
3. Create folder only if it fits within layer responsibilities

MUST:
- Follow namespace conventions matching folder structure
- Use singular names for folders containing single-purpose items
- Use plural names for collections (Pages, Services, Models)

MUST NOT:
- Create nested folders more than 2 levels deep without justification
- Create folders for a single file
- Mix concerns in one folder
