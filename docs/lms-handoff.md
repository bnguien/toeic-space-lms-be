# Cấp tài khoản và ghi danh

Frontend gọi YARP qua các prefix `/identity`, `/classroom`, `/content`, `/assessment` và `/notification`. Mỗi service sở hữu database riêng. Classroom giữ bản sao thông tin học viên qua RabbitMQ. Vai trò học viên trong API hiện là `User`.

| Thao tác | Gateway API | Kết quả |
|---|---|---|
| Admin cấp tài khoản | POST /identity/api/v1/admin/users | Tạo tài khoản PendingActivation và trả user, activationEmailSent |
| Admin cấp lại mật khẩu tạm | POST /identity/api/v1/admin/users/{userId}/resend-activation | Thu hồi mật khẩu tạm và phiên đổi mật khẩu cũ. Chờ 60 giây, tối đa 5 lần cấp lại trong 24 giờ cho mỗi tài khoản |
| Người dùng kích hoạt | POST /identity/api/auth/activate-account | Nhận token, newPassword, confirmPassword. Trả 204 khi hoàn tất |
| Đăng nhập | POST /identity/api/auth/login | Với mật khẩu tạm, trả HTTP 200 gồm requiresPasswordChange=true và activationToken. Với tài khoản Active, trả phiên đăng nhập thông thường |

Email cấp tài khoản chứa mật khẩu tạm, mặc định có hiệu lực 24 giờ. Khi login trả requiresPasswordChange, FE giữ activationToken trong bộ nhớ, mở form đặt mật khẩu và gửi activationToken trong trường token của activate-account. Phiên này có hiệu lực tối đa 10 phút. Sau HTTP 204, quay về đăng nhập bằng mật khẩu mới. Nếu activationEmailSent=false, Admin có thể cấp lại sau thời gian chờ. Các liên kết kích hoạt của phiên bản cũ hết hiệu lực khi nâng cấp. Admin cần cấp mật khẩu tạm cho các tài khoản đó.

## Ghi danh

Admin chọn học viên trong tab Học viên của lớp, xem cảnh báo lịch học rồi xác nhận. Classroom kiểm tra vai trò, điều kiện tham gia, sĩ số và ghi danh trùng. Kết quả hàng loạt gồm mã và thông báo cho từng dòng. Quan hệ lớp học thuộc Classroom. Identity giữ nguyên StudentId khi kích hoạt.

## Triển khai

Cấu hình SMTP và kiểm tra hộp thư nhận trước khi mở cấp tài khoản. ACTIVATION_LIFETIME_HOURS mặc định 24. Cần triển khai frontend và backend cùng phiên bản.

Các cột Users.Status và UserTokens.Type lưu tên enum dưới dạng chuỗi. Việc thêm PendingActivation và Activation sử dụng schema hiện hữu. Không thể phân loại tài khoản đang dùng mật khẩu tạm chỉ từ hash. Cần đối chiếu danh sách do trung tâm xác nhận trước khi chuyển tài khoản cũ. Giữ tài khoản đang hoạt động và dữ liệu lịch sử khi nâng cấp.

Trước khi ngừng dịch vụ cũ, lưu bản sao database, đối chiếu giao dịch còn chờ, xử lý hết outbox và queue cũ. Giữ volume độc lập cho tới khi trung tâm duyệt chính sách lưu trữ. Tránh chạy docker compose down -v.

## C4 Container

```mermaid
flowchart TD
    Portal["Admin, Teacher và Student Portal"] --> Gateway["YARP Gateway"]
    Gateway --> Identity
    Gateway --> Classroom
    Gateway --> Assessment
    Gateway --> Content
    Gateway --> Notification
    Identity --> IDB[("Identity MySQL")]
    Classroom --> CDB[("Classroom MySQL")]
    Assessment --> ADB[("Assessment MySQL")]
    Content --> TDB[("Content MySQL")]
    Notification --> NDB[("Notification MySQL")]
    Identity --> SMTP
    Identity --> Bus["RabbitMQ"]
    Classroom --> Bus
    Bus --> Notification
    Bus --> Classroom
    Content --> R2["Cloudflare R2"]
    Notification --> Hub["SignalR"]
    Hub --> Portal
```

## C4 Component — Identity

