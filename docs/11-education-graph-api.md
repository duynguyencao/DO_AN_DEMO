# Microsoft Graph Education API

API Endpoints để truy vấn dữ liệu học sinh từ Microsoft 365 Education.

## Permission Requirements

| Scope | Mô tả |
|-------|-------|
| `User.Read.All` | Đọc thông tin user |
| `EduRoster.Read.All` | Đọc danh sách lớp, giáo viên |
| `EduAssignments.Read.All` | Đọc bài tập, điểm |

> [!NOTE]
> Sử dụng **Application Permissions** (Client Credentials) vì phụ huynh là guest user, không có quyền trực tiếp trong lớp học của con.

---

## API Reference

### 1. Get EducationUser (Thông tin học sinh)

**Phụ huynh hỏi:** "Thông tin con tôi?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/users/{id}
```

#### Response
```json
{
  "@odata.context": "https://graph.microsoft.com/v1.0/$metadata#education/users/$entity",
  "id": "80cefd93-8d88-40e2-b5d3-67898383e226",
  "displayName": "Nguyễn Văn A",
  "mail": "a.nguyen@school.edu.vn",
  "userPrincipalName": "a.nguyen@school.edu.vn",
  "primaryRole": "student",
  "givenName": "A",
  "surname": "Nguyễn Văn",
  "accountEnabled": true,
  "userType": "Member",
  "student": {
    "birthDate": "2008-05-15",
    "externalId": "HS001",
    "gender": "male",
    "grade": "12",
    "graduationYear": "2026",
    "studentNumber": "2024001"
  }
}
```

---

### 2. List User Classes (Danh sách lớp học)

**Phụ huynh hỏi:** "Con học những lớp nào?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/users/{id}/classes
```

#### Response
```json
{
  "@odata.context": "https://graph.microsoft.com/v1.0/$metadata#Collection(microsoft.graph.educationClass)",
  "value": [
    {
      "id": "11019",
      "displayName": "Toán 12A - HK1",
      "description": "Lớp Toán nâng cao học kỳ 1",
      "classCode": "TOAN501",
      "mailNickname": "toan12a",
      "externalId": "11019",
      "externalName": "Toán 12A",
      "externalSource": "sis",
      "grade": "12",
      "term": {
        "displayName": "Học kỳ 1",
        "startDate": "2025-09-01",
        "endDate": "2026-01-15"
      },
      "createdBy": {
        "user": {
          "displayName": "Admin Trường",
          "id": "14012"
        }
      }
    },
    {
      "id": "11020",
      "displayName": "Văn 12A - HK1",
      "description": "Lớp Văn học kỳ 1",
      "classCode": "VAN501",
      "grade": "12"
    }
  ]
}
```

---

### 3. List User Assignments (Tất cả bài tập của học sinh)

**Phụ huynh hỏi:** "Bài tập của con?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/users/{id}/assignments
```

#### Request (với submissions)
```http
GET https://graph.microsoft.com/v1.0/education/users/{id}/assignments?$expand=submissions
```

#### Response
```json
{
  "@odata.context": "https://graph.microsoft.com/v1.0/$metadata#Collection(microsoft.graph.educationAssignment)",
  "value": [
    {
      "id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
      "displayName": "Bài tập Chương 1 - Đạo hàm",
      "instructions": {
        "content": "Làm bài tập từ 1-10 trang 45",
        "contentType": "text"
      },
      "dueDateTime": "2026-01-15T23:59:00Z",
      "assignDateTime": "2026-01-08T08:00:00Z",
      "assignedDateTime": "2026-01-08T08:00:00Z",
      "status": "assigned",
      "allowStudentsToAddResourcesToSubmission": true,
      "grading": {
        "@odata.type": "#microsoft.graph.educationAssignmentPointsGradeType",
        "maxPoints": 100
      },
      "classId": "11019"
    },
    {
      "id": "b2c3d4e5-f6g7-8901-bcde-f12345678901",
      "displayName": "Kiểm tra 15 phút - Tích phân",
      "dueDateTime": "2026-01-10T10:00:00Z",
      "status": "assigned",
      "grading": {
        "@odata.type": "#microsoft.graph.educationAssignmentPointsGradeType",
        "maxPoints": 10
      }
    }
  ]
}
```

---

### 4. List Class Assignments (Bài tập của lớp)

**Phụ huynh hỏi:** "Bài tập môn Toán?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/assignments
```

#### Response
```json
{
  "value": [
    {
      "id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
      "displayName": "Bài tập Chương 1 - Đạo hàm",
      "dueDateTime": "2026-01-15T23:59:00Z",
      "status": "assigned",
      "grading": {
        "@odata.type": "#microsoft.graph.educationAssignmentPointsGradeType",
        "maxPoints": 100
      }
    }
  ]
}
```

---

### 5. Get Submission (Trạng thái nộp bài)

**Phụ huynh hỏi:** "Con đã nộp bài chưa?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/assignments/{assignment-id}/submissions/{submission-id}
```

#### Request (filter by student)
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/assignments/{assignment-id}/submissions?$filter=submittedBy/user/id eq '{student-id}'
```

