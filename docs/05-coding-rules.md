# Coding Rules

## General Principles

- Prefer clarity over cleverness
- Follow dependency rules (see 01-architecture.md)
- Use async/await for I/O operations
- Handle errors explicitly
- Use dependency injection

## Web Layer Rules

MUST:
- Keep Blazor components focused on UI
- Inject services via constructor
- Use `@inject` directive for component dependencies
- Handle loading and error states in UI

MUST NOT:
- Put business logic in components
- Call external APIs directly from components
- Store business state in component fields
- Access HttpContext directly in components (use services)

SignalR Hub Rules:

MUST:
- Keep Hub methods thin (delegate immediately)
- Return results via Hub method response or callbacks
- Use CancellationToken for long operations

## Application Core Rules

MUST:
- Define all service interfaces here
- Implement business rules here
- Remain independent of Infrastructure implementation
- Use domain models only (no DTOs)
- Depend only on interfaces, never implementations

MUST NOT:
- Reference Infrastructure project
- Reference Web project
- Contain anything specific to Microsoft Graph, SignalR, etc.
- Use concrete implementation types
- Call HTTP, SDKs, or external APIs directly

## Infrastructure Rules

MUST:
- Implement interfaces defined in Application Core
- Handle external API errors
- Use Microsoft.Graph SDK for Graph API calls
- Register services in DI container

- DTOs (Data Transfer Objects) are used for external API serialization only.
- DTOs MUST NOT exist in Application Core or Web.

MUST NOT:
- Define business logic
- Reference Web project
- Create interfaces (they belong in Application Core)
- Add database access (EF Core, DbContext, repositories)

## Async and Error Handling

MUST:
- Use async/await for all I/O operations
- Catch and log exceptions at service boundaries
- Return meaningful error messages to UI
- Use try-catch in Infrastructure when calling external APIs

SHOULD:
- Use Result pattern or exceptions (choose one, be consistent)
- Log errors with enough context for debugging

## Dependency Injection

MUST:
- Register all services in Program.cs
- Use constructor injection
- Use appropriate service lifetime (Scoped for Blazor Server services)

MUST NOT:
- Use Service Locator pattern
- Create dependencies with `new` (except DTOs and models)

## Naming Conventions

- Use PascalCase for classes, methods, properties
- Use camelCase for local variables, parameters
- Prefix interfaces with `I`
- Suffix services with `Service` (e.g., `IAssistantService`)

## Comments

- Use XML comments for public APIs
- Use inline comments only when logic is non-obvious
- Do not comment obvious code
