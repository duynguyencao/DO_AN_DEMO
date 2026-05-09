# Source Code Structure

This solution follows Clean Architecture with three projects:

## Projects

- **edu_mul_agents.Web**: Blazor Server UI layer handling user interaction and real-time updates
- **edu_mul_agents.ApplicationCore**: Business logic and service interfaces
- **edu_mul_agents.Infrastructure**: External service integrations and API clients

## Dependencies

Dependencies are one-way only:

```
Web → Application Core
Web → Infrastructure
Infrastructure → Application Core
```

See `/docs/01-architecture.md` for complete dependency rules and rationale.