#### Response
```json
{
  "id": "sub-12345",
  "status": "submitted",
  "submittedDateTime": "2026-01-10T14:30:00Z",
  "returnedDateTime": null,
  "submittedBy": {
    "user": {
      "id": "80cefd93-8d88-40e2-b5d3-67898383e226",
      "displayName": "Nguyễn Văn A"
    }
  },
  "reassignedDateTime": null,
  "reassignedBy": null
}
```

**Status values:**
| Status | Mô tả |
|--------|-------|
| `working` | Học sinh đang làm, chưa nộp |
| `submitted` | Đã nộp, chờ chấm |
| `returned` | Đã trả bài, có điểm |
| `reassigned` | Giáo viên yêu cầu làm lại |

---

### 6. List Submission Outcomes (Điểm và nhận xét)

**Phụ huynh hỏi:** "Điểm của con?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/assignments/{assignment-id}/submissions/{submission-id}/outcomes
```

#### Request (expand outcomes)
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/assignments/{assignment-id}/submissions?$expand=outcomes
```

#### Response - Points Outcome
```json
{
  "@odata.context": "https://graph.microsoft.com/v1.0/$metadata#education/.../outcomes",
  "value": [
    {
      "@odata.type": "#microsoft.graph.educationPointsOutcome",
      "id": "outcome-001",
      "lastModifiedDateTime": "2026-01-12T10:00:00Z",
      "lastModifiedBy": {
        "user": {
          "displayName": "Cô Nguyễn",
          "id": "teacher-001"
        }
      },
      "points": {
        "points": 85.0
      },
      "publishedPoints": {
        "points": 85.0
      }
    },
    {
      "@odata.type": "#microsoft.graph.educationFeedbackOutcome",
      "id": "outcome-002",
      "feedback": {
        "text": {
          "content": "Bài làm tốt, cần cẩn thận hơn ở bước biến đổi.",
          "contentType": "text"
        }
      },
      "publishedFeedback": {
        "text": {
          "content": "Bài làm tốt, cần cẩn thận hơn ở bước biến đổi.",
          "contentType": "text"
        }
      }
    }
  ]
}
```

---

### 7. List Class Teachers (Thông tin giáo viên) ⚠️ CHƯA IMPLEMENT

**Phụ huynh hỏi:** "Ai dạy con môn này?"

#### Request
```http
GET https://graph.microsoft.com/v1.0/education/classes/{class-id}/teachers
```

#### Response
```json
{
  "@odata.context": "https://graph.microsoft.com/v1.0/$metadata#Collection(microsoft.graph.educationUser)",
  "value": [
    {
      "id": "87d349ed-44d7-43e1-9a83-5f2406dee5bd",
      "accountEnabled": true,
      "displayName": "Nguyễn Thị Minh",
      "givenName": "Minh",
      "surname": "Nguyễn Thị",
      "mail": "minh.nguyen@school.edu.vn",
      "userPrincipalName": "minh.nguyen@school.edu.vn",
      "mobilePhone": "+84 912 345 678",
      "userType": "Member",
      "primaryRole": "teacher",
      "teacher": {
        "externalId": "GV001"
      },
      "onPremisesInfo": {
        "immutableId": null
      }
    }
  ]
}
```

---

## Implementation Status

| API | Endpoint | Status | Implemented In |
|-----|----------|--------|----------------|
| Get EducationUser | `/education/users/{id}` | ✅ Done | `GetStudentProfileAsync()` |
| List User Classes | `/education/users/{id}/classes` | ✅ Done | `GetStudentClassesAsync()` |
| List User Assignments | `/education/users/{id}/assignments` | ✅ Done | `GetStudentAssignmentsAsync()` |
| List Class Assignments | `/education/classes/{id}/assignments` | ✅ Done | `GetClassAssignmentsAsync()` |
| Get Submission | `.../submissions/{id}` | ✅ Done | `GetAssignmentGradeAsync()` |
| List Submission Outcomes | `.../submissions/{id}/outcomes` | ✅ Done | `GetAssignmentGradeAsync()` |
| List Class Teachers | `/education/classes/{id}/teachers` | ✅ Done | `GetClassTeachersAsync()` |

---

## Official Documentation

| API | Microsoft Docs |
|-----|----------------|
| Get educationUser | [Link](https://learn.microsoft.com/en-us/graph/api/educationuser-get?view=graph-rest-1.0) |
| List user classes | [Link](https://learn.microsoft.com/en-us/graph/api/educationuser-list-classes?view=graph-rest-1.0) |
| List user assignments | [Link](https://learn.microsoft.com/en-us/graph/api/educationuser-list-assignments?view=graph-rest-1.0) |
| List class assignments | [Link](https://learn.microsoft.com/en-us/graph/api/educationclass-list-assignments?view=graph-rest-1.0) |
| Get submission | [Link](https://learn.microsoft.com/en-us/graph/api/educationsubmission-get?view=graph-rest-1.0) |
| List submission outcomes | [Link](https://learn.microsoft.com/en-us/graph/api/educationsubmission-list-outcomes?view=graph-rest-1.0) |
| List class teachers | [Link](https://learn.microsoft.com/en-us/graph/api/educationclass-list-teachers?view=graph-rest-1.0) |
