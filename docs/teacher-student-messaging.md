# Tin nhắn giáo viên ↔ học viên

Nhắn tin riêng 1-1 giữa giáo viên và học viên của cùng lớp. Tính năng nằm trong **Classroom Service** vì quan hệ giáo viên/học viên (`ClassInstructors`, `ClassEnrollments`) và hạ tầng SignalR (Task 3 của Classroom Posts) đã ở đây, nên kiểm tra quyền là một truy vấn cục bộ, không cần gọi service khác hay đồng bộ thêm read model.

Khác Classroom Posts, tính năng **bật ở mọi môi trường, kể cả Production**: REST nằm dưới `/api/v1/messaging` (không thuộc `/classes/{id}/posts`) và realtime dùng hub riêng `/hubs/messages` (không phải `/hubs/classroom`). Cổng preview của Gateway (`classroomPreview` trong `ApiGateways/ToeicSpace.ApiGateway/Program.cs`) và `PostPreviewConvention` không chạm tới hai đường dẫn này; không đường dẫn nào chứa đoạn `internal`.

## Phạm vi mã nguồn

Các đường dẫn dưới đây nằm trong `src/Services/Classroom/ToeicSpace.Classroom.*`.

| Khu vực | Tệp |
|---|---|
| Domain | Entities/Conversation.cs, ConversationParticipant.cs, Message.cs |
| Application | Services/MessagingAccess.cs, DTOs/Messaging/MessagingDtos.cs, Interfaces/Repositories/IMessagingRepository.cs, Interfaces/Services/IMessagingRealtime.cs, Features/Messaging (3 command, 5 query, mỗi thư mục có request, handler, validator nếu cần) |
| Infrastructure | Persistence/Configurations/Conversation*.cs, MessageConfiguration.cs, Repositories/MessagingRepository.cs, migration `20261215133912_AddTeacherStudentMessaging` |
| API | Controllers/MessagingController.cs, Contracts/Messaging/, Hubs/MessagingHub.cs, MessagingRealtime.cs, MessagingHubExtensions.cs, Security/AuthorizationPolicies.cs (`classroom.messaging.access`), Program.cs |
| Tests | tests/Services/Classroom/ToeicSpace.Classroom.Tests: MessagingTests.cs (handler, quyền, phân trang, chưa đọc, SQLite cho tranh chấp số thứ tự), MessagingHubTests.cs (Kestrel + WebSocket thật ở Production) |

## Dữ liệu

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `Conversations` | `PairKey` (unique), `CreatedBy`, `CreatedAt`, `LastMessageAt`, `LastSequence`, `Version` | Một cuộc trò chuyện cho mỗi cặp. `PairKey` = hai user id theo thứ tự cố định, nên get-or-create đồng thời không tạo bản thứ hai. `Version` là concurrency token |
| `ConversationParticipants` | khóa (`ConversationId`, `UserId`), `Role` (`Teacher`/`Student`), `JoinedAt`, `LastReadAt` | Index `UserId`. `LastReadAt` = `CreatedAt` của tin mới nhất đã đọc |
| `Messages` | `ConversationId`, `SenderId`, `Content` (`longtext`, bản mã hóa), `Sequence`, `CreatedAt` | Unique (`ConversationId`, `Sequence`) làm con trỏ trang; index (`ConversationId`, `CreatedAt`) cho đếm chưa đọc |

Gửi tin tăng `LastSequence` và đổi `Version` trong cùng một `SaveChanges`. Hai người gửi cùng lúc: bên thua gặp xung đột concurrency, repository đọc lại cuộc trò chuyện và thử lại (tối đa 3 lần), nên số thứ tự luôn liên tục. `CreatedAt` không bao giờ lùi trong một cuộc trò chuyện (cắt xuống micro giây như `datetime(6)` của MySQL).

## Quyền

Chỉ tin danh tính trong JWT (`ClassroomActor`). Mọi id người hoặc cuộc trò chuyện từ client đều được kiểm tra lại.

