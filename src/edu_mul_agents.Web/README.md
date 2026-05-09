# Web Layer (Blazor Server)

This project handles the user interface and client-server communication using Blazor Server and SignalR.

## Responsibilities

- Render UI components
- Handle user input and interactions
- Display real-time updates from the server
- Manage authentication flow
- Coordinate with SignalR Hubs for real-time communication

## What This Layer MUST NOT Do

- Put business logic in components
- Call external APIs directly from components
- Store business state in component fields
- Access HttpContext directly in components (use services)

See `/docs/05-coding-rules.md` for complete Web layer coding rules and SignalR Hub guidelines.