```mermaid
flowchart TD
    AdminUsersController --> CreateUserHandler
    AdminUsersController --> ResendActivationHandler
    AuthController --> ActivateAccountHandler
    CreateUserHandler --> Users["UserRepository"]
    CreateUserHandler --> AccountActivation
    ResendActivationHandler --> AccountActivation
    ActivateAccountHandler --> AccountActivation
    AccountActivation --> Users
    AccountActivation --> Mail["SmtpEmailSender"]
    AccountActivation --> Db["IdentityDbContext"]
    Users --> Db
    Db --> Outbox["Identity outbox"]
```

## ERD cho tài khoản và ghi danh

```mermaid
erDiagram
    Users ||--o{ UserTokens : owns
    Classes ||--o{ ClassEnrollments : contains
    Users {
        guid Id PK
        string Role
        string Status
        datetime EmailVerifiedAt
    }
    UserTokens {
        guid UserId FK
        string Type
        string TokenHash UK
        datetime ExpiresAt
        datetime UsedAt
    }
    ClassEnrollments {
        guid Id PK
        guid ClassId FK
        guid StudentId
        string Status
        guid EnrolledBy
        datetime EnrolledAt
    }
```

ClassEnrollments.StudentId tham chiếu logic đến Users.Id qua định danh do Identity cấp. Hai bảng thuộc hai database độc lập.

## Trình tự nghiệp vụ

```mermaid
sequenceDiagram
    actor Admin
    participant Identity
    participant Classroom
    participant Notification
    actor Student
    Admin->>Identity: Cấp tài khoản
    Identity-->>Student: Email chứa mật khẩu tạm
    Identity-->>Classroom: StudentChanged qua outbox
    par Ghi danh
        Admin->>Classroom: Xem xung đột và xác nhận danh sách
        Classroom-->>Admin: Kết quả từng học viên
        Classroom-->>Notification: StudentEnrolled qua outbox
    and Kích hoạt
        Student->>Identity: Đăng nhập bằng mật khẩu tạm
        Identity-->>Student: Token đổi mật khẩu lần đầu
        Student->>Identity: Token và mật khẩu mới
        Identity-->>Student: Hoàn tất kích hoạt
    end
    Student->>Identity: Đăng nhập
    Student->>Classroom: Xem các lớp đã ghi danh
    Student->>Notification: Xem thông báo trong LMS
```

## Ma trận phân quyền nghiệp vụ

| Nghiệp vụ | Admin | Teacher | Student |
|---|---|---|---|
| Cấp và quản lý tài khoản | Theo quyền quản trị | Hồ sơ cá nhân | Hồ sơ cá nhân |
| Ghi danh, rút khỏi lớp | Quản lý danh sách | Xem lớp phụ trách | Xem lớp đang tham gia |
| Tài liệu và lịch | Theo quyền quản trị | Lớp được phân công | Theo ghi danh và phạm vi công bố |
| Bài thi và sổ điểm | Theo quyền quản trị | Giao bài và công bố trong lớp phụ trách | Làm bài được giao và xem kết quả được công bố |

Admin có thể khoá tài khoản (Suspended) hoặc ngừng hoạt động (Inactive). Refresh token bị thu hồi. Các API kiểm tra JWT cục bộ có thể chấp nhận access token còn hạn, mặc định 15 phút trong Compose. Việc sử dụng mỗi tài khoản cũ cần được xác nhận trước khi chuyển đổi thủ công.

Migration Content `20261211063832_RetireCourseCommerce` lưu giá hiện tại vào LegacyCoursePrices và đổi tên ba bảng lịch sử sang tiền tố Legacy. EF ngừng ánh xạ các bảng này. Trước khi áp dụng, sao lưu Content, dừng các phiên bản ứng dụng có thể ghi giá và đối chiếu số bản ghi sau nâng cấp. MySQL thực hiện DDL với implicit commit, nên khi gián đoạn cần đối chiếu từng bảng trước khi chạy lại. Database của dịch vụ thu phí cũ được giữ độc lập.

Migration Classroom `AddClassCapacity` thêm MaxStudents. Lớp mới mặc định 30 chỗ, Admin có thể thay đổi. Với lớp đang vận hành, migration lấy giá trị lớn hơn giữa 30 và số học viên đang tham gia. Khi đã gán phòng mặc định, giới hạn ghi danh là số nhỏ hơn giữa sĩ số tối đa của lớp và sức chứa phòng.

## Classroom → Assessment HTTP resilience