1. Policy `classroom.messaging.access`: role `Teacher` hoặc `User`. Admin bị 403.
2. Cặp hợp lệ (`MessagingAccess.EnsurePairAsync`, truy vấn `MessagingRepository.CanPairAsync`): giáo viên đang được phân công (`UnassignedAt` null, như `ClassAccessService.EnsureStaffAsync`) và học viên ghi danh đang hoạt động (như `EnrollmentRepository.HasActiveAsync`) **trong cùng một lớp chưa xóa**. Giáo viên nhắn mọi học viên của lớp mình dạy; học viên nhắn giáo viên của lớp mình học. Giáo viên ↔ giáo viên, học viên ↔ học viên, tự nhắn mình, id lạ: 403 `forbidden_message`. `ClassAccessService` kiểm tra theo một lớp cho trước, còn tin nhắn kiểm tra theo cặp trên mọi lớp, nên dùng cùng điều kiện trong một truy vấn join.
3. Đọc, gửi, đánh dấu đã đọc một cuộc trò chuyện yêu cầu là thành viên; người ngoài nhận 404 `conversation_not_found` để không lộ id.
4. Gửi tin kiểm tra lại cặp ở mỗi lần gửi. Khi quan hệ kết thúc (rút khỏi lớp, bỏ phân công, xóa lớp) lịch sử vẫn đọc được, gửi mới bị 403 và `canSend = false` trong danh sách.

## API (qua Gateway, tiền tố `/classroom`)

| Method | Route | Kết quả |
|---|---|---|
| GET | `/api/v1/messaging/conversations` | `ConversationDto[]`, hoạt động mới nhất trước. Cuộc trò chuyện chưa có tin chỉ hiện với người tạo |
| POST | `/api/v1/messaging/conversations` | Body `{ userId }`. Get-or-create, trả `ConversationDto` |
| GET | `/api/v1/messaging/conversations/{id}` | `ConversationDto` (cả cuộc trò chuyện rỗng do bên kia mở, dùng cho deep link) |
| GET | `/api/v1/messaging/conversations/{id}/messages?before={sequence}&limit=30` | `MessagePageDto { items, hasMore, nextBefore, counterpartLastReadAt }`. `items` cũ trước, mới sau. Trang cũ hơn: truyền `nextBefore` làm `before`. `limit` 1-100 |
| POST | `/api/v1/messaging/conversations/{id}/messages` | Body `{ content }`. Cắt khoảng trắng hai đầu, không rỗng, ≤ 2000 ký tự, không ký tự điều khiển (trừ tab, xuống dòng). 201 `MessageDto` |
| PUT | `/api/v1/messaging/conversations/{id}/read` | 204. Đánh dấu đã đọc tới tin mới nhất đang lưu (không dùng "bây giờ"), idempotent |
| GET | `/api/v1/messaging/contacts` | `MessagingContactDto[] { id, name, avatarUrl, role, classes, conversationId }`: những người được phép nhắn |
| GET | `/api/v1/messaging/unread` | `{ conversations, messages }` cho badge navbar |

`ConversationDto = { id, counterpart { id, name, avatarUrl, role }, lastMessage, unreadCount, lastReadAt, counterpartLastReadAt, canSend, createdAt, updatedAt }`. `MessageDto = { id, conversationId, senderId, content, sequence, createdAt }`. Tên lấy từ read model Teacher/Student; chưa đồng bộ thì `"Unknown"` như Posts.

### Lỗi

Dạng ProblemDetails của Classroom (`code` trong extensions, `errors` theo tham số khi `validation_error`).

| HTTP | `code` | Khi nào |
|---|---|---|
| 400 | `validation_error` | Tin rỗng hoặc chỉ khoảng trắng, quá 2000 ký tự, ký tự điều khiển, `userId` rỗng, `limit`/`before` sai |
| 403 | `forbidden_message` | Cặp không chung lớp, Admin, tự nhắn mình, quan hệ đã kết thúc khi gửi |
| 404 | `conversation_not_found` | Không phải thành viên hoặc không tồn tại |
| 429 | `rate_limited` | Gửi tin hoặc mở cuộc trò chuyện quá nhanh; có header `Retry-After` (giây) |

## Realtime: MessagingHub

- Classroom: `/hubs/messages`; qua Gateway: `/classroom/hubs/messages` (route `classroom-route` sẵn có, WebSockets, LongPolling dự phòng). Map ở mọi môi trường.
- JWT như ClassroomHub: header `Authorization`, hoặc `access_token` trên query chỉ với đúng đường dẫn hub (bị xóa khỏi request sau khi đọc). Hook JWT được nối tiếp (`PostConfigure`) sau hook của ClassroomHub. Token `agent.read` bị từ chối.
- Không có phương thức client → server và không cần join: mỗi kết nối gắn với `sub` của token, server chỉ gửi cho kết nối của thành viên cuộc trò chuyện.

