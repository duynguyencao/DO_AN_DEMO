# Application Core (Business Logic)

This project contains the core business logic and defines the system's behavior independently of external implementations.

## What Belongs Here

- Business logic and rules
- Domain models
- Service interfaces
- Application-level abstractions

## What MUST NOT Belong Here

- Reference Infrastructure project
- Reference Web project
- Contain implementation details for external systems
- Call HTTP, SDKs, or external APIs directly
- Use concrete implementation types
- Contain DTOs (they belong in Infrastructure only)

## Dependency Rule

This layer depends only on interfaces, never implementations. All external dependencies are abstracted through interfaces defined here.
