# Glossary

## AI Assistant (formerly Agent)

A server-side component that:

- Receives user input
- Processes requests using business logic
- Calls external APIs when needed
- Returns results in real-time via SignalR

The AI Assistant is NOT autonomous and does NOT run in a separate process.

## Real-Time

Immediate, server-pushed updates to the UI without requiring page refresh.

In this project:

- Implemented via SignalR
- Used for Agent responses
- NOT sub-millisecond latency
- NOT distributed messaging

## Tenant

An organization in Microsoft Entra ID.

In this project:

- Represents a single organization (school, company, etc.)
- Contains users (members and guests)
- v1 assumes single-tenant usage

## Guest User

A user from an external Entra ID tenant who has been invited to access the application.

Characteristics:

- Authenticated via their home tenant
- Access controlled by host tenant admin
- Supported in v1

## Application Core

The .NET class library project containing:

- Business logic
- Domain models
- Service interfaces
- Application rules

MUST NOT depend on Infrastructure or Web projects.

## Infrastructure

The .NET class library project containing:

- Microsoft Graph API client
- External service integrations
- Implementations of Application Core interfaces

Depends on Application Core but NOT on Web.

## Blazor Server

Microsoft's server-side web framework where:

- UI logic runs on the server
- UI updates sent to browser via SignalR
- No separate API needed

Used as the UI framework for this project.

## SignalR

Microsoft's library for real-time web communication.

In this project:

- Runs in-process with Blazor Server
- Used for Agent communication
- Provides bidirectional client-server messaging

## Microsoft Entra ID

Microsoft's cloud-based identity and access management service (formerly Azure Active Directory).

In this project:

- ONLY authentication provider
- Manages users and guests
- Provides tokens for Microsoft Graph API

## Microsoft Graph API

Microsoft's REST API for accessing Microsoft 365 data.

In this project:

- Data source for tenant information
- Accessed via Microsoft.Graph SDK
- Uses Entra ID tokens for authentication

## Clean Architecture

Architecture pattern with clear layer separation and dependency rules:

- Business logic (Application Core) is independent
- Infrastructure depends on Application Core
- UI depends on both but neither depends on UI

Used as the architectural foundation for this project.
