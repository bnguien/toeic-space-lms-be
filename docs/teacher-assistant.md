# Trợ lý AI cho giáo viên — relay, token ủy quyền và allowlist

Giáo viên chat tiếng Việt trong LMS. SeasonedAgents (SA) hiểu yêu cầu và thao tác trong LMS thay giáo viên. Mọi thao
tác ghi đều cần giáo viên xác nhận trên SA trước khi chạy. Hợp đồng giữa hai hệ thống là
`teacher-assistant-contract.md` (§1–§4). Tài liệu này mô tả phía LMS.

## Luồng

```
FE (widget giáo viên) ──JWT giáo viên──▶ Identity /api/v1/teacher/assistant/*
Identity ──X-Hv-Client-Key + X-Hv-Acting-*: teacher──▶ SA (reception, task, approval)
SA McpHub ──X-Agent-Key + X-On-Behalf-Of/-Role: teacher──▶ Identity /api/v1/agent/token  → token agent.act (≤ 5 phút)
SA McpHub ──Bearer agent.act──▶ Gateway → Classroom/Assessment/... (GET, hoặc ghi nằm trong allowlist)
```

1. FE gửi `POST messages` với `text` và `context` lấy từ route hiện tại.
2. Identity lấy giáo viên từ `sub` của token, gửi sang SA với `X-Hv-Acting-Role: teacher`, rồi trả nguyên kết quả của SA:
   một task id, `route: "clarify"` kèm `question` và `options[]`, hoặc câu trả lời ngay.
3. FE poll `GET tasks/{id}` và `GET approvals`. Giáo viên bấm **Xác nhận** hoặc **Huỷ**, FE gọi `POST approvals/{id}/decide`.
4. Khi chạy tool, McpHub đổi khóa agent lấy token ủy quyền của đúng giáo viên đó rồi gọi API LMS như giáo viên.

## Endpoint (Identity, qua gateway thêm tiền tố `/identity`)

| Endpoint | Body | Ghi chú |
|---|---|---|
| `POST api/v1/teacher/assistant/messages` | `{ text, context: { path, classId?, assignmentId?, sessionId?, studentId? } }` | `text` 1–2000 ký tự, bỏ ký tự điều khiển. Body tối đa 16 KB |
| `GET api/v1/teacher/assistant/tasks/{id}` | — | `id` dạng `[A-Za-z0-9_:-]{1,64}` |
| `GET api/v1/teacher/assistant/approvals` | — | Chỉ xác nhận đang chờ của giáo viên này (SA lọc theo acting user) |
| `POST api/v1/teacher/assistant/approvals/{id}/decide` | `{ decision: "approve" \| "reject" }` | Identity gửi SA `{ approved, decision }` |
| `POST api/v1/agent/token` | header `X-Agent-Key`, `X-On-Behalf-Of`, `X-On-Behalf-Role` | `teacher` → agent.act; không có hoặc `admin` → agent.read như cũ |

- Policy `identity.assistant.teacher`: role **Teacher**, token thường. Token có claim `scope` (token agent) bị từ chối.
- Rate limit `assistant-teacher`: 90 request/phút cho mỗi giáo viên. Admin vẫn dùng `assistant` 120/phút.
- `POST /api/v1/agent/token` (SA đổi token cho từng giáo viên, token sống tối đa 5 phút): policy riêng `agent-token`
  300/phút/IP, không còn dùng chung giới hạn đăng nhập 5/phút (trước đây chỉ 5 giáo viên/phút lấy được token).
- Gateway: mọi lệnh của SA đi từ cùng một máy nên giới hạn 300/phút/IP sẽ bị mọi giáo viên dùng chung. Request mang
  token agent.act **đã xác minh chữ ký** (Jwt:PublicKey, issuer, audience, hạn) được tính theo `sub` (giáo viên):
  `GATEWAY_AGENT_PERMIT_PER_TEACHER` (120/phút), cộng chặn tổng `GATEWAY_AGENT_PERMIT_PER_ADDRESS` (3000/phút/địa chỉ).
  Token giả, hết hạn hay không phải agent.act vẫn tính theo IP. Tắt: `GatewayRateLimit__AgentPartition=false`.
- Body gửi SA: `{ text, context: { lane: "teacher", lms: { … } }, render: ["chart", "stat"] }`.
  `lms` chỉ giữ khóa đã biết. `path` phải là route `/teacher/...`, không có query hoặc fragment. Id phải là GUID
  (chuẩn hóa) hoặc dạng `[A-Za-z0-9_:-]{1,64}`. Giá trị sai bị bỏ đi chứ không chuyển tiếp.

## Token ủy quyền (`X-On-Behalf-Role: teacher`)

- `X-On-Behalf-Of` phải là user id (GUID). Tài khoản phải tồn tại, chưa xóa, đã xác thực email, `Active`, role
  `Teacher`. Không đạt thì trả 403, cùng một câu trả lời cho mọi trường hợp.
