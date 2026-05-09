namespace edu_mul_agents.ApplicationCore.Interfaces;

/// <summary>
/// Service interface for Azure OpenAI Realtime voice-to-voice communication.
/// Manages WebSocket connection to Azure and audio streaming.
/// 
/// Implementation notes:
/// - Uses WebSocket to connect to Azure OpenAI Realtime API
/// - Audio format: PCM16, 24kHz, mono
/// - Server VAD (Voice Activity Detection) handles speech segmentation
/// 
/// Future: Consider migrating to SignalR Hub if JS Interop has latency issues.
/// </summary>
public interface IRealtimeVoiceService
{
    /// <summary>
    /// Current connection state to Azure Realtime API.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Establishes WebSocket connection to Azure OpenAI Realtime API.
    /// Sends session configuration including tools and VAD settings.
    /// </summary>
    Task ConnectAsync();

    /// <summary>
    /// Sends audio chunk to Azure for processing.
    /// Audio should be PCM16 encoded, converted to Base64.
    /// </summary>
    /// <param name="audioData">Raw PCM16 audio bytes from browser</param>
    Task SendAudioAsync(byte[] audioData);

    /// <summary>
    /// Closes WebSocket connection gracefully.
    /// </summary>
    Task DisconnectAsync();

    /// <summary>
    /// Fired when Azure returns audio response (AI speaking).
    /// Byte array contains PCM16 audio to play in browser.
    /// </summary>
    event Action<byte[]>? OnAudioReceived;

    /// <summary>
    /// Fired when Azure returns transcription (user or AI text).
    /// Used to update "Live Transcript" in VoiceMode.razor.
    /// </summary>
    event Action<string, bool>? OnTranscriptReceived; // (text, isUser)

    /// <summary>
    /// Fired when an error occurs during communication.
    /// </summary>
    event Action<string>? OnError;

    /// <summary>
    /// Fired when switch_student tool executes successfully.
    /// Used to sync UI sidebar with new active student.
    /// See: 10-voice-tools.md for switch_student behavior.
    /// </summary>
    event Action<string, string>? OnStudentSwitched; // (studentId, studentName)

    /// <summary>
    /// Fired when Azure detects user speech (interruption).
    /// Browser should immediately stop AI audio playback.
    /// See: common-errors.md for interruption handling.
    /// </summary>
    event Action? OnPlaybackInterrupted;
    
    /// <summary>
    /// Fired during get_advice when streaming sentences from GPT-5-mini.
    /// UI can display text progressively as it arrives.
    /// See: 10-voice-tools.md for get_advice streaming behavior.
    /// </summary>
    /// <param name="sentence">Text sentence being streamed</param>
    /// <param name="isComplete">True when streaming is finished</param>
    event Action<string, bool>? OnAdviceStreaming;
    
    /// <summary>
    /// Fired when AI finishes speaking and formatting starts.
    /// UI should add placeholder message at this position to reserve correct order.
    /// </summary>
    /// <param name="messageId">Unique ID for this message (for later replacement)</param>
    event Action<Guid>? OnAiResponsePending;
    
    /// <summary>
    /// Fired when AI transcript has been formatted as markdown by GPT-5-mini.
    /// UI should replace placeholder message with formatted content.
    /// </summary>
    /// <param name="messageId">Same ID from OnAiResponsePending</param>
    /// <param name="markdownText">Formatted text</param>
    event Action<Guid, string>? OnFormattedTranscriptReceived; // (messageId, markdownText)
    
    /// <summary>
    /// Set context for voice session. Tự động fetch students và set default.
    /// Call before ConnectAsync() to let tools know which parent/student is using.
    /// </summary>
    /// <param name="parentId">Azure AD user ID của parent</param>
    /// <param name="parentDisplayName">Tên hiển thị của parent (for get_my_profile tool)</param>
    Task SetContextAsync(string parentId, string parentDisplayName);
}