| Sự kiện | Payload `MessagingChange` | Người nhận |
|---|---|---|
| `MessageCreated` | `{ eventId (= message id), conversationId, actorId, occurredAt, message: MessageDto }` | Hai thành viên (cả các tab khác của người gửi) |
| `ConversationRead` | `{ eventId, conversationId, actorId (người đọc), occurredAt (= LastReadAt mới), message: null }` | Hai thành viên |

Sự kiện phát sau khi `SaveChanges` thành công (handler không mở giao dịch ngoài). Lỗi SignalR/Redis chỉ ghi log Warning, không làm hỏng request. `MessageCreated` mang nội dung vì thành viên của một cuộc trò chuyện không đổi và luôn được đọc lịch sử; REST vẫn là nguồn chuẩn khi kết nối lại.

Nhiều instance: cùng cấu hình với ClassroomHub (`SignalR:Mode = SingleInstance` mặc định, hoặc `Redis` với `SignalR:ChannelPrefix`, kênh `{prefix}:classroom:messages`).

## Mã hóa nội dung khi lưu

- AES-256-GCM ở tầng ứng dụng (`Infrastructure/Security/MessageEncryption.cs`: `IMessageCipher`, `AesGcmMessageCipher`). Repository mã hóa trong `AppendAsync` và giải mã ở mọi đường đọc (trang tin nhắn, tin cuối trong danh sách cuộc trò chuyện, sự kiện realtime). Không có bản sao nội dung nào khác (tin cuối được đọc từ chính bảng `Messages`).
- Định dạng cột: `v1:<keyId>:<base64(nonce 12 byte | ciphertext | tag 16 byte)>`. Nonce ngẫu nhiên 96 bit cho mỗi tin. Associated data = `conversationId:sequence`, nên chép bản mã sang dòng hoặc cuộc trò chuyện khác sẽ không giải mã được.
- Giới hạn 2000 ký tự kiểm tra trên văn bản gốc trước khi mã hóa; cột là `longtext`.
- Không giải mã được (dữ liệu bị sửa, khóa không còn): nội dung trả về là `[Không giải mã được tin nhắn]`, danh sách vẫn hiển thị; log Warning chỉ ghi id tin nhắn và key id.

### Khóa

| Cấu hình | Biến `.env` / Compose | Ghi chú |
|---|---|---|
| `Messaging:Encryption:ActiveKeyId` | `MESSAGING_ENCRYPTION_ACTIVE_KEY_ID` | Khóa dùng cho tin mới |
| `Messaging:Encryption:Keys:<id>` | (appsettings / biến `Messaging__Encryption__Keys__<id>`) | Base64 của 32 byte |
| `Messaging:Encryption:KeyRing` | `MESSAGING_ENCRYPTION_KEYS` | `id=base64,id2=base64`, gộp với `Keys` (Compose không đặt được tên biến theo key id) |

- Tạo khóa: `openssl rand -base64 32`. Không commit khóa thật.
- Khởi động kiểm tra khóa (`ValidateOnStart`): thiếu `ActiveKeyId`, khóa active không có, không phải Base64, khác 32 byte, hoặc là khóa dev công khai ngoài Development/Testing thì service dừng ngay. Thông báo lỗi không chứa giá trị khóa.
- Development: `appsettings.Development.json` có khóa `dev-only` (công khai, chỉ cho máy dev). Compose mặc định `ActiveKeyId = dev-only` khi biến để trống; ở môi trường khác khóa này không tồn tại hoặc bị từ chối nên service không khởi động.
- Xoay khóa: thêm khóa mới vào `MESSAGING_ENCRYPTION_KEYS`, đổi `MESSAGING_ENCRYPTION_ACTIVE_KEY_ID`, giữ khóa cũ để đọc tin cũ (mỗi tin ghi key id của nó). Bỏ khóa cũ chỉ khi chấp nhận tin cũ hiện placeholder.

## Bảo mật