- Claim: `sub` = giáo viên, `role` = `Teacher`, `scope` = `agent.act`, `act` = `{ "sub": AgentAccess:SubjectId }`,
  `typ` = `at+jwt`, ES256. Thời hạn `AgentAccess:ActTokenLifetime`, mặc định và tối đa 5 phút.
- Luồng admin không đổi: role Admin, `scope=agent.read`, `act` là chuỗi audit, chỉ GET/HEAD.

## Kiểm soát trong mọi service (BuildingBlocks.Security)

`AddToeicSpaceJwtAuthentication` gắn `AgentAccessGuard` vào `OnTokenValidated`, nên service nào dùng validation chung
cũng áp dụng mà không phải sửa `Program.cs`.

| Token | GET/HEAD | Ghi khác |
|---|---|---|
| `agent.read` | Được | 401 (như cũ) |
| `agent.act` | Được, theo quyền giáo viên | Chỉ khi `(METHOD, route template)` nằm trong `AgentAccess:ActAllowlist`. Ngoài ra 403 `agent_action_not_allowed` |
| `agent.act` vào SignalR hub | 403 `agent_action_not_allowed` | 403 |

- So khớp theo route template của endpoint đã chọn (`RoutePattern.RawText`), không theo URL thô.
- `DELETE` không bao giờ được phép, kể cả khi có trong cấu hình.
- Lỗi theo dạng chuẩn của service: `application/problem+json` với `status`, `title`, `detail`, `instance`, `code`.
- Mọi lần ghi bằng agent.act đều ghi log (category `ToeicSpace.Security.AgentAccess`) kèm method, route, `act.sub` và `sub`.
  Lần bị từ chối ghi log mức Warning.
- Token vẫn là giáo viên, nên policy, `ClassAccessService` và các kiểm tra lớp chạy như bình thường. Agent không thể
  vượt quyền của giáo viên.
- Endpoint `[AllowAnonymous]` không cần token. Nếu bị từ chối ở đó, request chạy như ẩn danh, không mang quyền giáo viên.

### Allowlist (seed trong `Classroom.API/appsettings.json` và `Assessment.API/appsettings.json`)

| # | Thao tác | Method · route template |
|---|---|---|
| W1 | Tạo bài tập | `POST api/v1/classes/{classId:guid}/assignments` |
| W2 | Sửa bài tập | `PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}` |
| W3 | Phát hành hoặc đóng bài tập | `PATCH api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/status` |
| W4 | Đăng thông báo lớp | `POST api/v1/classes/{classId:guid}/posts` |
| W5 | Chấm một phiên bản bài nộp | `PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/submissions/{studentId:guid}/versions/{submissionId:guid}/grade` |
| W6 | Nhận xét học viên | `PUT api/v1/classes/{classId:guid}/assignments/{assignmentId:guid}/students/{studentId:guid}/feedback` |
| W7 | Điểm danh một học viên | `PUT api/v1/class-sessions/{sessionId:guid}/attendance/{studentId:guid}` |
| W8 | Mở Meet tức thì | `POST api/v1/classes/{classId:guid}/meetings/instant` |
| W9 | Công bố điểm bài tập | `PUT api/v1/classes/{classId:guid}/gradebook/assignments/{assignmentId:guid}/publication` |
| W10 | Tạo buổi học (buổi bù) | `POST api/v1/class-sessions` |
| W11 | Huỷ buổi học | `POST api/v1/class-sessions/{id:guid}/cancel` |
| W12 | Tạo tài liệu (dạng link, file phải tải lên qua UI trước) | `POST api/v1/classes/{classId:guid}/materials` |
| W13 | Hoàn thành buổi học | `POST api/v1/class-sessions/{id:guid}/complete` |
| W14 | Mở (hoặc lấy) cuộc trò chuyện | `POST api/v1/messaging/conversations` |
| W14 | Gửi tin nhắn riêng | `POST api/v1/messaging/conversations/{conversationId:guid}/messages` |
| W15 | Tạo bộ luyện tập (Assessment) | `POST api/v1/practice-sets` |
| W1↓ | Classroom gọi xuống Assessment bằng chính token giáo viên khi tạo bài luyện tập (W1) và khi đọc `practice-pool` | `POST api/v1/practice-sets/pool` (chỉ đọc), `POST api/v1/practice-sets/draws` |

W1–W14 ở Classroom, W15 và hai mục W1↓ ở Assessment (thiếu W1↓ thì giao bài luyện tập bằng trợ lý trả 403 `downstream_authorization`). Hai mục W14 thuộc MessagingController của nhánh
`feat/teacher-student-messaging`: đã có trong cấu hình, test chỉ đối chiếu endpoint khi controller đã được merge. API tải file
(`.../materials/uploads`) và điểm danh hàng loạt (`PUT .../attendance`) không nằm trong allowlist.

