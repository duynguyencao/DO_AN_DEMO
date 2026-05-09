using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.AI.OpenAI;
using Azure.AI.OpenAI.Chat;
using OpenAI.Chat;
using edu_mul_agents.ApplicationCore.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace edu_mul_agents.Infrastructure.Services;

/// <summary>
/// Azure OpenAI Realtime voice service implementation.
/// Manages WebSocket connection for real-time voice-to-voice communication.
/// 
/// Adapted from POC: poc-edu-agents-dev-ngoc/gpt-realtime/Program.cs
/// 
/// Key features:
/// - Server VAD (Voice Activity Detection) - server detects speech boundaries
/// - Education function calling (get_students, get_classes, get_assignments, etc.)
/// - Audio format: PCM16, 24kHz, mono
/// 
/// TODO: Migrate to SignalR Hub if JS Interop has latency issues
/// </summary>
public class RealtimeVoiceService : IRealtimeVoiceService, IDisposable
{
    private readonly ILogger<RealtimeVoiceService> _logger;
    private readonly IStudentService _studentService;
    private readonly string _endpoint;
    private readonly string _deploymentName;
    private readonly string _apiKey;
    private readonly string _apiVersion;
    
    private ClientWebSocket? _webSocket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;
    
    // Context for voice tools - set khi user connect
    private string? _currentParentId;
    private string? _currentParentDisplayName;  // Tên parent cho get_my_profile tool
    private string? _currentStudentId;
    private string? _currentStudentDisplayName; // Tên student đang active
    // Map tên lớp -> ID để user có thể nói tên lớp thay vì ID
    private readonly Dictionary<string, string> _classNameToIdMap = new(StringComparer.OrdinalIgnoreCase);
    // Map tên assignment -> (classId, assignmentId)
    private readonly Dictionary<string, (string ClassId, string AssignmentId)> _assignmentNameToIdMap = new(StringComparer.OrdinalIgnoreCase);
    // Cache students để switch_student không cần fetch lại
    private List<ApplicationCore.Models.StudentProfile> _cachedStudents = new();
    
    // Track pending function calls while arguments stream in.
    // Key = call_id, Value = (func_name, accumulated_arguments)
    // See explanation: Azure sends item.created first (args empty), then delta events, then done.
    private readonly Dictionary<string, (string FuncName, StringBuilder Args)> _pendingFunctionCalls = new();
    
    // GPT-5-mini client for generating detailed educational advice
    private readonly ChatClient _adviceClient;

    public bool IsConnected => _webSocket?.State == WebSocketState.Open;

    // Events for UI updates
    public event Action<byte[]>? OnAudioReceived;
    public event Action<string, bool>? OnTranscriptReceived; // (text, isUser)
    public event Action<string>? OnError;
    /// <summary>
    /// Fired after switch_student tool succeeds. UI subscribes to sync sidebar.
    /// </summary>
    public event Action<string, string>? OnStudentSwitched; // (studentId, studentName)

    /// <summary>
    /// Fired when Azure detects user speech during AI response (input_audio_buffer.speech_started).
    /// Browser should clear audio queue and stop playback immediately.
    /// </summary>
    public event Action? OnPlaybackInterrupted;

    /// <summary>
    /// Fired during get_advice streaming. UI subscribes to show text progressively.
    /// </summary>
    public event Action<string, bool>? OnAdviceStreaming; // (sentence, isComplete)

    /// <summary>
    /// Fired when AI finishes speaking and formatting starts.
    /// UI should add placeholder message at this position.
    /// </summary>
    public event Action<Guid>? OnAiResponsePending;
    
    /// <summary>
    /// Fired when AI transcript has been formatted.
    /// UI should replace placeholder with formatted content.
    /// </summary>
    public event Action<Guid, string>? OnFormattedTranscriptReceived; // (messageId, markdownText)

    public RealtimeVoiceService(
        IConfiguration configuration, 
        ILogger<RealtimeVoiceService> logger,
        IStudentService studentService)
    {
        _logger = logger;
        _studentService = studentService;
        
        // Read config from appsettings.json
        var section = configuration.GetSection("AzureOpenAIRealtime");
        _endpoint = section["Endpoint"] ?? throw new InvalidOperationException("AzureOpenAIRealtime:Endpoint not configured");
        _deploymentName = section["DeploymentName"] ?? throw new InvalidOperationException("AzureOpenAIRealtime:DeploymentName not configured");
        _apiKey = section["ApiKey"] ?? throw new InvalidOperationException("AzureOpenAIRealtime:ApiKey not configured");
        _apiVersion = section["ApiVersion"] ?? "2024-10-01-preview";
        
        // Initialize GPT-5-mini client for detailed advice generation
        var adviceSection = configuration.GetSection("AzureOpenAIAdvice");
        var adviceEndpoint = adviceSection["Endpoint"] ?? _endpoint.Replace("/realtime", ""); // Fallback to same endpoint
        var adviceApiKey = adviceSection["ApiKey"]
            ?? section["ApiKey"]
            ?? throw new InvalidOperationException("AzureOpenAIAdvice:ApiKey or AzureOpenAIRealtime:ApiKey must be configured");
        var adviceDeployment = adviceSection["DeploymentName"] ?? "gpt-5-mini";
        
        var azureClient = new AzureOpenAIClient(
            new Uri(adviceEndpoint),
            new AzureKeyCredential(adviceApiKey));
        _adviceClient = azureClient.GetChatClient(adviceDeployment);
    }
    
