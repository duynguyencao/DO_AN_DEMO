# Common Errors & Pitfalls

Danh sách lỗi thường gặp và cách tránh.

---

## Azure OpenAI Realtime API

### 1. Function Call Arguments Empty

**Triệu chứng:** Tool function được gọi nhưng arguments rỗng `""`.

**Nguyên nhân:** Azure Realtime API **stream** arguments riêng biệt:
1. `conversation.item.created` → args = `""`
2. `response.function_call_arguments.delta` → args streaming
3. `response.function_call_arguments.done` → args complete

**Sai:**
```csharp
case "conversation.item.created":
    await ExecuteTool(args);  // ❌ args empty at this point!
```

**Đúng:**
```csharp
case "conversation.item.created":
    SavePendingCall(call_id, func_name);  // Save, don't execute
case "response.function_call_arguments.delta":
    AccumulateArgs(call_id, delta);  // Accumulate
case "response.function_call_arguments.done":
    await ExecutePendingCall(call_id);  // ✅ Now execute
```

**File:** `RealtimeVoiceService.cs`

---

### 2. Session.update giữa Session

**Context:** Có thể gọi `session.update` mid-session để thay đổi system prompt.

**Hạn chế:**
- Chỉ ảnh hưởng **messages mới**, không thay đổi history
- `voice` chỉ update được nếu chưa có audio output

**Workaround:** Kết hợp `session.update` VÀ explicit tool response.

---

## Console.WriteLine Pollution

**Vấn đề:** Quá nhiều `Console.WriteLine` trong services làm output khó đọc.

**Giải pháp:**
- Dùng `ILogger` thay vì `Console.WriteLine`
- Xóa debug logs sau khi fix xong
- Giữ logs quan trọng với prefix rõ ràng: `[FunctionCall]`, `[WS]`, `[Tool]`

---

## UI Sync với Voice Agent

**Vấn đề:** Voice agent switch student nhưng UI không update.

**Nguyên nhân:** Không có event để thông báo UI.

**Giải pháp:**
1. Service: `event Action<string, string>? OnStudentSwitched`
2. Invoke event sau khi switch thành công
3. UI component subscribe và propagate lên parent

**Chain:** Service → VoiceMode → ParentPage → Sidebar

---

## Voice Interruption (AI không ngừng khi user nói)

**Vấn đề:** User nói trong lúc AI đang trả lời, nhưng AI tiếp tục phát audio.

**Nguyên nhân:**
1. Server nhận `input_audio_buffer.speech_started` từ Azure nhưng không:
   - Gửi `response.cancel` để dừng Azure stream
   - Thông báo browser dừng playback

**Giải pháp:**
```csharp
case "input_audio_buffer.speech_started":
    aiResponseBuilder.Clear();
    await SendJsonAsync(new { type = "response.cancel" });  // Stop Azure
    OnPlaybackInterrupted?.Invoke();  // Notify browser
    break;
```

**JS cần track và stop current source:**
```javascript
if (currentSource) {
    currentSource.stop();  // Dừng ngay audio đang phát
}
playbackQueue = [];  // Clear queue
```

**Chain:** Azure event → Service → VoiceMode → JS `clearPlayback()`

