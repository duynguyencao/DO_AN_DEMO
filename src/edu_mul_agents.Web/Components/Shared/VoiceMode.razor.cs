using edu_mul_agents.ApplicationCore.Interfaces;
using Markdig;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace edu_mul_agents.Web.Components.Shared;

/// <summary>
/// Code-behind for VoiceMode.razor component.
/// Manages real-time voice communication between browser and Azure OpenAI.
/// 
/// Data flow:
/// 1. User clicks Voice Mode → StartVoiceSession() → Connect to Azure
/// 2. JS captures audio → ReceiveAudioChunk() → Forward to Azure
/// 3. Azure responds → OnAudioReceived → Play in browser via JS
/// 4. User clicks End Call → EndVoiceSession() → Disconnect
/// 
/// UX Features:
/// - Message history with auto-scroll (ChatGPT-style)
/// - Streaming text with blinking cursor
/// - Markdown rendering for AI responses
/// 
/// Future: Migrate from JS Interop to SignalR Hub if latency issues occur.
/// </summary>
public partial class VoiceMode : IAsyncDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = null!;
    [Inject] private IRealtimeVoiceService VoiceService { get; set; } = null!;
    [Inject] private ICurrentUserService CurrentUserService { get; set; } = null!;

    /// <summary>
    /// Event callback to notify parent when call ends.
    /// </summary>
    [Parameter] public EventCallback OnEndCall { get; set; }

    /// <summary>
    /// Notifies parent when switch_student tool changes active student.
    /// Parent should refresh UI (e.g., sidebar "Selected" badge).
    /// </summary>
    [Parameter] public EventCallback<(string Id, string Name)> OnStudentChanged { get; set; }

    // Connection state - used for UI feedback
    // _isConnecting: true during connection attempt (shows spinner on button)
    // _isConnected: true when successfully connected to Azure
    private bool _isConnected;
    private bool _isConnecting;
    private bool _isMuted;
    private string _statusText = "Sẵn sàng bắt đầu"; // Initial state before user clicks Start
    private DotNetObjectReference<VoiceMode>? _dotNetRef;
    
    // Message history - stores conversation turns (ChatGPT-style UX)
    private List<ChatMessage> _messageHistory = new();
    private const int MaxHistoryCount = 50;
    
    // Streaming state - shows text progressively as AI speaks
    private System.Text.StringBuilder _streamingText = new();
    private bool _isStreaming = false;
    
    // Element reference for auto-scroll
    private ElementReference _transcriptContainer;

    // Markdown pipeline for rendering AI responses
    private static readonly MarkdownPipeline _markdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    /// <summary>
    /// Represents a single message in conversation history.
    /// Id is used to replace placeholder messages with formatted content.
    /// IsPending indicates this is a placeholder waiting for formatted content.
    /// </summary>
    private record ChatMessage(Guid Id, string Text, bool IsUser, bool IsPending, DateTime Time);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // Load previous session history (Part 15: Voice Mode Session History)
            // Session is NOT auto-started - user must click "Start Voice Mode" button
            // See: histories/2026-01-12-journey.md - VoiceMode Manual Start
            await LoadHistoryFromSessionAsync();
        }
    }

    /// <summary>
    /// Initializes voice session: connects to Azure and starts audio capture.
    /// Sets parent context before connecting so tools can identify current user.
    /// Status flow: Ready to start → Connecting... → Listening...
    /// </summary>
    private async Task StartVoiceSession()
    {
        // Prevent double-click while connecting
        if (_isConnecting || _isConnected) return;
        
        try
        {
            // Update UI immediately to show connection in progress
            _isConnecting = true;
            _statusText = "Đang kết nối...";
            StateHasChanged();
            
            // Subscribe to service events
            VoiceService.OnAudioReceived += HandleAudioReceived;
            VoiceService.OnTranscriptReceived += HandleTranscriptReceived;
            VoiceService.OnError += HandleError;
            VoiceService.OnStudentSwitched += HandleStudentSwitched;
            VoiceService.OnPlaybackInterrupted += HandlePlaybackInterrupted;
            VoiceService.OnAdviceStreaming += HandleAdviceStreaming;
            VoiceService.OnAiResponsePending += HandleAiResponsePending;
            VoiceService.OnFormattedTranscriptReceived += HandleFormattedTranscript;

            // Lấy current user (parent) và set context cho voice tools
            // SetContextAsync sẽ tự động fetch students và set default student
            var currentUser = await CurrentUserService.GetCurrentUserProfileAsync();
            await VoiceService.SetContextAsync(currentUser.Id, currentUser.DisplayName);

            // Connect to Azure Realtime API
            await VoiceService.ConnectAsync();
            
            // Connection successful - update state
            _isConnected = true;
            _isConnecting = false;
            _statusText = "Đang lắng nghe...";
            await InvokeAsync(StateHasChanged);

            // Create reference for JS callbacks and start audio capture
            _dotNetRef = DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("voiceRealtime.start", _dotNetRef);
        }
        catch (Exception ex)
        {
            // Connection failed - reset state
            _isConnecting = false;
            _isConnected = false;
            _statusText = $"Kết nối thất bại";
            await InvokeAsync(StateHasChanged);
        }
    }

    /// <summary>
    /// Ends voice session: stops audio capture and disconnects from Azure.
    /// </summary>
    private async Task EndVoiceSession()
    {
        try
        {
            // Stop browser audio capture
            await JS.InvokeVoidAsync("voiceRealtime.stop");
        }
        catch { /* JS may fail if component already disposed */ }

        // Unsubscribe from events
        VoiceService.OnAudioReceived -= HandleAudioReceived;
        VoiceService.OnTranscriptReceived -= HandleTranscriptReceived;
        VoiceService.OnError -= HandleError;
        VoiceService.OnStudentSwitched -= HandleStudentSwitched;
        VoiceService.OnPlaybackInterrupted -= HandlePlaybackInterrupted;
        VoiceService.OnAdviceStreaming -= HandleAdviceStreaming;
        VoiceService.OnAiResponsePending -= HandleAiResponsePending;
        VoiceService.OnFormattedTranscriptReceived -= HandleFormattedTranscript;

        // Disconnect from Azure
        await VoiceService.DisconnectAsync();
        
        // Reset all UI state for fresh start
        _isConnected = false;
        _isConnecting = false;
        _isMuted = false;
        _statusText = "Sẵn sàng bắt đầu";

        // Notify parent (currently unused - VoiceMode stays visible)
        await OnEndCall.InvokeAsync();
    }

    /// <summary>
    /// Toggles microphone mute state.
    /// Updates UI and calls JS to enable/disable audio tracks.
    /// </summary>
    private async Task ToggleMuteAsync()
    {
        if (!_isConnected) return;
        
        _isMuted = !_isMuted;
        
        try 
        {
            await JS.InvokeVoidAsync("voiceRealtime.muteMicrophone", _isMuted);
        }
        catch { /* JS call might fail if disposed, but state is updated */ }
        
        StateHasChanged();
    }

    /// <summary>
    /// Called from JavaScript when audio chunk is captured from microphone.
    /// Forwards to Azure for processing.
    /// </summary>
    [JSInvokable]
    public async Task ReceiveAudioChunk(string base64Audio)
    {
        if (!_isConnected || string.IsNullOrEmpty(base64Audio)) return;

        var audioBytes = Convert.FromBase64String(base64Audio);
        await VoiceService.SendAudioAsync(audioBytes);
    }

    /// <summary>
    /// Handles audio response from Azure (AI speaking).
    /// Sends to browser for playback.
    /// </summary>
    private async void HandleAudioReceived(byte[] audioData)
    {
        try
        {
            var base64 = Convert.ToBase64String(audioData);
            await JS.InvokeVoidAsync("voiceRealtime.playAudio", base64);
        }
        catch { /* Component may be disposed */ }
    }

    /// <summary>
    /// Handles final transcript from Azure (when response.done).
    /// Adds complete message to history.
    /// </summary>
    private async void HandleTranscriptReceived(string text, bool isUser)
    {
        await InvokeAsync(async () =>
        {
            // Add to message history
            AddMessageToHistory(text, isUser);
            
            _statusText = isUser ? "Đang xử lý..." : "Đang lắng nghe...";
            StateHasChanged();
            
            // Auto-scroll to bottom after render
            await ScrollToBottomAsync();
        });
    }

    /// <summary>
    /// Handles errors from voice service.
    /// </summary>
    private async void HandleError(string message)
    {
        _statusText = $"Lỗi: {message}";
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Handles switch_student tool success. Notifies parent to refresh UI.
    /// </summary>
    private async void HandleStudentSwitched(string studentId, string studentName)
    {
        await OnStudentChanged.InvokeAsync((studentId, studentName));
    }

    /// <summary>
    /// Handles AI interruption when user starts speaking.
    /// Clears browser audio queue to stop AI voice immediately.
    /// </summary>
    private async void HandlePlaybackInterrupted()
    {
        try
        {
            await InvokeAsync(async () =>
            {
                await JS.InvokeVoidAsync("voiceRealtime.clearPlayback");
            });
        }
        catch { /* Component may be disposed */ }
    }

    /// <summary>
    /// Handles streaming AI text from transcript deltas.
    /// Accumulates text progressively with blinking cursor.
    /// </summary>
    private async void HandleAdviceStreaming(string delta, bool isComplete)
    {
        await InvokeAsync(async () =>
        {
            if (isComplete)
            {
                // Streaming finished - placeholder will be created by OnAiResponsePending
                _isStreaming = false;
                _streamingText.Clear();
                // Don't set _isFormatting here - placeholder message handles that
            }
            else if (!string.IsNullOrEmpty(delta))
            {
                // Append streaming delta
                _streamingText.Append(delta);
                _isStreaming = true;
                _statusText = "AI đang nói...";
            }
            StateHasChanged();
            
            // Auto-scroll while streaming
            await ScrollToBottomAsync();
        });
    }

    /// <summary>
    /// Handles AI response pending event - creates placeholder at correct position.
    /// This fires IMMEDIATELY when AI finishes speaking, before formatting starts.
    /// </summary>
    private async void HandleAiResponsePending(Guid messageId)
    {
        await InvokeAsync(async () =>
        {
            // Add placeholder message to history at current position
            // IsPending=true shows loading indicator in UI
            _messageHistory.Add(new ChatMessage(messageId, "", false, true, DateTime.Now));
                _statusText = "Đang định dạng...";
            StateHasChanged();
            await ScrollToBottomAsync();
            
            // Persist placeholder (Part 15)
            await SaveHistoryToSessionAsync();
        });
    }

    /// <summary>
    /// Handles formatted transcript - replaces placeholder with formatted content.
    /// </summary>
    private async void HandleFormattedTranscript(Guid messageId, string markdownText)
    {
        await InvokeAsync(async () =>
        {
            // Find placeholder by ID and replace with formatted content
            var index = _messageHistory.FindIndex(m => m.Id == messageId);
            if (index >= 0)
            {
                _messageHistory[index] = new ChatMessage(messageId, markdownText, false, false, DateTime.Now);
            }
            
            // Check if any remaining placeholders
            var hasMorePending = _messageHistory.Any(m => m.IsPending);
            if (!hasMorePending)
            {
                _statusText = "Đang lắng nghe...";
            }
            
            StateHasChanged();
            await ScrollToBottomAsync();
            
            // Persist updated history (Part 15)
            await SaveHistoryToSessionAsync();
        });
    }

    /// <summary>
    /// Adds a message to conversation history with limit enforcement.
    /// Used for user messages and simple AI messages (no formatting needed).
    /// </summary>
    private async void AddMessageToHistory(string text, bool isUser)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        
        // User messages don't need ID tracking, IsPending always false
        _messageHistory.Add(new ChatMessage(Guid.NewGuid(), text.Trim(), isUser, false, DateTime.Now));
        
        // Keep history manageable
        while (_messageHistory.Count > MaxHistoryCount)
        {
            _messageHistory.RemoveAt(0);
        }
        
        // Persist to sessionStorage (Part 15)
        await SaveHistoryToSessionAsync();
    }

    /// <summary>
    /// Scrolls transcript container to bottom for new messages.
    /// </summary>
    private async Task ScrollToBottomAsync()
    {
        try
        {
            await JS.InvokeVoidAsync("voiceRealtime.scrollToBottom", _transcriptContainer);
        }
        catch { /* Ignore scroll errors */ }
    }

    // =====================================================
    // Session History Persistence (Part 15)
    // Uses sessionStorage via JS interop - lost when tab closes
    // =====================================================

    /// <summary>
    /// Loads message history from sessionStorage on component init.
    /// Restores previous voice session state when re-entering voice mode.
    /// </summary>
    private async Task LoadHistoryFromSessionAsync()
    {
        try
        {
            var saved = await JS.InvokeAsync<List<HistoryDto>?>("voiceRealtime.loadHistory");
            if (saved != null && saved.Count > 0)
            {
                // Convert DTOs to ChatMessage records
                _messageHistory = saved
                    .Where(m => !m.IsPending) // Skip pending placeholders from previous session
                    .Select(m => new ChatMessage(
                        Guid.TryParse(m.Id, out var id) ? id : Guid.NewGuid(),
                        m.Text ?? "",
                        m.IsUser,
                        false, // Never restore as pending
                        DateTime.TryParse(m.Time, out var time) ? time : DateTime.Now))
                    .ToList();
                StateHasChanged();
            }
        }
        catch { /* sessionStorage may be unavailable */ }
    }

    /// <summary>
    /// Saves current message history to sessionStorage.
    /// Called after each message update to persist state.
    /// </summary>
    private async Task SaveHistoryToSessionAsync()
    {
        try
        {
            // Convert to simple DTOs for JSON serialization
            var dtos = _messageHistory.Select(m => new HistoryDto
            {
                Id = m.Id.ToString(),
                Text = m.Text,
                IsUser = m.IsUser,
                IsPending = m.IsPending,
                Time = m.Time.ToString("o")
            }).ToList();
            await JS.InvokeVoidAsync("voiceRealtime.saveHistory", dtos);
        }
        catch { /* sessionStorage may be unavailable */ }
    }

    /// <summary>
    /// DTO for JSON serialization to sessionStorage.
    /// Matches JS object structure in voiceRealtime.js.
    /// </summary>
    private class HistoryDto
    {
        public string Id { get; set; } = "";
        public string Text { get; set; } = "";
        public bool IsUser { get; set; }
        public bool IsPending { get; set; }
        public string Time { get; set; } = "";
    }

    /// <summary>
    /// Renders markdown text as HTML for AI messages.
    /// </summary>
    private MarkupString RenderMarkdown(string text)
    {
        if (string.IsNullOrEmpty(text)) return new MarkupString("");
        
        var html = Markdown.ToHtml(text, _markdownPipeline);
        return new MarkupString(html);
    }

    public async ValueTask DisposeAsync()
    {
        if (_isConnected)
        {
            try
            {
                await JS.InvokeVoidAsync("voiceRealtime.stop");
                await VoiceService.DisconnectAsync();
            }
            catch { /* Cleanup errors ignored */ }
        }

        _dotNetRef?.Dispose();
    }
}
