# AI Assistant and Real-Time

## AI Assistant Definition

An "AI Assistant" (formerly Agent) in this project is:

- A server-side component that processes user requests
- Executes logic in Application Core and Infrastructure
- Returns results to the user in real-time

### AI Assistant Responsibilities

- Receive user input (text, commands, queries)
- Process requests using Application Core logic
- Call Microsoft Graph API when needed
- Return results via SignalR

### What AI Assistant Is NOT

- NOT an autonomous system
- NOT a machine learning model (in v1)
- NOT running in a separate process
- NOT asynchronous in the background (it responds immediately)

AI Assistant logic is intentionally unspecified in v1.

## Real-Time Definition

"Real-time" means:

- User sees results as they are generated
- No page refresh required
- Updates pushed from server to client

### What Real-Time Is

- Immediate feedback during **AI Assistant** execution
- Progress updates during long operations
- Result streaming to UI

### What Real-Time Is NOT

- NOT sub-millisecond latency
- NOT distributed pub/sub messaging
- NOT multi-user collaboration (in v1)

## SignalR Usage

### Rules

MUST:

- Use SignalR Hubs for **AI Assistant** communication
- Keep Hub methods simple (delegate to Application Core)
- Use strongly-typed Hub clients

MUST NOT:

- Put business logic in Hub methods
- Use SignalR for anything other than **AI Assistant** communication
- Create multiple Hubs (one Hub is sufficient for v1)

### Expected Flow

1. User triggers **AI Assistant** action from UI
2. UI calls SignalR Hub method
3. Hub method calls Application Core service
4. Service executes logic, calls Infrastructure if needed
5. Results sent back to client via SignalR
6. UI updates in real-time

## Execution Model

- All **AI Assistant** logic runs in-process (same as Blazor Server)
- Synchronous or async methods are both acceptable
- Long-running operations SHOULD report progress via SignalR

## Voice Realtime (Azure OpenAI)

Voice-to-voice real-time conversation with Azure OpenAI Realtime API.

### Architecture

```
Browser (JS Interop)          Server (C#)              Azure
   getUserMedia() ──────► RealtimeVoiceService ──► OpenAI Realtime
   AudioContext   ◄────── (WebSocket client)    ◄── (WSS)
```

### Key Components

| File | Purpose |
|------|---------|
| `IRealtimeVoiceService` | Interface in ApplicationCore |
| `RealtimeVoiceService` | WebSocket client in Infrastructure |
| `voiceRealtime.js` | Browser audio capture/playback |
| `VoiceMode.razor.cs` | JS Interop bridge |

### Configuration

Config in `appsettings.json`:
```json
"AzureOpenAIRealtime": {
  "Endpoint": "wss://...",
  "DeploymentName": "gpt-realtime-mini",
  "ApiKey": "<key>",
  "ApiVersion": "2024-10-01-preview"
}
```

> **TODO**: Move ApiKey to Azure Key Vault for production.

### Current Approach: JS Interop

- Simple prototype approach
- Browser audio via Web Audio API
- C# receives/sends audio chunks

### Future: SignalR Hub

If latency issues occur with JS Interop, migrate to SignalR Hub for:
- Persistent WebSocket from browser to server
- Better streaming performance
- More control over connection lifecycle

### Function Calling Tools

Voice service supports **3 function calling tools**:
1. `get_education_data` - Fetch all student data (classes, assignments, grades)
2. `get_advice` - Get personalized advice from GPT-5-mini (returns formatted markdown)
3. `switch_student` - Change active student context

See [Voice Tools](10-voice-tools.md) for full details.

Key features:
- **Context-aware**: Auto-sets current student, remembers context for follow-up
- **Markdown**: `get_advice` returns markdown-formatted response directly
- **UI sync**: `switch_student` fires events to sync sidebar

### Voice Configuration

Default voice: **alloy**

Supported voices:
```
alloy, ash, ballad, coral, echo, sage, shimmer, verse
```

Configured in `RealtimeVoiceService.SendSessionConfigAsync()`.

### Session History Persistence

Voice transcript history is persisted using **Device Storage (SessionStorage)** to maintain context across navigation.

- **Scope**: Browser Session (lost when tab is closed)
- **Mechanism**:
  - `voiceRealtime.js` saves history to `sessionStorage` after every message.
  - `VoiceMode.razor` loads history upon initialization (`OnAfterRenderAsync`).
- **Data Saved**: Text transcript, sender (User/AI), timestamps.
- **Privacy**: Data resides only on the client device and transient server memory; no permanent database storage for voice transcripts in v1.

### Microphone Audio Control

Microphone mute/unmute is handled at the **Web Audio API track level** to ensure privacy.

- **Mechanism**: `voiceRealtime.js` toggles `mediaStream.getAudioTracks()[0].enabled`.
- **Behavior**:
  - **Muted**: Browser sends digital silence (no audio data) to the audio processor. Azure receives silence (VAD inactive).
  - **User Feedback**: UI button turns red with explicit "Unmute" label.
  - **State**: Synced between JS (track state) and C# (UI state).
