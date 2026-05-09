# Architecture

## Overview: Clean Architecture
The project follows a 3-layer Clean Architecture to ensure independence and testability.

| Layer | Responsibility | Technology |
|-------|----------------|------------|
| **Web** | UI, SignalR Hubs, Auth Flow | Blazor Server |
| **Application Core** | Business logic, Interfaces, Models | Plain .NET (No dependencies) |
| **Infrastructure** | API Clients, External Integrations | Microsoft Graph SDK |

## Dependency Rules
- **Web** → Application Core & Infrastructure
- **Infrastructure** → Application Core
- **Application Core**: MUST NOT have any dependencies.

## Key Principles
1. **In-Process Everything**: AI Assistant logic and SignalR hubs run in the same process as the Web UI for v1.
2. **Interface Driven**: Infrastructure implements interfaces defined in the Application Core.
3. **Mock-ready**: Designed to use JSON files for data/auth until a real database is introduced.