| Operation | Time budget | Retry |
|---|---|---|
| GET published test/practice-set detail | 10 seconds end to end, up to 3 seconds per transport attempt to receive response headers | Up to 2 additional attempts, exponential backoff starting at 150 ms plus 0–75 ms jitter |
| POST practice pool and draw | 10 seconds end to end | No retry. Draw can create a practice set. |
| POST internal Gradebook attempts | 15 seconds across batches of up to 500 users and 200 assignments | No retry. The query is read-only, but can be expensive. |

Transient transport errors, attempt timeouts and HTTP 408/500/502/503/504 contribute to a circuit. Each typed client shares its own circuit within one process and HttpClientFactory handler lifetime. Three consecutive transient attempts open it for 15 seconds, then one probe is allowed. Caller cancellation and responses such as 401, 403, 404 and 429 do not trigger retries. The Gateway does not add another retry layer. Both clients disable automatic redirects to avoid replaying a POST or forwarding credentials to a redirected host.

Only catalog 404 is treated as a missing source. Malformed success payloads and downstream failures return the existing `503 assessment_unavailable` error. Gradebook reads fail as a unit if any batch fails. Publication remains a visibility flag and does not calculate or persist score snapshots. Structured failure logs record the downstream name, operation, category, status and trace ID.

The Gradebook budget applies to one snapshot's attempt lookup. Admin reports may load multiple snapshots sequentially and retain caller cancellation across the report. A draw request that times out after Assessment commits can still have created a set; this client does not replay it.

## Assignment attempts and Gradebook eligibility (F01–F03)

### Teacher Space

The existing assignment create, update, list and detail contracts expose `maxAttempts`. A positive integer sets a limit. `null` means unlimited. Creation defaults to unlimited. On update, an omitted field preserves the existing limit, while explicit `null` removes it. Changing the limit does not reset usage or retroactively disqualify completed attempts. To change the assessment source of an assignment that has been published, create another assignment.

### Student Space

Use the existing assignment list at `GET /classroom/api/v1/classes/me/enrolled/{classId}/assignments`. Each item now includes `maxAttempts` and `hasSubmitted`. Use `hasSubmitted` for the submission indicator, even if grades have not been published. A completed eligible attempt can make `hasSubmitted` true while another attempt is still open. The list returns `503 assessment_unavailable` if submission eligibility cannot be loaded. Display a load error or retry state.

For one assignment, use `/classroom/api/v1/classes/me/enrolled/{classId}/assignments/{assignmentId}` as the base:

| Request | Response and behavior |
|---|---|
| `GET /attempts/status` | `{ "maxAttempts": 2, "usedAttempts": 1, "remainingAttempts": 1, "activeAttemptId": null, "canResume": false, "canStart": true }`. Unlimited limits and remaining counts are `null`. This endpoint reports usage and launch eligibility. |
| `POST /attempts` with an empty body | `{ "attemptId": "fb9042d8-3c9c-4d15-a8e9-05eb433ffc76" }`. Creates an assigned attempt or returns its existing resumable attempt. Returns `409 assignment_attempt_limit_reached` when a new attempt would exceed the limit. |
| `GET /launch-url` | Returns a link back to the assignment in Student Space. Existing buttons that used this link to start independent practice must switch to `POST /attempts`. |

A created attempt consumes one slot. Resume preserves the slot count. Abandoned and expired attempts can still consume slots. Use the returned `attemptId` for Assessment attempt detail, answer, submit and review APIs, and open the existing timed exam or practice UI for the returned mode. Attempt detail includes `assignmentId`. Independent test and practice entry points continue to use the existing Assessment APIs.

### Gradebook, published results and Admin reporting

Classroom sends assignment/source pairs in the existing internal Gradebook request. Each `sources` entry requires `assignmentId`, `kind` and `id`. Assessment responses carry `assignmentId` and `status`. Deploy the Classroom and Assessment contract changes together. The internal endpoint continues to require its service credential. A batch exceeding the 20,000-result limit fails as a unit instead of returning a partial grade calculation.

```json
{
  "userIds": ["522b7bd7-30a8-49a2-9ef6-b58e15251489"],
  "sources": [{
    "assignmentId": "dd0e7180-c8b4-4779-87f9-7c608728815e",
    "kind": "Test",
    "id": "fb9042d8-3c9c-4d15-a8e9-05eb433ffc76"
  }]
}
```

Teacher Gradebook, student progress and published results, Admin reports, exports and overdue reminders use the same eligibility rules. An attempt must belong to the student and exact assignment, match its assessment source and type, be completed with an end time, and start at or after the assignment opens. Highest score and earliest-submission tie-break remain in effect. Work after the due date still counts and is marked late. A cell with no eligible submission keeps the normal `NotStarted` or `Overdue` behavior with no score.