| Lớp | Biện pháp | Kiểm chứng |
|---|---|---|
| Lưu trữ | AES-256-GCM, AAD theo dòng, nhiều khóa, kiểm tra khóa khi khởi động | `MessageEncryptionTests` (round-trip, sửa dữ liệu, AAD, xoay khóa, Production thiếu/sai khóa), `MessageEncryptionStorageTests` (đọc cột thô SQLite và cả file DB: không có văn bản gốc; dòng bị tráo/sửa/khóa lạ hiện placeholder, log không có nội dung) |
| Quyền (IDOR) | Mọi id cuộc trò chuyện kiểm tra theo `sub` của token; người ngoài nhận 404 giống id không tồn tại; quan hệ lớp kiểm tra lại khi gửi | `MessagingTests.Only_participants_reach_a_conversation` (4 endpoint theo id × id của người khác và id ngẫu nhiên; không đổi dữ liệu, không phát sự kiện) |
| Giới hạn tần suất | Theo user id từ token: gửi 20 tin / 10 giây và 300 / giờ; mở cuộc trò chuyện 10 / phút và 100 / giờ (`Messaging:RateLimits`). 429 `rate_limited` dạng ProblemDetails, `Retry-After`. Trạng thái theo từng instance; Gateway vẫn giới hạn 300 request / phút / IP phía trước | `MessagingSecurityTests` |
| Log, lỗi | Không log nội dung hay bản mã; lỗi validation chỉ trả thông điệp cố định; không bật `EnableSensitiveDataLogging`; Gateway và Classroom không có middleware log body | `MessagingSecurityTests.Rejected_messages_never_echo_their_content`, test log ở `MessageEncryptionStorageTests` |
| Hub | Chỉ Teacher/User; `access_token` trên query chỉ nhận ở đúng `/hubs/messages` (không ở negotiate hay API); token `agent.read` bị từ chối; không có phương thức client → server; nhóm theo `sub` của token | `MessagingHubTests` (401/403, gọi `MessageCreated`/`ConversationRead`/`SendMessage` từ client bị từ chối, người ngoài không nhận sự kiện) |
| Frontend | Nội dung hiển thị dạng text (không `dangerouslySetInnerHTML`, không tự tạo link); không `console.*` nội dung; không lưu bản nháp vào storage | `tests/messaging.test.mjs` |
| Gateway | Route `classroom-route` sẵn có proxy WebSocket; CORS cho phép `X-SignalR-User-Agent`; kết nối lại của hub tốn 2 request (negotiate + connect), thấp hơn nhiều so với 300 / phút / IP | Chạy thật qua Gateway (xem Kiểm tra) |

## Frontend (toeic-space-lms-fe)

Module `src/modules/messaging`: tab **Tin nhắn** có badge số cuộc trò chuyện chưa đọc trên navbar giáo viên (`/teacher/messages`) và học viên (`/my-classes/messages`). `?c=<conversationId>` mở cuộc trò chuyện, `?with=<userId>` mở hoặc tạo cuộc trò chuyện với người đó. Mất kết nối realtime thì badge và cuộc trò chuyện đang mở đọc lại REST mỗi 30 giây.

## Kiểm tra

- `dotnet test tests/Services/Classroom/ToeicSpace.Classroom.Tests` (InMemory, SQLite file, Kestrel thật). Migration được sinh bằng `dotnet ef migrations add AddTeacherStudentMessaging --context ClassroomDbContext --project src/Services/Classroom/ToeicSpace.Classroom.Infrastructure --startup-project src/Services/Classroom/ToeicSpace.Classroom.Infrastructure --output-dir Persistence/Migrations` (biến `ConnectionStrings__ClassroomDatabase` chỉ cần có giá trị, không kết nối DB).
- Đã chạy thật (Docker, `ASPNETCORE_ENVIRONMENT=Development`): migration áp trên MySQL 8.4 (`Content longtext`), hai trình duyệt giáo viên / học viên qua Vite → Gateway 15050 → Classroom: tạo cuộc trò chuyện, realtime hai chiều qua hub, "Đã xem", badge, gửi lỗi + "Gửi lại", tải tin cũ giữ vị trí cuộn, 429 `rate_limited` qua Gateway, 404 cho id lạ, dòng MySQL chỉ có `v1:dev-only:...`, log container không có nội dung tin nhắn.
- Chưa kiểm chứng: Redis backplane với nhiều instance Classroom.
