# Voice Function Calling Tools

Voice tools cho Azure OpenAI Realtime service.

## Current Tools (3 tools)

| Tool | Mô tả | Parameters | Khi nào dùng |
|------|-------|------------|--------------|
| `get_education_data` | Lấy tất cả data của student hiện tại (classes, teachers, assignments, grades) | None | "Bài tập của con", "Điểm thế nào?", "Ai dạy toán?" |
| `get_advice` | Lấy lời khuyên chi tiết từ GPT-5-mini với streaming | `education_data`, `advice_for`, `specific_question` | "Nên làm gì để cải thiện?", "Cho tôi lời khuyên" |
| `switch_student` | Đổi sang student khác | `student_identifier`: Option letter (A/B/C) hoặc tên | "Chuyển sang B", "Switch to Lucy" |

## Tool Details

### 1. `get_education_data`
- **No parameters** - Tự động fetch cho current student
- Returns: Classes, **teachers**, assignments (5 gần nhất mỗi lớp), deadlines, grades, teacher feedback
- Sets context for follow-up questions

### 2. `get_advice` (uses GPT-5-mini)
- **Parameters:**
  - `education_data` (required): Data từ get_education_data
  - `advice_for` (required): `"student"` | `"parent"` | `"teacher"`
  - `specific_question` (optional): Câu hỏi cụ thể
- **Output:** Returns markdown-formatted advice directly (no post-processing needed)
- **Only call when user explicitly asks for advice/recommendations**

> **Note (2026-01-12):** Sentence-by-sentence streaming was removed due to token limits. Response is now returned as complete text.

### 3. `switch_student`
- **Parameters:** `student_identifier` - Letter (A/B/C) hoặc tên student
- Fires `OnStudentSwitched` event để sync UI sidebar

## Function Call Streaming

> **IMPORTANT:** Azure Realtime API stream arguments riêng biệt. Xem `docs/common-errors.md`.

```
1. conversation.item.created    → args = "" (empty!)
2. response.function_call_arguments.delta → args streaming
3. response.function_call_arguments.done  → args complete, NOW execute
```

**Implementation:** `RealtimeVoiceService._pendingFunctionCalls` dictionary.

## Context Flow

```
VoiceMode.StartVoiceSession()
    │
    ├─► SetContextAsync(parentId)
    │       ├─► Auto-fetch students
    │       └─► Set default student = first in list
    │
    └─► ConnectAsync()
            │
            ├─► User: "Bài tập của con"
            │       └─► get_education_data → Returns all data for current student
            │
            ├─► User: "Nên làm gì để cải thiện?"
            │       └─► get_advice → Streams personalized advice
            │
            └─► User: "Chuyển sang B"
                    └─► switch_student("B")
                            ├─► Update _currentStudentId
                            ├─► Invoke OnStudentSwitched event → UI sync
                            ├─► SendSessionConfigAsync() → AI context update
                            └─► Return "SUCCESS: Switched to Lucy..."
```

## Dynamic Tool Description

Tool description được build động với danh sách students:
```
"Switch to another student. Available: A) Sophia Miller, B) Lucy Miller. 
Accept option letter (A/B/C) OR student name."
```

## UI Integration

Event chain khi switch student:
```
RealtimeVoiceService.OnStudentSwitched
    → VoiceMode.HandleStudentSwitched
    → ParentPortalChat.HandleStudentChangedFromVoice
    → ChatSidebar.SelectStudentById
    → UI sidebar refresh
```

## State Reset Rules

| Action | Student Context | Class Cache | Assignment Cache |
|--------|-----------------|-------------|------------------|
| `switch_student` | ✅ New | ❌ Clear | ❌ Clear |
| `get_education_data` | ✅ Keep | ✅ Updated | ✅ Updated |

## System Prompt Workflow

AI được hướng dẫn rõ ràng trong system prompt:
1. **Hỏi về điểm/bài tập** → Chỉ gọi `get_education_data`, tự tóm tắt
2. **Hỏi về lời khuyên** → Gọi `get_advice` với data từ step 1
3. Keywords trigger advice: "advice", "recommend", "suggest", "should focus", "help improve"