For frontend integration, use Gradebook cells and summaries directly for Teacher Space and Admin reports. In Student Space use `hasSubmitted` for submission, the attempt status API for available slots and resume, and published results for visible grades. Refresh the submission indicator after submitting. Never match a grade or submission by source ID or infer it from `usedAttempts`. The public Gradebook and report response shapes remain compatible.

### Historical impact

Pre-F01 and independent attempts with `AssignmentId = null` remain in Assessment history and are excluded from assignment grades. Publication stores a visibility flag. Existing publications continue to point to dynamically calculated grades, so a previously visible score can disappear or change if it depended on an attempt now excluded. Reports and exports reflect the same correction on the next read. F03 adds no schema migration, backfill or deletion. Historical reconciliation requires an approved policy and evidence of the original assignment association.

## File assignments, submission versions and closing (F09, F10, F12)

### Assignment setup and dates

The existing Classroom assignment create/update/detail/list APIs accept or return `closeAt`, and file assignments additionally use `maxScore`. Enum names are `Test`, `PracticeSet`, and `FileAssignment`. A file assignment has no Assessment source. Omit `sourceId` or send `null` for this type. `maxScore` defaults to 100 for file assignments and is reserved for F11. `maxAttempts` is the maximum submission count for file assignments. A positive integer sets the limit and `null` means unlimited. For updates, an omitted `maxAttempts` or `closeAt` preserves the existing setting. Explicit `null` clears it. Date strings should include an offset or use UTC.

Example for the existing teacher create API:

```json
{
  "title": "Reading worksheet",
  "instructions": "Complete the worksheet and submit your answers as PDF.",
  "kind": "FileAssignment",
  "availableFrom": "2027-01-10T02:00:00Z",
  "dueAt": "2027-01-17T02:00:00Z",
  "closeAt": "2027-01-18T02:00:00Z",
  "maxAttempts": 2,
  "maxScore": 20,
  "status": "Draft"
}
```

When present, `dueAt` must be after `availableFrom`. `closeAt` requires a due date and must be at or after it. Existing records start with `closeAt: null`. With no closing time, late work remains allowed. A close equal to the due time rejects all work at that instant. A later close permits late work until, but excluding, that instant. Student assignment list adds `availability` (`NotYetOpen`, `Open`, `Closed`) alongside `isOpen` and `hasSubmitted`. Closing does not change the publication state or overwrite a submitted status.

### File routes

Use these base paths through the gateway:

- Staff: `/classroom/api/v1/classes/{classId}/assignments/{assignmentId}`.
- Student: `/classroom/api/v1/classes/me/enrolled/{classId}/assignments/{assignmentId}`.

| Caller | Request relative to base | Contract |
|---|---|---|
| Staff | `POST /attachments` | Multipart field `file`. R2 upload and server confirmation occur in the same request. A successful response returns `{ id, fileName, contentType, sizeBytes }` and attaches the file to the assignment. All three assignment kinds support instructional attachments. |
| Staff, student | `GET /attachments` | Lists instructional file metadata. Staff may see drafts. Students must have an active enrollment and the assignment must be published. |
| Staff | `DELETE /attachments/{fileId}` | Unlinks an instructional file. Replacement is remove/upload. |
| Student | `POST /submission-files` | Multipart field `file`, one file per request. Returns confirmed pending file metadata. Uploading does not create a submission. |
| Student | `DELETE /submission-files/{fileId}` | Removes an owned pending upload. Submitted files are immutable through this endpoint. |
| Student | `POST /submissions` | JSON with a client-generated `requestId` GUID and 1–10 distinct `fileIds` previously confirmed for this assignment and learner. |
| Student | `GET /submissions` | Own history and usage. Returns `{ maxAttempts, usedAttempts, remainingAttempts, canSubmit, canUpload, status, versions, pendingFiles }`. The two actions report current policy and quota, and Submit additionally requires choosing pending files. |
| Staff | `GET /submissions?page=1&pageSize=25` | Paged active-student roster. Returns `{ items, page, pageSize, totalCount }`. Each item has `studentId`, `name`, `usedAttempts`, `lastSubmittedAt`, and `status`. |
| Staff | `GET /submissions/{studentId}` | All saved versions for a student on this assignment. |
| Staff, student | `GET /files/{fileId}/download` | Returns `{ url }` with a five-minute signed attachment URL. Authorization is checked before issuing the link. Staff can request instructional files and submitted work for classes they manage. A student can request instructional files and their own submitted files. Pending files are not downloadable. |