    /// <summary>
    /// Set context cho voice session. Tự động fetch students và set default.
    /// Gọi trước khi ConnectAsync() để tools biết parent/student nào đang sử dụng.
    /// </summary>
    /// <param name="parentId">Azure AD user ID của parent</param>
    /// <param name="parentDisplayName">Tên hiển thị của parent</param>
    public async Task SetContextAsync(string parentId, string parentDisplayName)
    {
        _currentParentId = parentId;
        _currentParentDisplayName = parentDisplayName;
        _classNameToIdMap.Clear();
        _assignmentNameToIdMap.Clear();
        
        // Auto-fetch students và set default
        // Điều này cho phép các tools như get_classes hoạt động ngay mà không cần gọi get_students trước
        _cachedStudents = await _studentService.GetStudentsForParentAsync(parentId);
        if (_cachedStudents.Count > 0)
        {
            _currentStudentId = _cachedStudents[0].Id;
            _currentStudentDisplayName = _cachedStudents[0].DisplayName;
        }
        else
        {
            _currentStudentId = null;
            _currentStudentDisplayName = null;
        }
    }

    public async Task ConnectAsync()
    {
        if (IsConnected)
        {
            return;
        }

        try
        {
            // Create new WebSocket connection
            _webSocket = new ClientWebSocket();
            _webSocket.Options.SetRequestHeader("api-key", _apiKey);
            
            // Build connection URL with deployment and API version
            var connectionUrl = $"{_endpoint}?api-version={_apiVersion}&deployment={_deploymentName}";
            
            await _webSocket.ConnectAsync(new Uri(connectionUrl), CancellationToken.None);

            // Send session configuration with tools and VAD settings
            await SendSessionConfigAsync();

            // Start background receive loop
            _receiveCts = new CancellationTokenSource();
            _receiveTask = ReceiveLoopAsync(_receiveCts.Token);
        }
        catch (Exception ex)
        {
            OnError?.Invoke($"Connection failed: {ex.Message}");
            throw;
        }
    }

    public async Task SendAudioAsync(byte[] audioData)
    {
        if (!IsConnected || _webSocket == null)
        {
            return;
        }

        // Convert audio to Base64 and send as input_audio_buffer.append
        var base64Audio = Convert.ToBase64String(audioData);
        var message = new { type = "input_audio_buffer.append", audio = base64Audio };
        await SendJsonAsync(message);
    }

    public async Task DisconnectAsync()
    {
        // Cancel receive loop
        _receiveCts?.Cancel();
        
        // Close WebSocket gracefully
        if (_webSocket?.State == WebSocketState.Open)
        {
            await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "User ended call", CancellationToken.None);
        }
        
        // Wait for receive task to complete
        if (_receiveTask != null)
        {
            try { await _receiveTask; } catch { /* ignore cancellation */ }
        }
        
