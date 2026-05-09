# Infrastructure Layer (External Integrations)

This project handles all external system integrations and implements interfaces defined in Application Core.

## External Systems Handled Here

- Microsoft Graph API client and authentication
- External service integrations
- External API client implementations

## DTO Usage Rule

DTOs (Data Transfer Objects) may be used in Infrastructure only:

- For external API serialization/deserialization only
- MUST NOT exist in Application Core or Web projects

## What This Layer MUST NOT Do

- Define business logic
- Reference Web project
- Create interfaces (they belong in Application Core)
- Add database access (EF Core, DbContext, repositories)