Example submission JSON:

```json
{
  "requestId": "51dfd121-faeb-4a1f-a2e9-ab15d213fe6a",
  "fileIds": ["28b7591b-3ae5-43a7-a20d-e27cd0da8773"]
}
```

A version response has `{ id, version, submittedAt, status, files }`. Creation consumes exactly one opportunity. To retry a request with an uncertain network outcome, resend the same token and file IDs. Reusing the token with different files returns `409 submission_request_conflict`. A retry of a previously committed request may return its existing version even after closing. For a new version, upload its files, send a fresh token, and retain every earlier version in the UI. Counts include versions only. The overall submission statuses are `NotSubmitted`, `Submitted`, `Late`, and `Overdue`. A closed assignment can show `Submitted` or `Late`.

Limits are 50 MiB per object, ten active instructional files, ten files per submitted version and twenty pending uploads per student/assignment. Supported formats include PDF, Office documents, common raster images and audio. Object paths and credentials are internal. Upload completion is confirmed server-side after the R2 write. Clients submit confirmed IDs, never raw storage keys. Removed pending/instructional objects are cleaned up best-effort. An interrupted upload/persistence sequence may require orphan cleanup. Submitted versions prevent normal assignment deletion and retain their files.

### Closing and Assessment behavior

For Test and Practice Set assignments, continue to use the F01/F02 `POST /attempts` and `GET /attempts/status`. The backend rejects start, resume and writes after closing. Independent practice keeps its original routes and lifecycle. Attempt operations re-read the Classroom policy over the authenticated internal route. Configuration uses the existing `InternalApi:Key` and Assessment's `Classroom:BaseUrl`. The service request is bounded and fails closed if policy cannot be read. Deploy both services together.

The effective work stop for a timed attempt is governed by the exam timer and assignment close. Closing has no answer grace period. Classroom close does not rewrite the Assessment document's original exam timer. The UI can display the earlier of that deadline and the latest `closeAt`. Teacher changes take effect at the next policy read and should trigger a Classroom refresh in the UI. Operations already admitted before a concurrent policy edit remain subject to the time obtained by their policy read.

The existing timed cleanup worker can finalize previously saved answers when the original exam timer qualifies the attempt for cleanup. If the assignment closed earlier, it uses the earlier effective timestamp for grading, bounded by the attempt start. This does not schedule an immediate auto-submit per assignment. Untimed Practice Set attempts lock at closing and follow the existing expiration/abandon lifecycle. Completed results and previously submitted file versions remain available under their normal read permissions.

### Errors and deferred grading

- `409 assignment_closed`: stop offering work actions. Refresh the assignment and retain read access.
- `409 assignment_not_open`: the assignment is not currently available for work.
- `invalid_assignment_window`: show the date validation message.
- `assignment_requires_file_submission` / `assignment_requires_assessment`: route to the correct assignment workflow.
- `409 assignment_submission_limit_reached`: display exhausted submissions. A concurrency conflict may require refreshing usage and retrying with the same token.
- `invalid_assignment_file`, `assignment_file_limit`, `assignment_file_not_found`: show file validation/access errors and retain other pending files.
- `503 assignment_policy_unavailable` from Assessment, or `503 assessment_unavailable` from a Classroom downstream call: show a retry state. Do not create a fallback independent attempt.

Published file assignments use the existing publication notification. A successful version sends one transactional notification to the current instructor. Overdue reminders recognize actual file submissions and skip assignments already closed when the scan runs. File work appears in submission history and the teacher roster. See F11 and F07 below for manual grading, feedback, and Gradebook integration. Preserve the existing custom UI, Teacher Space, Student Space and Admin report layouts when integrating these contracts later.

## Manual grading and private feedback (F11, F07)

### Staff grading and official selection

Use the existing staff assignment base `/classroom/api/v1/classes/{classId}/assignments/{assignmentId}`.

| Request | Contract |
|---|---|
| `GET /submissions?page=1&pageSize=25` | Existing roster adds `latestSubmissionId`, `latestIsGraded`, and `effectiveSubmissionId`. The latest version is ordered by submission version, including after resubmission. |
| `GET /submissions/{studentId}` | Existing version history adds `grade`. Each graded version has `{ score, gradedBy, gradedAt, feedback }`. Ungraded versions return `grade: null`. Feedback, when present, has `{ text, authorId, updatedAt }`. |
| `PUT /submissions/{studentId}/versions/{submissionId}/grade` | Saves one exact version. Returns `{ submission, effectiveSubmissionId, maxScore, isGradePublished }`. Staff can grade after closing. |

