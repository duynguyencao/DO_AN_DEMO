# UI/UX Design Documentation

## Design Pattern
**ChatGPT Mobile-First** - Monochrome theme, collapsible sidebar, fullscreen chat.

---

## Color System

```css
:root {
    --sidebar-bg: #212121;      /* Dark sidebar */
    --sidebar-text: #ececec;
    --sidebar-hover: #2a2a2a;
    --chat-bg: #ffffff;          /* White chat area */
    --user-bubble: #343541;      /* Dark user messages */
    --ai-bubble: #f7f7f8;        /* Light AI messages */
    --accent: #10a37f;           /* Brand green */
}
```

---

## Component Layout

### ChatSidebar
```
┌─────────────────────┐
│ [+ New Chat]    [X] │  ← Top
├─────────────────────┤
│ Recent              │
│ • Attendance        │  ← Scrollable
│ My Students         │
│ • John ✓            │
├─────────────────────┤
│ [AS] Anna Smith   ▶ │  ← Bottom: dropdown
└─────────────────────┘
```

**Files:** `ChatSidebar.razor`

### VoiceMode
- Fullscreen messages (no box)
- Agent card hidden (CSS `display: none`)
- Scrollable transcript with `min-height: 0` fix
- Blinking cursor for streaming

**Files:** `VoiceMode.razor`, `VoiceMode.razor.cs`

### ChatInput
```
┌─────────────────────────────────┐
│ [Textarea...............] [➤]  │  ← Flex row
└─────────────────────────────────┘
```

**Voice mode:** Triggered from header button (ParentPortalChat)

**Files:** `ChatInput.razor`

---

## Responsive Breakpoints

| Breakpoint | Width | Key Changes |
|------------|-------|-------------|
| Mobile | <576px | Fullscreen, hamburger menu |
| Tablet | ≥768px | Sidebar visible |
| Desktop | ≥992px | Larger avatars |
| Wide | ≥1400px | Max-width containers |

---

## Key CSS Techniques

1. **Flexbox scroll:** `min-height: 0` on flex containers
2. **Collapsible drawer:** `transform: translateX(-100%)` + `.open` class
3. **Dropup menu:** Bootstrap `dropup` for bottom-attached menus
