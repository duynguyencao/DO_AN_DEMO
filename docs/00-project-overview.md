# Project Overview

## What This Is

A demo-first, tenant-based enterprise application that:

- Authenticates users via Microsoft Entra ID
- Displays data from Microsoft Graph API
- Provides an interactive **AI Assistant** for user queries
- Delivers real-time results via SignalR

## Target Users

Parents who:

- Belong to a specific tenant (organization)
- Have Microsoft Entra ID credentials (member or guest)
- Need to access tenant-specific data

## Core User Flow

1. User logs in with Microsoft Entra ID
2. User views dashboard with data from Microsoft Graph API
3. User interacts with **AI Assistant** (asks questions, requests actions)
4. **AI Assistant** processes request and returns real-time results via SignalR

## What This Is NOT

- NOT a production-ready system
- NOT optimized for scale
- NOT feature-complete
- NOT multi-region or highly available

## Version

This is **v1** – a working prototype to validate architecture and flow.