Các service khác không có cấu hình này nên từ chối mọi thao tác ghi bằng agent.act. Test `AgentActAllowlistTests`
(Classroom và Assessment) kiểm tra mỗi mục khớp đúng một endpoint và endpoint đó cho role Teacher.

### Idempotency-Key

Classroom và Assessment gọi `UseAgentIdempotency()` sau `UseAuthorization()`. Chỉ áp dụng cho lệnh ghi bằng token
agent.act có header `Idempotency-Key` (8–128 ký tự `[A-Za-z0-9_.:-]`):

- Khóa lưu theo giáo viên (`sub`), method, route template và key. Phản hồi 2xx đầu tiên được nhớ trong
  `AgentAccess:IdempotencyTtl` (mặc định 1 giờ, tối đa 1 ngày). Lần gọi lặp lại nhận đúng phản hồi đó kèm header
  `Idempotent-Replayed: true`, không chạy lại lệnh ghi.
- Cùng key nhưng body khác: 422 `idempotency_key_reused`. Lần đầu còn đang chạy: 409 `idempotency_in_progress`.
  Key sai định dạng: 400 `invalid_idempotency_key`.
- Phản hồi lỗi (không phải 2xx) không được nhớ, nên có thể gọi lại với cùng key.
- Nơi lưu là `IDistributedCache`. Assessment dùng Redis khi có `ConnectionStrings:Redis`. Classroom chưa đăng ký
  Redis cache nên dùng bộ nhớ trong tiến trình: đủ cho một instance, nếu chạy nhiều instance thì cần đăng ký Redis.
  Kiểm tra "đang chạy" chỉ trong một instance.
- Không có header thì không dedupe (không bắt buộc).

Ghi đè bằng biến môi trường theo chỉ số: `AgentAccess__ActAllowlist__0`, `__1`, … Mảng cấu hình .NET gộp theo chỉ số,
nên khi ghi đè hãy ghi đủ cả danh sách.

W4 dùng ClassPostsController, hiện chỉ bật trong Development và Testing. Gateway cũng chặn `classes/{id}/posts` và
`/classroom/hubs/classroom` ở môi trường khác (`classroomPreview`).

## Cấu hình (chỉ tên khóa)

| Service | Khóa |
|---|---|
| Identity | `AgentAccess:KeySha256`, `AgentAccess:SubjectId`, `AgentAccess:TokenLifetime`, `AgentAccess:ActTokenLifetime` |
| Identity | `SeasonedAgents:BaseUrl`, `SeasonedAgents:ClientKey`, `SeasonedAgents:TeacherPathPrefix` (mặc định `teacher/`) |
| Mọi service validate token | `AgentAccess:ActAllowlist` (mảng `"METHOD template"`), `AgentAccess:IdempotencyTtl` |
| FE | `VITE_TEACHER_ASSISTANT` (`true` để hiện widget) |

Giá trị thật để trong user-secrets hoặc biến môi trường, không commit.

## Phía SA cần có

- Khóa tích hợp của org `ORG-TOEIC` với role giới hạn cho phép acting role `teacher`.
- SA mở cửa riêng cho giáo viên: `POST teacher/messages`, `GET teacher/tasks/{id}`, `GET teacher/approvals`, `POST teacher/approvals/{id}/decide` (đổi tiền tố bằng `SeasonedAgents:TeacherPathPrefix`).
- `GET tasks/{id}`, `GET approvals`, `POST approvals/{id}/decide` lọc theo `X-Hv-Acting-User`.
- McpHub giữ khóa agent trong vault (LMS chỉ lưu SHA-256), xin token với `X-On-Behalf-Role: teacher` cho mỗi lần chạy tool.

## Khối `[[changes:]]` (SA gắn vào câu trả lời sau mỗi thao tác ghi đã thực hiện)

```
[[changes:{"changes":[{"entity":"assignment","action":"created","id":"<guid>","classId":"<guid>","link":"/teacher/classes?class=<guid>&view=assignments"}]}]]
```

- `entity`: `assignment`, `assignment_status`, `post`, `submission_grade`, `feedback`, `attendance`, `meeting`, `gradebook_publication`, `session`, `material`, `message`, `practice_set`.
- `action`: `created`, `updated`, `published`, `cancelled`, `completed`, `sent`.
- `link` chỉ nhận đường dẫn `/teacher/...` (link khác bị bỏ). Nên gửi `classId` để FE chỉ làm mới dữ liệu của lớp đó.
- FE không hiện khối này dưới dạng chữ. FE hiện danh sách "Đã thực hiện", làm mới ngay các trang đang mở (react-query và sự kiện `teacherDataChanged`), và chỉ hiện nút "Mở" khi `link` không phải trang giáo viên đang xem. FE không tự chuyển trang.