Example grade request:

```json
{
  "score": 16.5,
  "feedback": "Add more detail to your second answer.",
  "selectEffective": true
}
```

A score is required, including an explicit zero if earned. Scores are decimal with at most two decimal places and must be between 0 and the assignment's `maxScore`, inclusive. `maxScore` defaults to 100 and is locked after the first saved score to preserve the original scale. Omit `feedback` to preserve existing text or send `null` to clear it. Text has a 2,000-character limit. Timestamps are UTC.

Select an official submission by saving that version with `selectEffective: true`. This replaces the effective pointer and preserves grades on other versions. Leaving it false does not change the pointer. Grade history and latest submission are independent. A resubmission starts ungraded and does not replace an official result. The highest-score rule remains specific to Assessment.

### Publication and student visibility

Use the existing assignment Gradebook publish/unpublish actions for File Assignment and Full Test. Practice Set results still follow the immediate visibility rule. Publishing a File Assignment makes only each student's selected grade and its private feedback visible to that student. A student with submitted work and no selected grade keeps submission credit with a null score. Unpublication hides the grade and feedback while retaining them for staff.

A published effective file grade or selection must be unpublished before editing it. Teachers can continue grading non-effective versions privately while an official result is published. Changing published Full Test feedback also requires unpublication. Republish to make the revised official result visible.

Student `GET /submissions` adds `maxScore`, `isGradePublished`, and `effectiveSubmissionId`. Each item in `versions` has a nullable `grade`. Only the published official version carries it. The grading response and the signed download endpoint still enforce the original classroom and ownership rules.

For Test and Practice Set, the staff endpoint `GET|PUT /students/{studentId}/feedback` reads or replaces that student's private teacher note. PUT accepts `{ "text": "Review your time management." }`. Set `text` to null to clear it. Student `GET /feedback` under the student assignment base returns the caller's visible note or an empty response. Test feedback is gated by publication. Practice Set feedback becomes visible upon saving on a published assignment. These are assignment-level notes separate from Assessment explanations. File feedback is version-specific and returned with the grade.

### Gradebook and reports

File assignments are included in Gradebook, student result cells, progress trends, academic reports and class exports. For file cells use `submissionCount`, `latestSubmissionId`, `effectiveSubmissionId`, `gradingStatus`, `latestIsGraded` in staff views, `isLate`, `manualScore`, and `maxScore`. `attemptId` remains null for file grades. `Submitted` is a new cell status for a submission without an official score visible to the caller. Staff distinguish `Ungraded`, `GradedNotSelected`, `GradedUnpublished` and `Published`; students are shown `AwaitingResult` until their effective score is visible. Do not replace an assignment's open/closed state or its submission status with a grading state.

Gradebook averages use the existing percentage scale. Manual scores contribute `score / maxScore × 100` using existing rounding. Null scores are excluded and zero scores count. Submitted work counts toward completion, including late and ungraded work. Use the published result cell for official file scores and the submission endpoints for version detail. The class export uses normalized percentages, like other assignment types.

### Integration and errors

- `400 invalid_assignment_score` or `invalid_assignment_feedback`: show score range/precision or feedback length validation.
- `404 submission_not_found`: the supplied assignment, learner and version did not identify a submission.
- `409 assignment_grade_published`: unpublish before editing the official result.
- `409 assignment_max_score_locked`: the assignment has already been graded.
- `409 concurrency_conflict`: reload the grade, effective selection and publication state before saving again.

Publication reuses `GradePublished`. For File Assignment its audience is active learners with selected grades. The first immediately visible Practice Set note produces `AssignmentFeedbackPublished` for that learner. Notification records can include `navigationPath` such as `/my-classes/{classId}?assignmentId={assignmentId}`, with the existing class ID in `relatedEntityId`. Use the path to open the specified assignment. Notification payloads do not carry grades or feedback text. Deploy the Notification consumer with Classroom so it recognizes the new event and path.

For future frontend work, show latest and official version independently, offer selection while unpublished, keep private grade editing in Teacher Space, then surface only the published grade/feedback in Student Space. Continue using the existing attempt and submission usage fields for limits.