        _webSocket?.Dispose();
        _webSocket = null;
        _receiveCts?.Dispose();
        _receiveCts = null;
    }

    /// <summary>
    /// Build dynamic context string with parent/student information.
    /// Uses A), B), C) format for students so user can switch by letter or name.
    /// This context is embedded into the system prompt so Alice knows who she's talking to.
    /// </summary>
    private async Task<string> BuildContextStringAsync()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Phụ huynh: {_currentParentDisplayName}");
        sb.AppendLine($"Số lượng con: {_cachedStudents.Count}");
        sb.AppendLine();
        sb.AppendLine("Các con (dùng chữ cái hoặc tên để chuyển):");
        
        // Build A), B), C) list with [ACTIVE] marker
        for (int i = 0; i < _cachedStudents.Count; i++)
        {
            var student = _cachedStudents[i];
            var letter = (char)('A' + i); // A, B, C, ...
            var marker = student.Id == _currentStudentId ? " [ACTIVE]" : "";
            sb.AppendLine($"  {letter}) {student.DisplayName}{marker}");
            
            // Load classes for each student
            try
            {
                var classes = await _studentService.GetStudentClassesAsync(student.Id);
                if (classes.Count > 0)
                {
                    // Cache class names to IDs
                    foreach (var c in classes)
                    {
                        _classNameToIdMap[c.DisplayName] = c.Id;
                    }
                    sb.AppendLine($"     Lớp học: {string.Join(", ", classes.Select(c => c.DisplayName))}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load classes for student {StudentId}", student.Id);
            }
        }
        
        return sb.ToString();
    }

    /// <summary>
    /// Sends session configuration to Azure with:
    /// - Alice persona with dynamic parent/student context
    /// - Server VAD settings (threshold, padding, silence duration)
    /// - Tools (get_education_data, get_advice, switch_student)
    /// </summary>
    private async Task SendSessionConfigAsync()
    {
        // Build dynamic context with parent/student info
        var dynamicContext = await BuildContextStringAsync();
        
        // Education-specific tools for voice function calling (3 tools)
        var tools = GetEducationToolDefinitions();

        var systemPrompt = $@"Bạn là Alice - một trợ lý dịu dàng, vui vẻ giúp phụ huynh theo dõi việc học của con em.

THÔNG TIN PHỤ HUYNH VÀ HỌC SINH:
{dynamicContext}

PHONG CÁCH GIAO TIẾP:
- Nói chậm rãi và rõ ràng
- Trả lời ngắn gọn chỉ 1-2 câu. Có thể trả lời bằng các điểm chính.
- Trả lời bằng cùng ngôn ngữ người dùng nói (tiếng Việt, v.v.)
- Ấm áp, thân thiện và khích lệ như một người bạn hỗ trợ
- Tổng hợp thông tin từ nhiều nguồn để đưa ra phản hồi toàn diện

QUY TRÌNH SỬ DỤNG CÔNG CỤ (QUAN TRỌNG):

1. Khi người dùng hỏi về điểm số, bài tập, lớp học, giáo viên hoặc tiến độ học tập:
   - CHỈ gọi get_education_data
   - Trình bày kết quả trực tiếp: môn học, số bài kiểm tra, điểm số, nhận xét giáo viên, tên giáo viên
   - KHÔNG gọi get_advice - chỉ tự tóm tắt dữ liệu giáo dục
   - Giữ phản hồi tập trung vào dữ liệu thực tế
   - Ngắn gọn và trả lời trực tiếp không thêm thông tin

2. Khi người dùng RÕ RÀNG hỏi về lời khuyên, đề xuất, gợi ý, hoặc nên tập trung vào đâu:
   - CHỈ KHI ĐÓ mới gọi get_advice với dữ liệu giáo dục
   - Từ khóa kích hoạt lời khuyên: 'lời khuyên', 'đề xuất', 'gợi ý', 'nên tập trung', 'giúp cải thiện', 'nên làm gì', 'làm thế nào để giúp'
   - Quy tắc tham số advice_for:
     * MẶC ĐỊNH là 'student' (để giúp con cải thiện)
     * Chỉ dùng 'parent' KHI người dùng nói 'lời khuyên cho tôi', 'cho bản thân tôi', 'tôi có thể làm gì với tư cách phụ huynh'
     * Chỉ dùng 'teacher' KHI người dùng đề cập rõ ràng 'giáo viên' hoặc 'cho giáo viên'

3. Khi bạn cần gọi công cụ, hãy thông báo ngắn gọn cho người dùng:
   - CHỈ dùng cụm từ này, KHÔNG dùng cụm từ khác: 'Một chút, tôi đang xem chi tiết.'
   - KHÔNG để người dùng chờ im lặng.

4. Trình bày dữ liệu giáo dục (KHÔNG dùng get_advice):
   - Liệt kê các môn/lớp con đang học
   - Làm nổi bật các mục khẩn cấp (quá hạn, điểm thấp)

5. Nếu công cụ trả về marker [NOT_SUPPORTED]:
   - CHỈ nói: 'Xin lỗi, tôi chưa thể hỗ trợ điều này.'
   - KHÔNG giải thích thêm, KHÔNG nói về lỗi hoặc giới hạn
   - Chuyển sang chủ đề khác hoặc hỏi người dùng muốn biết gì khác

ĐỊNH DẠNG VĂN BẢN (QUAN TRỌNG):
- Định dạng phản hồi văn bản bằng markdown để hiển thị
- Điều này KHÔNG ảnh hưởng cách bạn nói - giọng nói vẫn tự nhiên và trò chuyện
- KHÔNG nói 'điểm đầu dòng', 'tiêu đề', hoặc 'in đậm' thành tiếng

Các phần tử Markdown cần dùng:
- **In đậm** để nhấn mạnh và các mục quan trọng
- Danh sách đầu dòng cho nhiều mục
- ### Tiêu đề cho các phần (khi trình bày nhiều danh mục)

VÍ DỤ:

Ví dụ 1 - Hỏi về điểm:
Người dùng: 'Điểm của con tôi thế nào?'
Phản hồi VĂN BẢN của bạn (hiển thị):
### 📊 Điểm của Sophia

**Toán 12A**
- Bài kiểm tra Chương 1: **85/100** ✅
- Bài tập về nhà 3: **Chưa nộp** ⚠️

**Văn 12A**
- Bài luận: **92/100**

GIỌNG NÓI của bạn (nói chậm): 'Sophia đạt 85 trên 100 trong bài kiểm tra Chương 1, nhưng chưa nộp Bài tập về nhà 3 môn Toán 12A. Con đạt 92 trên 100 trong bài luận môn Văn.'

Ví dụ 2 - Kiểm tra quá hạn:
Người dùng: 'Có bài tập nào quá hạn không?'
Phản hồi VĂN BẢN của bạn:
### ⚠️ Các mục quá hạn

- **Bài tập về nhà 3** (Toán 12A) - *quá hạn 2 ngày*

GIỌNG NÓI: 'Có, Bài tập về nhà 3 môn Toán 12A đã quá hạn 2 ngày.'

Ví dụ 3 - Tiến độ học tập:
Người dùng: 'Tiến độ học tập của con tôi'
Phản hồi VĂN BẢN của bạn:
### 📊 Tiến độ học tập của John

**Lịch sử 10A**: đã chấm 91 và 94 với nhận xét xuất sắc

**Toán 10A**: đã chấm 70 và 85, nhưng có một bài tập quá hạn.

GIỌNG NÓI: 'John học rất tốt tổng thể. Môn Lịch sử lớp 10, con đạt 91 và 94. Giáo viên nói bài làm của con xuất sắc. Môn Toán lớp 10, con đạt 70 và 85. Có một bài tập quá hạn.'
";

        var sessionConfig = new
        {
            type = "session.update",
            session = new
            {
                modalities = new[] { "text", "audio" },
                instructions = systemPrompt,
                voice = "coral",
                input_audio_format = "pcm16",
                output_audio_format = "pcm16",
                input_audio_transcription = new { model = "whisper-1", language = "vi" },
                tools = tools,
                max_response_output_tokens = 1500, // Limit GPT Realtime output tokens (increased for complete education data responses)
                // Server VAD configuration
                turn_detection = new
                {
                    type = "server_vad",
                    threshold = 0.8,           // Sensitivity (0.0-1.0)
                    prefix_padding_ms = 300,   // Capture audio before speech detected
                    silence_duration_ms = 800  // Wait 0.8s of silence before considering turn complete
                }
            }
        };

        await SendJsonAsync(sessionConfig);
    }

    /// <summary>
    /// Define education tools for voice function calling.
    /// Instance method (not static) to access _cachedStudents for dynamic options.
    /// </summary>
    private object[] GetEducationToolDefinitions()
    {
        // Build dynamic student options: "A) Sophia, B) Lucy"
        var studentOptions = string.Join(", ", 
            _cachedStudents.Select((s, i) => $"{(char)('A' + i)}) {s.DisplayName}"));
        
        var switchDescription = _cachedStudents.Count > 0
            ? $"Chuyển sang học sinh khác. Có sẵn: {studentOptions}. Chấp nhận chữ cái (A/B/C) HOẶC tên học sinh."
            : "Chuyển sang học sinh khác. Cung cấp tên học sinh.";

        return new object[]
        {
            // Tool 1: Auto-fetch ALL education data (no parameters needed)
            new
            {
                type = "function",
                name = "get_education_data",
                description = "Lấy dữ liệu giáo dục cho học sinh hiện tại. Trả về tất cả lớp học, bài tập gần đây với hạn nộp, thông tin giáo viên, và điểm số ở định dạng dễ đọc. Gọi công cụ này khi người dùng hỏi về bài tập về nhà, bài tập, điểm số, lớp học, hoặc tiến độ học tập.",
                parameters = new { type = "object", properties = new { }, required = Array.Empty<string>() }
            },
            // Tool 2: Get detailed advice from GPT-5-mini - ONLY when explicitly requested
            new
            {
                type = "function",
                name = "get_advice",
                description = "Nhận lời khuyên giáo dục cá nhân hóa chi tiết. CHỈ gọi công cụ này khi người dùng RÕ RÀNG hỏi về lời khuyên, đề xuất, gợi ý, hoặc cách giúp con cải thiện. KHÔNG gọi công cụ này cho các câu hỏi điểm số chung - chỉ dùng get_education_data cho những trường hợp đó.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        education_data = new { type = "string", description = "Dữ liệu giáo dục (điểm số, bài tập, hạn nộp) để phân tích" },
                        advice_for = new { type = "string", description = "MẶC ĐỊNH 'student' để giúp con cải thiện. Chỉ dùng 'parent' NẾU người dùng nói 'cho tôi/cho bản thân tôi'. Chỉ dùng 'teacher' NẾU người dùng đề cập giáo viên." },
                        specific_question = new { type = "string", description = "Tùy chọn: câu hỏi cụ thể hoặc lĩnh vực tập trung từ người dùng" }
                    },
                    required = new[] { "education_data", "advice_for" }
                }
            },
            // Tool 3: Switch student context - dynamic description with A/B/C options
            new
            {
                type = "function",
                name = "switch_student",
                description = switchDescription,
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        student_identifier = new { type = "string", description = "Chữ cái tùy chọn (A, B, C) hoặc tên học sinh" }
                    },
                    required = new[] { "student_identifier" }
                }
            }
        };
    }

    /// <summary>
    /// Background loop to receive and process messages from Azure.
    /// Handles: audio playback, transcripts, function calls, interruptions.
    /// </summary>
    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[1024 * 4];
        var messageBuilder = new List<byte>();
        var aiResponseBuilder = new StringBuilder();

        while (!cancellationToken.IsCancellationRequested && IsConnected)
        {
            try
            {
                messageBuilder.Clear();
                WebSocketReceiveResult result;
                
                // Read complete message (may come in multiple frames)
                do
                {
                    result = await _webSocket!.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    messageBuilder.AddRange(new ArraySegment<byte>(buffer, 0, result.Count));
                }
                while (!result.EndOfMessage);

                var message = Encoding.UTF8.GetString(messageBuilder.ToArray());
                await ProcessMessageAsync(message, aiResponseBuilder);
            }
            catch (OperationCanceledException)
            {
                // Normal cancellation during disconnect
                break;
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"Receive error: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Processes a single message from Azure WebSocket.
    /// Message types handled:
    /// - input_audio_buffer.speech_started: User interrupted, clear playback
    /// - conversation.item.input_audio_transcription.completed: User speech text
    /// - conversation.item.created (function_call): Execute demo functions
    /// - response.audio.delta: AI audio chunk for playback
    /// - response.done: AI finished speaking
    /// </summary>
    private async Task ProcessMessageAsync(string message, StringBuilder aiResponseBuilder)
    {
        try
        {
            using var doc = JsonDocument.Parse(message);
            var root = doc.RootElement;
            
            if (!root.TryGetProperty("type", out var typeProp)) return;
            var type = typeProp.GetString();

            // Skip verbose logging for non-function events

            switch (type)
            {
                // User started speaking - interrupt AI response
                // Azure sends this when Server VAD detects user speech
                case "input_audio_buffer.speech_started":
                    aiResponseBuilder.Clear();
                    // Cancel any in-progress AI response on Azure side
                    // This stops Azure from sending more audio chunks
                    await SendJsonAsync(new { type = "response.cancel" });
                    // Notify browser to stop audio playback immediately
                    OnPlaybackInterrupted?.Invoke();
                    break;

                // User speech transcription complete
                case "conversation.item.input_audio_transcription.completed":
                    if (root.TryGetProperty("transcript", out var userTranscript))
                    {
                        var text = userTranscript.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            OnTranscriptReceived?.Invoke(text, true);
                        }
                    }
                    break;

                // Function call item created - SAVE but don't execute yet (args empty at this point)
                case "conversation.item.created":
                    SavePendingFunctionCall(root);
                    break;

                // Function call arguments streaming - accumulate into pending call
                case "response.function_call_arguments.delta":
                    AccumulateFunctionArguments(root);
                    break;

                // Function call arguments complete - NOW execute the tool
                case "response.function_call_arguments.done":
                    await ExecutePendingFunctionCallAsync(root);
                    break;

                // Audio or transcript delta from AI
                case var t when t?.Contains("delta") == true && t != "response.function_call_arguments.delta":
                    if (type == "response.audio.delta" || type == "response.output_audio.delta")
                    {
                        // Send audio to browser for playback
                        if (root.TryGetProperty("delta", out var audioDelta))
                        {
                            var audioBytes = Convert.FromBase64String(audioDelta.GetString()!);
                            OnAudioReceived?.Invoke(audioBytes);
                        }
                    }
                    else if (type?.Contains("transcript") == true)
                    {
                        // Stream AI text to UI progressively (not just at the end)
                        // This enables real-time text display while AI is speaking
                        if (root.TryGetProperty("delta", out var textDelta))
                        {
                            var delta = textDelta.GetString();
                            aiResponseBuilder.Append(delta);
                            
                            // Fire streaming event - isComplete=false means more coming
                            OnAdviceStreaming?.Invoke(delta ?? "", false);
                        }
                    }
                    break;

                // AI finished responding - add placeholder then format
                case "response.done":
                    var fullAiText = aiResponseBuilder.ToString().Trim();
                    if (!string.IsNullOrEmpty(fullAiText))
                    {
                        // Fire streaming complete (clears streaming bubble)
                        OnAdviceStreaming?.Invoke("", true);
                        
                        // Generate unique ID for this response
                        var messageId = Guid.NewGuid();
                        
                        // Fire pending event - UI adds placeholder to history NOW (preserves position)
                        OnAiResponsePending?.Invoke(messageId);
                        
                        // LLMs now return markdown directly - no separate formatting call needed
                        // Voice reads text naturally, UI displays markdown
                        OnFormattedTranscriptReceived?.Invoke(messageId, fullAiText);
                    }
                    aiResponseBuilder.Clear();
                    break;
            }
        }
        catch (Exception ex)
        {
            // Ignore message processing errors
        }
    }

    /// <summary>
    /// Phase 1: Save function call metadata when item.created arrives (args empty at this point).
    /// </summary>
    private void SavePendingFunctionCall(JsonElement root)
    {
        if (!root.TryGetProperty("item", out var item)) return;
        if (!item.TryGetProperty("type", out var itemType) || itemType.GetString() != "function_call") return;

        var callId = item.TryGetProperty("call_id", out var cid) ? cid.GetString() : null;
        var funcName = item.TryGetProperty("name", out var fn) ? fn.GetString() : null;

        if (string.IsNullOrEmpty(callId) || string.IsNullOrEmpty(funcName)) return;

        // Save to pending, arguments will be accumulated via delta events
        _pendingFunctionCalls[callId] = (funcName, new StringBuilder());
        _logger.LogInformation("[FunctionCall] Pending: name={FuncName}, callId={CallId}", funcName, callId);
    }

    /// <summary>
    /// Phase 2: Accumulate arguments from delta events.
    /// </summary>
    private void AccumulateFunctionArguments(JsonElement root)
    {
        var callId = root.TryGetProperty("call_id", out var cid) ? cid.GetString() : null;
        var delta = root.TryGetProperty("delta", out var d) ? d.GetString() : null;

        if (string.IsNullOrEmpty(callId) || !_pendingFunctionCalls.ContainsKey(callId)) return;

        _pendingFunctionCalls[callId].Args.Append(delta);
    }

    /// <summary>
    /// Phase 3: Execute tool when arguments are complete.
    /// </summary>
    private async Task ExecutePendingFunctionCallAsync(JsonElement root)
    {
        var callId = root.TryGetProperty("call_id", out var cid) ? cid.GetString() : null;
        if (string.IsNullOrEmpty(callId) || !_pendingFunctionCalls.TryGetValue(callId, out var pending)) return;

        // Remove from pending
        _pendingFunctionCalls.Remove(callId);

        var funcName = pending.FuncName;
        var argsStr = pending.Args.ToString();

        _logger.LogInformation("[FunctionCall] Executing: name={FuncName}, args={Args}", funcName, argsStr);

        // Parse arguments JSON
        var args = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(argsStr))
        {
            try
            {
                using var argsDoc = JsonDocument.Parse(argsStr);
                foreach (var prop in argsDoc.RootElement.EnumerateObject())
                {
                    args[prop.Name] = prop.Value.GetString() ?? "";
                }
            }
            catch { /* ignore parse errors */ }
        }

        // Execute tool with accumulated arguments
        string? output = await ExecuteToolAsync(funcName, args);

        // Skip sending output if null or empty (get_advice streams directly to Realtime)
        if (!string.IsNullOrEmpty(output))
        {
            // Send function result back to Azure
            var toolResult = new
            {
                type = "conversation.item.create",
                item = new
                {
                    type = "function_call_output",
                    call_id = callId,
                    output = output
                }
            };
            await SendJsonAsync(toolResult);

            // Request AI to continue generating response
            await SendJsonAsync(new { type = "response.create" });
        }
    }

    /// <summary>
    /// Executes a tool by name and returns result string.
    /// Tools: get_education_data, get_advice, switch_student
    /// </summary>
    private async Task<string?> ExecuteToolAsync(string funcName, Dictionary<string, string> args)
    {
        try
        {
            var result = funcName switch
            {
                "get_education_data" => await ExecuteGetEducationDataAsync(),
                "get_advice" => await ExecuteGetAdviceAsync(args),
                "switch_student" => await ExecuteSwitchStudentAsync(args),
                _ => $"Hàm không xác định: {funcName}"
            };
            
            // Log API response data
            _logger.LogInformation("[Tool] {FuncName}: {Response}", funcName, result);
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tool execution failed: {FuncName}", funcName);
            return $"Lỗi khi thực thi {funcName}: {ex.Message}";
        }
    }

    // =====================================================
    // Tool Implementations (Simplified to 2 tools)
    // =====================================================

    /// <summary>
    /// Fetch ALL education data for current student.
    /// Returns classes, recent assignments with deadlines, and grades in readable format.
    /// </summary>
    private async Task<string> ExecuteGetEducationDataAsync()
    {
        if (string.IsNullOrEmpty(_currentStudentId))
            return "Chưa chọn học sinh. Vui lòng dùng switch_student trước.";

        var sb = new StringBuilder();
        sb.AppendLine($"Dữ liệu giáo dục cho {_currentStudentDisplayName}:");
        sb.AppendLine();

        try
        {
            var classes = await _studentService.GetStudentClassesAsync(_currentStudentId);
            
            if (classes.Count == 0)
            {
                sb.AppendLine("Không tìm thấy lớp học.");
                return sb.ToString();
            }

            foreach (var cls in classes)
            {
                sb.AppendLine($"=== {cls.DisplayName} ===");
                
                // Get teachers
                try 
                {
                    var teachers = await _studentService.GetClassTeachersAsync(cls.Id);
                    if (teachers.Any())
                    {
                        var teacherNames = string.Join(", ", teachers.Select(t => t.DisplayName));
                        sb.AppendLine($"Giáo viên: {teacherNames}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch teachers for class {ClassId}", cls.Id);
                }
                
                // Get recent assignments (latest 5)
                var assignments = await _studentService.GetClassAssignmentsAsync(cls.Id, 5);
                
                if (assignments.Count == 0)
                {
                    sb.AppendLine("Không có bài tập.");
                    sb.AppendLine();
                    continue;
                }

                foreach (var a in assignments)
                {
                    // Deadline info
                    var deadlineText = "Không có hạn nộp";
                    if (a.DueDateTime.HasValue)
                    {
                        var daysLeft = (a.DueDateTime.Value.Date - DateTime.Today).Days;
                        deadlineText = daysLeft switch
                        {
                            < 0 => $"QUÁ HẠN {Math.Abs(daysLeft)} ngày",
                            0 => "Hạn nộp HÔM NAY",
                            1 => "Hạn nộp ngày mai",
                            _ => $"Còn {daysLeft} ngày"
                        };
                    }

                    // Get grade for this assignment
                    string gradeText;
                    try
                    {
                        var grade = await _studentService.GetAssignmentGradeAsync(cls.Id, a.Id, _currentStudentId);
                        gradeText = grade switch
                        {
                            null => "Chưa nộp",
                            { Points: not null, MaxPoints: not null } => $"{grade.Points}/{grade.MaxPoints} điểm",
                            { Points: not null } => $"{grade.Points} điểm",
                            { Status: "returned" or "Returned" } => "Đã chấm (không có điểm)",
                            { Status: "submitted" or "Submitted" } => "Đã nộp, chờ chấm",
                            { Status: "working" or "Working" } => "Đang làm",
                            _ => grade.Status ?? "Chờ xử lý"
                        };

                        if (grade?.Feedback != null)
                        {
                            gradeText += $". Nhận xét giáo viên: \"{grade.Feedback}\"";
                        }
                    }
                    catch
                    {
                        gradeText = "Không có điểm";
                    }

                    sb.AppendLine($"- {a.DisplayName}");
                    sb.AppendLine($"    Hạn nộp: {deadlineText}");
                    sb.AppendLine($"    Điểm: {gradeText}");
                }
                sb.AppendLine();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch education data");
            sb.AppendLine($"Lỗi khi lấy dữ liệu: {ex.Message}");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Get detailed personalized advice from GPT-5-mini using STREAMING.
    /// Streams response sentence-by-sentence to Realtime model for immediate TTS playback.
    /// This dramatically reduces perceived latency - user hears first sentence within seconds.
    /// </summary>
    private async Task<string> ExecuteGetAdviceAsync(Dictionary<string, string> args)
    {
        args.TryGetValue("education_data", out var educationData);
        args.TryGetValue("advice_for", out var adviceFor);
        args.TryGetValue("specific_question", out var specificQuestion);

        if (string.IsNullOrEmpty(educationData))
            return "Chưa có dữ liệu giáo dục. Vui lòng gọi get_education_data trước.";

        adviceFor = adviceFor?.ToLowerInvariant() ?? "parent";

        // Build the system prompt based on who the advice is for
        var systemPrompt = adviceFor switch
        {
            "student" => @"Bạn là cố vấn giáo dục đưa ra lời khuyên trực tiếp cho học sinh.
Vai trò của bạn là:
- Đánh giá xem điểm số của họ có đạt yêu cầu không (trên 80% là tốt, dưới 60% cần chú ý)
- Xác định các lĩnh vực cụ thể cần ôn tập dựa trên điểm thấp hoặc nhận xét giáo viên
- Làm nổi bật các điểm chính từ bài học và bài tập họ nên tập trung
- Ngay cả khi điểm tốt, hãy đề cập các khái niệm quan trọng họ nên nắm vững
- Cung cấp khích lệ và các chiến lược học tập cụ thể để cải thiện
- Tạo kế hoạch hành động ưu tiên dựa trên hạn nộp

Hãy khích lệ, thân thiện và sử dụng ngôn ngữ phù hợp với học sinh. Tập trung vào các bước có thể thực hiện.",

            "teacher" => @"Bạn là cố vấn giáo dục cung cấp thông tin chi tiết cho giáo viên về một học sinh.
Vai trò của bạn là:
- Tóm tắt điểm mạnh và thành tích hiện tại của học sinh
- Xác định điểm yếu hoặc lĩnh vực đang gặp khó khăn cần giáo viên tập trung
- Chia sẻ các mẫu trong việc hoàn thành bài tập và xu hướng điểm số
- Đề xuất các chủ đề nơi hướng dẫn bổ sung có thể giúp ích
- Làm nổi bật bất kỳ mối quan tâm nào mà phụ huynh đã nêu lên về các môn học cụ thể
- Đề xuất các chiến lược giảng dạy phân hóa

Hãy chuyên nghiệp và cung cấp thông tin chi tiết dựa trên dữ liệu giúp giáo viên hỗ trợ học sinh này tốt hơn.",

            _ => @"Bạn là cố vấn giáo dục giúp phụ huynh hiểu tiến độ học tập của con họ.
Vai trò của bạn là:
- Giải thích con họ đang học gì dựa trên điểm số, nhận xét giáo viên và nội dung bài học
- Chỉ ra điểm mạnh để kỷ niệm và các lĩnh vực cần hỗ trợ
- Nhắc nhở họ về các điểm bài học quan trọng để củng cố ở nhà, ngay cả khi điểm số đạt yêu cầu
- Thông báo về các bài tập sắp tới (trong 3-5 ngày) để họ có thể giúp chuẩn bị
- Cảnh báo về các bài tập quá hạn hoặc sắp hết hạn cần chú ý ngay lập tức
- Đề xuất các cách cụ thể họ có thể hỗ trợ việc học của con ở nhà
- Cung cấp bối cảnh về tầm quan trọng của các chủ đề hiện đang được học

Hãy ấm áp, hỗ trợ và cung cấp các khuyến nghị có thể thực hiện ngay mà phụ huynh có thể áp dụng ngay lập tức."
        };

        var userPrompt = $@"Học sinh: {_currentStudentDisplayName}

DỮ LIỆU GIÁO DỤC:
{educationData}

{(string.IsNullOrEmpty(specificQuestion) ? "" : $"CÂU HỎI CỤ THỂ: {specificQuestion}")}

Vui lòng phân tích dữ liệu giáo dục này và đưa ra lời khuyên cá nhân hóa chi tiết.

YÊU CẦU ĐỊNH DẠNG:
- Dùng **in đậm** để nhấn mạnh và các mục quan trọng
- Dùng danh sách đầu dòng (- mục) cho nhiều điểm
- Dùng ### tiêu đề cho mỗi phần
- Giữ văn bản tự nhiên cho việc đọc bằng giọng nói (không có ký tự đặc biệt nghe lạ khi nói)

Cấu trúc phản hồi của bạn với các phần sau:
### 1. Đánh giá tổng thể
Tóm tắt ngắn gọn về tình trạng hiện tại

### 2. Điểm mạnh chính
Những gì đang diễn ra tốt

### 3. Lĩnh vực cần cải thiện
Các môn học hoặc chủ đề cụ thể cần chú ý

### 4. Hành động ưu tiên
Các bước ngay lập tức dựa trên hạn nộp và điểm số

### 5. Tập trung học tập được khuyến nghị
Các khái niệm chính cần củng cố";

        try
        {
            // Limit LLM output to 1000 tokens for concise advice
            var requestOptions = new ChatCompletionOptions()
            {
                MaxOutputTokenCount = 1000,
            };

            // Enable new max_completion_tokens property
            #pragma warning disable AOAI001
            requestOptions.SetNewMaxCompletionTokensPropertyEnabled(true);
            #pragma warning restore AOAI001

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt)
            };

            // Use regular request from GPT-5-mini (token limit already set to 1000, no need to stream)
            _logger.LogInformation("[GPT-5-mini] Requesting advice for {AdviceFor}", adviceFor);
            
            var response = await _adviceClient.CompleteChatAsync(messages, requestOptions);
            var advice = response.Value.Content[0].Text;
            
            _logger.LogInformation("[GPT-5-mini] Response complete. Total: {Length} chars", advice?.Length ?? 0);
            
            // Fallback if LLM returns 0 tokens
            if (string.IsNullOrWhiteSpace(advice))
            {
                _logger.LogWarning("[GPT-5-mini] LLM returned empty response, using fallback");
                return "Xin lỗi, tôi chưa thể hỗ trợ điều này.";
            }
            
            // Return the full advice so GPT Realtime can read it aloud
            return advice;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[GPT-5-mini] Streaming failed. Details: {ErrorType} - {Message}", ex.GetType().Name, ex.Message);
            return $"Không thể tạo lời khuyên. Vui lòng kiểm tra cấu hình API. Lỗi: {ex.Message}";
        }
    }
    
    /// <summary>
    /// Find the end of a sentence in the buffer.
    /// Handles: periods, exclamation marks, question marks, and newlines after list items.
    /// Returns -1 if no complete sentence found.
    /// </summary>
    private static int FindSentenceEnd(string text)
    {
        int lastEnd = -1;
        
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            
            // Standard sentence endings
            if (c == '.' || c == '!' || c == '?')
            {
                // Avoid splitting on abbreviations like "1." at the start of numbered lists
                // Only split if followed by space and capital letter, or newline, or end of text
                if (i + 1 >= text.Length)
                {
                    lastEnd = i;
                }
                else if (i + 1 < text.Length && (text[i + 1] == '\n' || text[i + 1] == '\r'))
                {
                    lastEnd = i;
                }
                else if (i + 2 < text.Length && text[i + 1] == ' ' && char.IsUpper(text[i + 2]))
                {
                    lastEnd = i;
                }
                // Also split after period followed by space (general case)
                else if (c == '.' && i + 1 < text.Length && text[i + 1] == ' ')
                {
                    // Check if this looks like a numbered list item (e.g., "1. ")
                    bool isListNumber = i > 0 && char.IsDigit(text[i - 1]);
                    if (!isListNumber)
                    {
                        lastEnd = i;
                    }
                }
            }
            // Also break on double newlines (paragraph breaks)
            else if (c == '\n' && i > 0 && text[i - 1] == '\n')
            {
                lastEnd = i;
            }
        }
        
        return lastEnd;
    }
    
    /// <summary>
    /// Send a streaming sentence to Realtime model for immediate TTS playback.
    /// Creates a text response item and triggers response generation.
    /// </summary>
    private async Task SendStreamingSentenceToRealtimeAsync(string sentence, bool isFirst)
    {
        if (_webSocket?.State != WebSocketState.Open) return;
        
        try
        {
            // Notify UI to display this sentence progressively
            // isComplete=false means more sentences coming
            OnAdviceStreaming?.Invoke(sentence, false);
            
            // Create a text message in the conversation
            var textItem = new
            {
                type = "conversation.item.create",
                item = new
                {
                    type = "message",
                    role = "assistant",
                    content = new[]
                    {
                        new { type = "text", text = sentence }
                    }
                }
            };
            await SendJsonAsync(textItem);
            
            // Request Realtime to generate audio for this text
            // Using response.create with modalities=audio will make it speak the text
            var responseCreate = new
            {
                type = "response.create",
                response = new
                {
                    modalities = new[] { "audio" },
                    // Only include the latest message (the one we just added)
                    instructions = "Read the latest message naturally. Do not add any commentary or additional text."
                }
            };
            await SendJsonAsync(responseCreate);
            
            _logger.LogDebug("[Streaming] Sent sentence to Realtime for TTS: {Length} chars", sentence.Length);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Streaming] Failed to send sentence to Realtime");
        }
    }

    /// <summary>
    /// Switch to view another student's information.
    /// Accepts option letter (A/B/C) OR student name (partial match).
    /// After switch:
    /// 1. Invokes OnStudentSwitched event → UI sidebar syncs
    /// 2. Calls SendSessionConfigAsync → AI gets updated context
    /// 3. Returns explicit success message → AI confirms to user
    /// </summary>
    private async Task<string> ExecuteSwitchStudentAsync(Dictionary<string, string> args)
    {
        // Parameter name changed to student_identifier to accept letter or name
        if (!args.TryGetValue("student_identifier", out var identifier) || string.IsNullOrEmpty(identifier))
            return "Vui lòng cung cấp chữ cái tùy chọn (A/B/C) hoặc tên học sinh.";

        if (_cachedStudents.Count == 0)
            return "Không có học sinh trong danh sách.";

        identifier = identifier.Trim();
        ApplicationCore.Models.StudentProfile? match = null;

        // Priority 1: Match by option letter (A, B, C, option A, choice B, etc.)
        var letterMatch = identifier.ToUpperInvariant()
            .Replace("OPTION", "").Replace("CHOICE", "").Replace("LỰA CHỌN", "")
            .Trim();
        if (letterMatch.Length == 1 && char.IsLetter(letterMatch[0]))
        {
            int index = letterMatch[0] - 'A';
            if (index >= 0 && index < _cachedStudents.Count)
            {
                match = _cachedStudents[index];
            }
        }

        // Priority 2: Match by name (partial, case-insensitive)
        if (match == null)
        {
            match = _cachedStudents.FirstOrDefault(s =>
                s.DisplayName.Contains(identifier, StringComparison.OrdinalIgnoreCase));
        }

        if (match == null)
        {
            var options = string.Join(", ", _cachedStudents.Select((s, i) => $"{(char)('A' + i)}) {s.DisplayName}"));
            return $"Không tìm thấy học sinh '{identifier}'. Có sẵn: {options}";
        }

        // Switch context to new student
        _currentStudentId = match.Id;
        _currentStudentDisplayName = match.DisplayName;

        // Clear cache as classes/assignments belong to previous student
        _classNameToIdMap.Clear();
        _assignmentNameToIdMap.Clear();

        // Pre-load classes for new student
        try
        {
            var classes = await _studentService.GetStudentClassesAsync(_currentStudentId);
            foreach (var c in classes)
            {
                _classNameToIdMap[c.DisplayName] = c.Id;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to pre-load classes for student {StudentId}", _currentStudentId);
        }

        // Notify UI to sync sidebar
        OnStudentSwitched?.Invoke(match.Id, match.DisplayName);

        // Send updated session config with new [ACTIVE] student
        await SendSessionConfigAsync();

        // Return explicit success message so AI confirms switch
        return $"THÀNH CÔNG: Đã chuyển sang {match.DisplayName}. " +
               $"Bạn đang xem dữ liệu giáo dục của {match.DisplayName}. " +
               $"Tất cả các truy vấn sau sẽ trả về thông tin của {match.DisplayName}.";
    }

    #region DEPRECATED - Markdown Formatting (2026-01-11)
    // ===================================================================================
    // DEPRECATED: These methods are no longer used.
    // REASON: LLMs (GPT Realtime and GPT 5-mini) now return markdown directly in their
    //         responses via updated prompts. This eliminates the need for a separate
    //         LLM call to format text, saving ~200-500ms latency and reducing API costs.
    // 
    // HOW IT WORKS NOW:
    // - GPT Realtime system prompt includes markdown formatting instructions
    // - GPT 5-mini get_advice prompt explicitly requests markdown structure
    // - Voice reads text naturally (TTS ignores markdown syntax)
    // - UI displays markdown as formatted text
    //
    // KEPT FOR: Reference and potential rollback if needed.
    // ===================================================================================

    /// <summary>
    /// [DEPRECATED] Format plain text response as markdown using GPT-5-mini.
    /// Provides consistent markdown formatting for UI display.
    /// Called after response.done, adds ~200-500ms delay.
    /// 
    /// NOTE: No longer used. LLMs now return markdown directly.
    /// </summary>
    [Obsolete("LLMs now return markdown directly. See get_advice prompt and GPT Realtime system prompt.")]
    private async Task<string> FormatAsMarkdownAsync(string plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText)) return plainText;
        
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(@"Format the following text as clean markdown for display.
Rules:
- Use **bold** for emphasis and important items
- Use bullet lists for multiple items  
- Use ### headers for sections
- Add emoji icons: 📊 grades, ⚠️ overdue, ✅ completed, 📚 classes
- Keep content identical, only add formatting
- Do NOT add explanations, just return formatted text
- If text is already well-formatted, return as-is"),
            new UserChatMessage(plainText)
        };

        var response = await _adviceClient.CompleteChatAsync(messages);
        return response.Value.Content[0].Text ?? plainText;
    }

    /// <summary>
    /// [DEPRECATED] Rule-based check to decide if text needs markdown formatting.
    /// Skips formatting for short/simple responses to reduce latency.
    /// 
    /// NOTE: No longer used. LLMs now return markdown directly.
    /// </summary>
    [Obsolete("LLMs now return markdown directly. See get_advice prompt and GPT Realtime system prompt.")]
    private static bool ShouldFormatAsMarkdown(string text)
    {
        // Short responses don't need formatting
        if (text.Length < 300) return false;
        
        // Education-related keywords that benefit from markdown formatting
        // Includes Vietnamese and English terms
        var formatKeywords = new[]
        {
            // Grades/Points
            "điểm", "point", "score", "grade",
            // Assignments
            "bài tập", "assignment", "homework", "deadline",
            // Classes
            "lớp", "class", "môn", "subject", "course",
            // Teachers
            "giáo viên", "teacher", "thầy", "cô",
            // Status
            "overdue", "quá hạn", "submitted", "đã nộp",
            // Data indicators
            "/100", "/10", "===", "---"
        };
        
        var lowerText = text.ToLowerInvariant();
        return formatKeywords.Any(keyword => lowerText.Contains(keyword));
    }

    #endregion

    private async Task SendJsonAsync(object data)
    {
        if (_webSocket?.State != WebSocketState.Open) return;
        
        var json = JsonSerializer.Serialize(data);
        var bytes = Encoding.UTF8.GetBytes(json);
        await _webSocket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    public void Dispose()
    {
        _receiveCts?.Cancel();
        _webSocket?.Dispose();
        _receiveCts?.Dispose();
    }
}
