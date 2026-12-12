# Classroom Posts — API, tích hợp LMS và thông báo

Chỉ bật trong Development và Testing. MVC loại ClassPostsController khỏi danh sách route ở các môi trường khác, kể cả Production. Task 2 bổ sung bài tự động và thông báo cá nhân qua NotificationHub hiện có. Task 3 bổ sung ClassroomHub để đồng bộ thời gian thực với cùng điều kiện bật tính năng. Chưa triển khai frontend.

## Phạm vi mã nguồn

Các đường dẫn Classroom dưới đây nằm trong `src/Services/Classroom/ToeicSpace.Classroom.*`.

| Khu vực | Tệp mới hoặc thay đổi |
|---|---|
| Domain | Entities/ClassPost.cs, ClassPostReply.cs, ClassPostReaction.cs, ClassPostAttachment.cs |
| Application | Services/PostAccess.cs, Services/PostRules.cs và 17 thư mục use case tại Features/Posts/Commands và Features/Posts/Queries. Mỗi thư mục có request, handler, validator riêng. DTOs/Posts/PostDto.cs, Interfaces/Repositories/IPostRepository.cs và DependencyInjection.cs |
| Quy tắc tệp | Services/ClassroomFileTypes.cs tách bảng MIME từ AssignmentWorkService.cs. Assignment giữ nguyên chính sách cũ |
| Infrastructure | Persistence/ClassroomDbContext.cs, bốn cấu hình ClassPost*Configuration.cs, Repositories/PostRepository.cs, migration và snapshot, Services/Posts/PostAttachmentCleanupJob.cs, DependencyInjection.cs |
| API | Controllers/ClassPostsController.cs, Contracts/Posts/, Security/AuthorizationPolicies.cs, Security/PostPreviewConvention.cs, Program.cs |
| Gateway | src/ApiGateways/ToeicSpace.ApiGateway/Program.cs nâng giới hạn riêng cho POST tải tệp. Giữ route YARP hiện có |
| Tests | tests/Services/Classroom/ToeicSpace.Classroom.Tests gồm ClassPostsTests.cs, ClassPostsRoutingTests.cs, ClassPostsMySqlTests.cs và FunctionalAuthorizationTests.cs |

## Quyền truy cập

Dùng Bearer JWT. Posts và Materials gọi chung `API/Security/ClassroomActorExtensions.cs` và truyền `Application/Common/Authorization/ClassroomActor.cs` tường minh qua MediatR. Subject thiếu, sai định dạng hoặc bằng Guid.Empty bị từ chối với 401 invalid_subject khi vào helper. Materials trước đây chấp nhận Guid.Empty. Giới hạn tên và kích thước tệp dùng chung qua ClassroomFileTypes, còn danh sách MIME và đuôi tệp Posts vẫn kiểm tra riêng.

Lấy ID từ subject của token. Học viên mang role **User**. Mọi thao tác kiểm tra lớp chưa bị xóa. Teacher phải còn phân công, User phải có enrollment Active và WithdrawnAt null. Admin dùng phạm vi của ClassAccessService. Post phải thuộc lớp trên URL, phản hồi và tệp phải thuộc đúng bài.

| Thao tác | Admin | Teacher phụ trách | User đang học |
|---|---|---|---|
| Xem, thả hoặc bỏ tim, tải tệp, đăng Discussion | Có | Có | Có |
| Đăng Announcement, ghim, khóa hoặc mở phản hồi | Có | Có | Không |
| Sửa bài thủ công, gỡ từng tệp | Chính chủ | Chính chủ | Discussion của mình |
| Sửa phản hồi | Chính chủ | Chính chủ | Chính chủ |
| Xóa bài hoặc phản hồi | Cả lớp | Cả lớp | Của mình |
| Phản hồi mới | Khi mở | Khi mở | Khi mở |

Khóa phản hồi vẫn cho đọc, sửa phản hồi của mình và xóa theo quyền. Chỉ có một cấp phản hồi. Không nhận nội dung HTML. Client hiển thị chuỗi dưới dạng text, không chèn vào innerHTML.

### Quyền trên lớp đã xóa mềm

Cả 9 thao tác Materials kiểm tra quyền trước khi đọc dữ liệu, ghi thay đổi hoặc yêu cầu R2. Admin và Teacher qua EnsureStaffAsync. Học viên được kiểm tra lớp còn tồn tại trước EnsureStudentAsync. Lớp đã xóa trả 404 class_not_found ở Application, kể cả khi phân công hoặc enrollment vẫn còn. Policy API có thể trả 403 trước khi chuyển thao tác quản lý của học viên vào Application. Với lớp còn tồn tại, Materials giữ 403 forbidden_material khi thiếu quyền và Posts giữ 404 cho học viên thiếu enrollment. Các URL đã ký trước đó có thể vẫn dùng được đến khi hết hạn.

## Hợp đồng HTTP

Tiền tố Gateway là `/classroom/api/v1/classes/{classId}/posts`. Gọi trực tiếp Classroom bỏ `/classroom`. Ký hiệu `{p}`, `{r}`, `{f}` lần lượt là GUID của bài, phản hồi, tệp. Dấu — nghĩa là không có body. Các trường JSON dùng camelCase.

| Method | Đường dẫn nối thêm | Body | Thành công |
|---|---|---|---|
| GET | trống | — | 200 Page<Post> |
| POST | trống | `{"postType":"Discussion","title":null,"content":"Chào lớp","attachmentIds":[]}` | 201 `{"id":"guid"}` |
| GET | /{p} | — | 200 Post |
| PUT | /{p} | `{"title":null,"content":"Nội dung mới"}` | 204 |
| DELETE | /{p} | — | 204 |
| PUT | /{p}/pin | `{"isPinned":true}` hoặc false | 204 |
| PUT | /{p}/reply-permission | `{"allowReplies":false}` hoặc true | 204 |
| GET | /{p}/replies | — | 200 Page<Reply> |
| POST | /{p}/replies | `{"content":"Đã nhận"}` | 201 `{"id":"guid"}` |
| PUT | /{p}/replies/{r} | `{"content":"Đã xem"}` | 204 |
| DELETE | /{p}/replies/{r} | — | 204 |
| PUT | /{p}/heart | — | 200 Heart |
| DELETE | /{p}/heart | — | 200 Heart |
| POST | /uploads | multipart/form-data, một trường file | 200 File |
| DELETE | /uploads/{f} | — | 204 hủy tệp chờ |
| DELETE | /{p}/attachments/{f} | — | 204 gỡ tệp |
| GET | /{p}/attachments/{f}/download | — | 200 `{"url":"https://…"}` |

GET danh sách nhận `?page=1&pageSize=20` theo mặc định. Page từ 1 đến 1.000.000 và pageSize từ 1 đến 100. Page trả `{items, page, pageSize, totalCount}`. Bài ghim đứng trước, sau đó lần lượt giảm dần theo pinnedAt, createdAt, id. Phản hồi tăng dần theo createdAt và id. Phân trang theo offset có thể dịch chuyển khi có bài mới hoặc đổi ghim.

Ví dụ Post trả về từ feed hoặc detail

```json
{
  "id": "22222222-2222-4222-8222-222222222222",
  "classId": "11111111-1111-4111-8111-111111111111",
  "postType": "Discussion",
  "authorId": "33333333-3333-4333-8333-333333333333",
  "authorName": "Minh",
  "avatarUrl": null,
  "title": null,
  "content": "Chào lớp",
  "createdAt": "2026-12-12T08:00:00Z",
  "updatedAt": "2026-12-12T08:00:00Z",
  "isPinned": false,
  "pinnedAt": null,
  "allowReplies": true,
  "referenceId": null,
  "replyCount": 1,
  "heartCount": 2,
  "isHeartedByMe": true,
  "attachments": []
}
```

- ID là GUID, thời điểm UTC ISO 8601, count là số nguyên, cờ là boolean. title, pinnedAt, referenceId, avatarUrl và authorId có thể null. AuthorId null dành cho bài hệ thống.
- Reply gồm id, postId, authorId, authorName, avatarUrl, content, createdAt, updatedAt. File gồm id, fileName, contentType và sizeBytes (Int64). Heart gồm postId, heartCount và isHeartedByMe.
- Tên lấy từ read model Teacher và Student tại Classroom. Avatar chỉ có nếu Teacher có dữ liệu. Tên thiếu trả Unknown, bài không tác giả trả System. Số truy vấn không tăng theo số tác giả. Feed dùng truy vấn đếm, lấy trang kèm số tim và phản hồi, rồi lấy tệp theo tập ID.
- Tiêu đề tùy chọn tối đa 200 ký tự. Nội dung bài tối đa 10.000 ký tự, cần có chữ khác khoảng trắng hoặc tệp hợp lệ. Chỉ có tiêu đề là chưa đủ. Phản hồi bắt buộc có nội dung, tối đa 3.000 ký tự. Từ chối dấu nhỏ hơn và ký tự điều khiển ngoài tab, CR và LF. PUT bài thay toàn bộ title và content, giữ nguyên tệp. Chỉ gắn tệp khi tạo. Mặc định mở phản hồi.
- Chỉ nhận Discussion và Announcement, đúng hoa thường. Assignment, Material và Session chỉ được tạo bởi backend. Không có cơ chế chống lặp chung cho POST văn bản trong Classroom. Tránh gửi lại POST khi chưa kiểm tra kết quả. PUT và DELETE tim có thể gửi lại.

### Lỗi

Lỗi nghiệp vụ dùng ProblemDetails có status, title, detail, instance, code và có thể có errors theo tên trường. Ví dụ khi khóa phản hồi

```json
{"status":409,"title":"Conflict","code":"replies_disabled","detail":"Replies are disabled.","instance":"/api/v1/classes/11111111-1111-4111-8111-111111111111/posts/22222222-2222-4222-8222-222222222222/replies"}
```

| HTTP | Trường hợp |
|---|---|
| 400 | validation_error, invalid_post_type, empty_post, invalid_attachment hoặc lỗi binding của ASP.NET |
| 401 / 403 | JWT thiếu, không hợp lệ, invalid_subject, forbidden_class hoặc forbidden_post |
| 404 | class_not_found gồm học viên không còn quyền, post_not_found gồm tài nguyên sai cha hoặc đã xóa |
| 409 | replies_disabled, concurrency_conflict, unique_constraint. Đọc lại trước khi thử lại |
| 413 | Vượt giới hạn request tại proxy hoặc server |
| 500 | internal_error khi có lỗi ngoài dự kiến, kể cả lỗi storage chưa được ánh xạ |

JWT, model binding và proxy có thể trả body riêng hoặc rỗng. Không giả định mọi lỗi đều có code.

## Dữ liệu và giao dịch

Migration `20261212082032_AddClassroomPosts` nối sau AddInstantMeetings. Tất cả FK dùng Restrict trong Classroom Database. Không có FK sang Identity.

| Bảng | Ràng buộc và chỉ mục |
|---|---|
| ClassPosts | PK Id, FK ClassId, unique (ClassId, SourceEventId) cho hoạt động LMS. MySQL cho phép nhiều NULL. IX_ClassPosts_Feed gồm ClassId, DeletedAt, IsPinned, PinnedAt, CreatedAt, Id |
| ClassPostReplies | PK Id, FK PostId, index (PostId, DeletedAt, CreatedAt, Id) |
| ClassPostReactions | PK (PostId, UserId), FK PostId. Tiền tố PostId hỗ trợ COUNT |
| ClassPostAttachments | PK Id, FK ClassId và PostId nullable, unique ObjectKey, chỉ mục từng FK và (Status, CreatedAt) |

EF lọc DeletedAt cho bài và phản hồi. Các endpoint con luôn kiểm tra bài cha. Version trên bài giúp phát hiện xóa hoặc khóa đồng thời khi ghi phản hồi. Hai lượt ghi trên cùng bài cũng có thể gặp 409. EF lưu bài và gắn tệp trong một SaveChanges. Bài và phản hồi mới ghi Outbox theo quy tắc Task 2 bên dưới.

Tim chỉ là sự tồn tại của một dòng. MySQL dùng INSERT SELECT trên bài còn tồn tại kèm ON DUPLICATE KEY UPDATE giữ nguyên CreatedAt. DELETE lọc đúng PostId và UserId. Đọc lại COUNT và EXISTS trong cùng một truy vấn sau ghi. Không có bộ đếm lưu sẵn, không phát Outbox. Trạng thái phản ánh thời điểm đọc nếu có thao tác ngược chiều đồng thời.

### Tệp R2

1. POST uploads ghi metadata Uploading trước khi gửi stream lên R2 bằng IObjectStorageService. Khóa riêng dạng posts/{classId}/{guid}. Server chuyển Ready khi upload thành công. Không cần endpoint confirm riêng.
2. Dùng tối đa 10 ID khác nhau trong attachmentIds. Mỗi tệp tối đa 52.428.800 byte (50 MiB), tên tối đa 255 ký tự. Giới hạn multipart 55.000.000 byte. Phần mở rộng và MIME phải khớp. Không nhận application/octet-stream.
3. Chỉ chủ sở hữu trong cùng lớp được gắn tệp Ready, PostId null, chưa quá 24 giờ. EF kiểm tra đồng thời Status và PostId. Ghi thất bại sẽ rollback cả bài và lượt gắn trên MySQL. Tệp chưa gắn có thể thử lại trong hạn.
4. Tệp Attached được tải qua URL ký 5 phút sau khi kiểm tra lớp, bài và tệp. URL đã cấp có thể còn hiệu lực đến khi hết hạn hoặc xóa object. Không trả khóa riêng trong DTO.
5. Gỡ tệp, hủy tệp chờ hoặc xóa bài chuyển trạng thái Removed. Không thể gỡ tệp cuối nếu bài sẽ trống. Hangfire quét mỗi 15 phút, tối đa 100 dòng mỗi lượt, gồm Removed và upload bỏ dở quá 24 giờ. Đánh dấu trước khi xóa R2, giữ metadata khi R2 lỗi để thử lại.

| Nhóm | Đuôi tệp và MIME |
|---|---|
| PDF | pdf → application/pdf |
| Office | doc → application/msword, xls → application/vnd.ms-excel, ppt → application/vnd.ms-powerpoint |
| Office Open XML | docx, xlsx, pptx dùng tiền tố application/vnd.openxmlformats-officedocument. và hậu tố tương ứng wordprocessingml.document, spreadsheetml.sheet, presentationml.presentation |
| Ảnh | jpg/jpeg → image/jpeg, png → image/png, gif → image/gif, webp → image/webp |
| Âm thanh | mp3 → audio/mpeg, m4a → audio/mp4, wav → audio/wav, ogg → audio/ogg, webm → audio/webm |
| Video | mp4 → video/mp4, mov → video/quicktime, webm → video/webm |

Kiểm tra tên, kích thước và MIME khai báo. Chưa quét malware hay xác minh chữ ký nhị phân.

## Kết quả kiểm tra Task 1 trước refactor và cách xác nhận

Build Debug solution với --no-restore thành công, 16 cảnh báo NuGet NU1902/NU1903. Build Classroom.Tests riêng thành công. VSTest không mở được socket trong môi trường chạy nên đã dùng xUnit SDK chạy trực tiếp cùng tiến trình trên các assembly Debug.

| Phạm vi | Đạt | Lỗi | Bỏ qua |
|---|---:|---:|---:|
| Classroom gồm phân quyền và kiểm tra MVC cùng cấu hình YARP | 282 | 0 | 12 |
| 7 project test khác trong solution | 1.082 | 0 | 23 |
| Tổng | 1.364 | 0 | 35 |

Hai ca ClassPostsMySqlTests về tim và tranh chấp tệp bị bỏ qua vì thiếu database test. Đã sinh SQL cả hai chiều và kiểm tra has-pending-model-changes, không có thay đổi còn thiếu. Chưa thực thi migration trên MySQL, chưa kiểm chứng R2 thật, Hangfire chạy định kỳ hay HTTP xuyên Gateway. Test dùng EF InMemory và storage giả không xác minh các hành vi đó.

### Kiểm tra thủ công

1. Dùng môi trường Development riêng với MySQL 8.4 và R2 thử nghiệm. Chỉ định CLASSROOM_SCHEDULING_TEST_DB đến schema dùng một lần có hậu tố _test. Các ca tích hợp sẽ chạy MigrateAsync. Không trỏ vào dữ liệu đang sử dụng.
2. Từ thư mục gốc chạy các lệnh sau. EF tooling cần ConnectionStrings__ClassroomDatabase trỏ đến database phát triển. Chỉ áp dụng migration cho database phát triển sau khi xem SQL.

```sh
dotnet build ToeicSpace.slnx
dotnet test ToeicSpace.slnx
dotnet test tests/Services/Classroom/ToeicSpace.Classroom.Tests
infra=src/Services/Classroom/ToeicSpace.Classroom.Infrastructure
dotnet ef migrations script AddInstantMeetings AddClassroomPosts --project "$infra"
dotnet ef migrations has-pending-model-changes --project "$infra"
```

3. Khởi động Gateway và Classroom theo hướng dẫn repo. Dùng JWT của giáo viên lớp A, học viên đang học A, người ngoài lớp và Admin. Upload PDF trên 2 MiB qua Gateway, tạo Discussion đính kèm, kiểm tra lấy URL và tải về. Thử lại cùng ID tệp với bài khác và lớp khác.
4. Giáo viên tạo Announcement, ghim và khóa phản hồi sau khi có một phản hồi. Kiểm tra thứ tự trang, phản hồi cũ còn đọc được, phản hồi mới nhận 409. Thử sửa nội dung người khác và truy cập bằng học viên đã rút.
5. Gửi PUT tim song song với cùng JWT rồi DELETE song song. Kiểm tra chỉ một dòng rồi không còn dòng cho người đó. Đối chiếu feed và detail bằng tài khoản khác. Xóa bài và kiểm tra các API con không cấp quyền nữa. Theo dõi Hangfire và object R2 sau dọn dẹp.

## Task 2 — tích hợp LMS và thông báo cá nhân

### Phạm vi và kiến trúc

Chỉ Development và Testing bật Posts. `ClassroomDbContext.PostsEnabled` dùng cùng điều kiện cho MVC, job dọn tệp và xử lý thay đổi LMS. Ngoài hai môi trường này, Classroom không truy vấn bảng Posts để xuất bản hoạt động, không tạo bài tự động và giữ thông báo cũ. Chế độ seed bỏ qua việc phát sự kiện. Notification Service loại navigationPath của sự kiện Posts đến trễ nếu môi trường của consumer không phải Development hoặc Testing. Cần cấu hình hai service cùng môi trường và triển khai consumer hiểu hai giá trị enum mới trước producer.

```mermaid
sequenceDiagram
    participant H as CQRS hoặc Scheduling
    participant C as ClassroomDbContext
    participant B as RabbitMQ
    participant N as Notification Service
    participant U as NotificationHub
    H->>C: Lưu thay đổi nghiệp vụ
    C->>C: Xác định bài mới và người nhận
    C->>C: Commit nguồn, bài và Outbox
    C-->>B: Dispatcher đọc Outbox đã commit
    B-->>N: LmsActivityIntegrationEvent
    loop Mỗi người nhận duy nhất
        N->>N: Thử ghi Notifications
        opt Ghi mới thành công
            N-->>U: NotificationCreated và cập nhật số chưa đọc
        end
    end
```

Điểm tích hợp là `ClassroomDbContext.SaveChangesAsync` trong luồng ghi hiện có. Không có lệnh HTTP mới để tạo bài hệ thống. Trong cùng DbContext, `PostActivityStager` đọc thay đổi EF và gọi `PostPublicationRules` cùng `PostNotificationRules` ở Application. `LmsActivityCapture` chuẩn bị thông báo LMS hiện có và loại người nhận trùng. Khi có giao dịch Scheduling, Classroom dùng lại giao dịch đó. Nếu chưa có giao dịch trên provider quan hệ, Classroom mở giao dịch trước khi đọc danh sách người nhận. Chỉ gọi một lần EF SaveChanges cho nguồn, bài hoặc phản hồi và các bản ghi Outbox. Nếu lỗi ghi, bỏ các entity tự sinh khỏi tracker. Không gửi broker trong handler.

| Khu vực | Tệp thay đổi trong Task 2 |
|---|---|
| BuildingBlocks.Messaging/Events | LmsActivityIntegrationEvent.cs, mới ClassroomPostActivity.cs |
| Classroom.API | Program.cs dùng chung điều kiện bật tính năng |
| Classroom.Application | DTOs/Posts/PostDto.cs, các handler EditClassroomMaterial, UpdateClassroomMaterial, SetClassroomMaterialStatus trong Features/ClassroomMaterials/Commands |
| Classroom.Domain | Entities/ClassroomMaterial.cs thêm PublisherId tạm thời, không ánh xạ DB |
| Classroom.Infrastructure/Persistence | ClassroomDbContext.cs, LmsActivityCapture.cs, Repositories/PostRepository.cs |
| Classroom.Infrastructure/Services/Posts | PostActivityStager.cs |
| Classroom.Application/Services | PostPublicationRules.cs, PostNotificationRules.cs |
| Notification.Infrastructure/Consumers | LmsActivityConsumer.cs và mới ClassPostNotification.cs |
| Tests | Mới ClassPostPublicationTests.cs, cập nhật ClassPostsMySqlTests.cs, LmsOutboxDispatcherTests.cs, CreateNotificationTests.cs, NotificationIntegrationTests.cs |

Không xóa hoặc chuyển tệp trong Task 2. Các thay đổi hợp nhất ClassroomActor chưa commit trước đó vẫn nằm trong working tree. Không có migration Task 2.

### Nguồn, vòng đời và chống tạo bài trùng

Classroom dùng unique index (ClassId, SourceEventId). ID trong khóa bên dưới có dạng GUID N. Truy vấn tìm nguồn đã xử lý bao gồm cả bài đã bị kiểm duyệt xóa mềm. Ràng buộc DB giải quyết trường hợp hai writer cùng kiểm tra trước khi ghi. Transaction thua có thể trả 409 theo quy ước UnitOfWork. Sau khi đọc lại trạng thái không tạo thêm bài. Không dùng GUID ngẫu nhiên của event làm khóa nghiệp vụ nguồn.

| Loại | Khóa SourceEventId | Quy tắc |
|---|---|---|
| Assignment | `assignment:{id}` | CreateAssignment và ChangeAssignmentStatus khi tạo Published hoặc chuyển sang Published. Hỗ trợ Test, PracticeSet, FileAssignment. Dùng UpdatedBy, dự phòng CreatedBy |
| Material | `material:{id}` | Create, Update, Edit và SetStatus khi bắt đầu Published. File hoặc Link. Lấy người thực sự xuất bản từ Actor, dự phòng CreatedBy |
| Session riêng | `session:{id}:{added,updated,cancelled,completed}:{version}` | Thêm buổi thủ công, đổi giờ/phòng/hình thức, hủy, hoàn thành qua thao tác ghi trạng thái. Có thời gian UTC trước và sau khi cập nhật |
| Lịch định kỳ | `schedule:{id}:{created,updated}:{version}` | Một bài cho cả lần tạo hoặc thay đổi có ý nghĩa. Nêu thứ, giờ, múi giờ và khoảng hiệu lực. Không phát từng buổi Generated, ScheduleUpdated, CancelledBySchedule |
| Đổi phòng mặc định | `room:{classId}:{version}` | Một bài cho lớp, bỏ qua từng DefaultRoomChanged |
| Instant Meeting | `meeting:{id}:{open,closed}` | Khi phòng có MeetingUrl và khi ghi EndedAt cho phòng đã mở. Đóng trên LMS không khẳng định Google đã kết thúc hội nghị |

Không suy luận phiên họp bắt đầu/kết thúc từ đồng hồ. Không tạo bài từ điểm danh, Meet provisioning, token, trạng thái đối soát, thao tác tạo lại session nội bộ hoặc thay đổi ghi chú riêng. MeetChanged của session theo lịch vẫn dùng thông báo cũ. Không backfill nguồn lịch sử. Tạo tài nguyên mới với một ID mới được xem là hoạt động khác.

Feed và detail dùng VisiblePosts trước khi phân trang. FindAsync dùng cùng bộ lọc cho PostAccess khi tương tác, kiểm duyệt hoặc tải tệp. Nguồn phải tồn tại đúng lớp, Assignment và Material phải Published. Unpublish hoặc xóa nguồn ẩn bài. Xuất bản lại giữ postId và tương tác, không tạo thông báo mới. Bài đã bị kiểm duyệt xóa không tự hiện lại. Sửa nguồn lấy dữ liệu mới bằng truy vấn theo tập ID trên trang. Không sao chép tệp R2, đáp án, bài nộp, điểm hay URL tải về. Client dùng referenceId và API nguồn có phân quyền để mở tài nguyên.

Không đổi 17 endpoint, body yêu cầu hoặc các trường cũ. PostDto bổ sung trường `resource` cho bài hệ thống. Bài thủ công không có trường này. ClassId và referenceId vẫn nằm trên PostDto.

| PostType | resource.kind | Trường tùy chọn |
|---|---|---|
| Assignment | Test, PracticeSet, FileAssignment | availableFrom, dueAt, closeAt UTC |
| Material | File, Link | classSessionId nếu gắn buổi |
| Session | session, schedule, meeting, room | classSessionId với buổi riêng. ReferenceId là ID tương ứng loại nguồn |

### Người nhận và Outbox

- Announcement, Discussion và mọi bài tự động mới dùng chung một luồng. Classroom chụp danh sách StudentId khác rỗng, cùng ClassId, Active, WithdrawnAt null, loại trùng, kể cả học viên là tác giả. Tính cả thay đổi enrollment trong lần ghi hiện tại. Không tra Identity theo từng người và không gửi lại cho người mới vào lớp. Không có người nhận vẫn lưu bài.
- Phản hồi mới chỉ đến tác giả bài còn quyền. Bỏ qua tự phản hồi, bài không có tác giả hợp lệ, tác giả mất phân công hoặc đã rút. Sử dụng read model Identity tại Classroom, trạng thái Active và role nếu đã có. Admin cần projection xác nhận. Nếu thiếu projection, chỉ suy ra Teacher hoặc User từ quan hệ lớp đang có. Có thể có độ trễ đồng bộ Identity. Không gửi cho tác giả phản hồi khác.
- Sửa, xóa, ghim, đổi quyền phản hồi, sửa hoặc xóa phản hồi, gỡ tệp, thêm và bỏ tim không tạo sự kiện thông báo bài đăng. Quyền truy cập được kiểm tra lại khi mở bài.
- Chỉ dùng contract đã có `LmsActivityIntegrationEvent` vì dispatcher Classroom đọc một loại contract. Bổ sung hai giá trị Activity là `ClassPostCreated` và `ClassPostReplyCreated`. Id tương ứng postId hoặc replyId, OccurredOn UTC, RelatedEntityId = postId, RecipientIds là GUID[], Detail là trích đoạn text tối đa 100 ký tự. Post chứa ClassId, ClassName, PostId, PostType, AuthorId, AuthorName, Title, ReferenceId, ResourceKind và khi có phản hồi thêm ReplyId, ReplyAuthorId, RecipientRole. Tên tác giả tối đa 60 ký tự. Không dùng nội dung phản hồi hoặc chi tiết tài nguyên riêng tư làm nội dung toast.
- Dispatcher hiện hữu đọc tối đa 50 dòng/lượt, giữ nguyên Id khi gửi lại. Sau 50 lần thất bại, dòng chưa xử lý vẫn còn trong DB nhưng cần vận hành xử lý riêng. Không đảm bảo broker chỉ chuyển một lần.
- LmsActivityConsumer trên queue notification-lms-activity kiểm tra metadata, loại trùng người nhận, chuyển đến CreateNotificationCommand. Notification Service sử dụng unique index thực tế **(Source, SourceEventId, RecipientId, Type)**. Source = Classroom, SourceEventId = Id của sự kiện, Type = tên Activity. Khi nhận lại một phần, chỉ người còn thiếu được ghi. Chỉ dòng vừa tạo mới được đẩy qua NotificationHub và cập nhật unread. Nếu push lỗi, dòng đã lưu vẫn đọc qua GET /api/v1/notifications của Notification Service.

### Thay đổi thông báo cũ

Khi bật, ClassPostCreated thay thông báo học viên AssignmentPublished, ClassroomMaterialAdded, ScheduleCreated, SessionAdded/Updated/Cancelled, InstantMeetingStarted/Ended và ClassUpdated khi đổi phòng mặc định. Khi tắt, các nhánh cũ vẫn hoạt động. Thông báo nghiệp vụ cho giáo viên liên quan vẫn được giữ khi phù hợp, loại người thực hiện và người đã nhận thông báo bài đăng. Không phát lại khi khôi phục bài đã có. Các sự kiện khác như điểm số, nhắc hạn, tài khoản, phản hồi bài tập và thay đổi enrollment giữ nguyên. Không xóa thông báo lịch sử.

### Điều hướng dành cho Task 4

Đã đối chiếu các route của frontend ở chế độ chỉ đọc. NavigationPath dùng trang lớp hiện có, bổ sung tham số điều hướng. Đây là hợp đồng cho frontend sắp tới, chưa kiểm chứng thao tác mở tab và cuộn đến bài.

- Học viên dùng `/my-classes/{classId}?tab=posts&postId={postId}&postType={type}`.
- Giáo viên nhận phản hồi dùng `/teacher/classes?class={classId}&view=posts&postId={postId}&postType={type}`.
- Admin nhận phản hồi dùng `/admin/classes/list/{classId}?tab=posts&postId={postId}&postType={type}`.
- Query bổ sung referenceId nếu có, resourceKind với nguồn Session, replyId khi có phản hồi. Dùng GET chi tiết theo ID nếu bài ngoài trang đang xem. Tìm replyId theo các trang phản hồi. Xử lý 403/404 khi mất quyền hoặc bài không còn khả dụng.
- Ví dụ tiêu đề là “Thông báo mới từ lớp TOEIC 650+”, “Bài đăng mới trong lớp”, “Bài tập mới”, “Tài liệu mới”, “Cập nhật buổi học” và “Có phản hồi mới về bài đăng của bạn”. Lời nhắn trung tính để không gán nhầm tác giả là giáo viên.

### Kiểm thử Task 2

| Phạm vi | Đạt | Lỗi | Bỏ qua |
|---|---:|---:|---:|
| Classroom | 321 | 0 | 13 |
| Notification | 15 | 0 | 1 |
| Sáu project còn lại | 1.073 | 0 | 22 |
| Tổng | 1.409 | 0 | 36 |
| Trước Task 2 | 1.379 | 0 | 35 |

VSTest không kết nối được testhost sau 90 giây. Đã chạy trực tiếp xUnit SDK trên tám assembly Debug. Build solution có 16 cảnh báo bảo mật NuGet, gồm 6 NU1902 cho MySqlConnector 2.4.0 và 10 NU1903 cho Microsoft.Bcl.Cryptography 10.0.2 cùng SQLitePCLRaw.lib.e_sqlite3 2.1.10. Không đổi phiên bản dependency. Build Classroom.Tests riêng không có cảnh báo.

Đã kiểm tra SQL migration và pending model cho cả Classroom và Notification. Không áp dụng migration lên MySQL. Thử nghiệm riêng bằng SQLite in-memory dùng DDL do EF tạo, thay IF bằng iif trong DDL tạm. Ép lỗi INSERT Outbox đã rollback nguồn và bài, thử lại thành công và đọc được feed. Thử nghiệm này không nằm trong tổng xUnit và không xác minh khóa MySQL. Docker daemon không khả dụng. Chưa xác minh MySQL concurrency, RabbitMQ, Redis, NotificationHub thật, R2, Hangfire hay HTTP xuyên Gateway.

### Kiểm tra tích hợp trước khi triển khai

1. Dùng database thử nghiệm riêng đã áp dụng chuỗi migration, gồm AddClassroomPosts. Cấu hình CLASSROOM_SCHEDULING_TEST_DB cho schema dùng một lần hậu tố _test. Dùng NOTIFICATION_TEST_MYSQL và NOTIFICATION_TEST_RABBITMQ_HOST theo fixture NotificationIntegrationTests. Chạy lại hai project test Classroom và Notification. Dùng môi trường Development hoặc Testing cho cả hai service.
2. Tạo lớp có 30 enrollment hợp lệ và 2 người đã rút. Đăng thông báo, thảo luận từ học viên, bài tập, tài liệu và lịch lặp. Mỗi hoạt động tạo một bài và 30 thông báo học viên, gồm chính học viên đăng bài. So sánh PostId, LmsOutboxMessages.Id và các dòng Notifications.
3. Thử sửa, chuyển Draft rồi xuất bản lại. Kiểm tra detail và thao tác tim khi Draft phải bị chặn. Đổi lịch nhiều buổi và kiểm tra không phát từng buổi. Thử phản hồi, tự phản hồi, rút học viên và mở lại liên kết cũ.
4. Ngắt broker trong môi trường thử nghiệm rồi khôi phục trước ngưỡng retry. Gửi lặp cùng event, mô phỏng lỗi giữa danh sách người nhận, kiểm tra REST, số chưa đọc và NotificationHub. Chạy lại khi tắt tính năng để xác nhận chỉ còn luồng cũ. Kiểm tra riêng migration, tim đồng thời, tranh chấp tệp và URL R2 từ Task 1.

## Task 3 — ClassroomHub và đồng bộ thời gian thực

### Trách nhiệm

| Thành phần | Trách nhiệm |
|---|---|
| REST + MySQL | Nguồn dữ liệu chuẩn. Mọi thao tác đọc và ghi của 17 endpoint giữ nguyên. |
| CQRS handler / Scheduling | Ghi nghiệp vụ qua UnitOfWork hoặc DbContext như cũ. Không gọi SignalR. |
| `ClassroomDbContext` + `PostActivityStager` | Trong `SaveChangesAsync`, đọc ChangeTracker để xác định bài, phản hồi, tim, ghim, quyền phản hồi và hiển thị có thay đổi thực sự. Chỉ giữ thay đổi đó trong bộ nhớ. |
| `PostCommitInterceptor` (Infrastructure/Services/Posts) | `DbTransactionInterceptor` của từng DbContext. Chỉ phát sau khi giao dịch sở hữu thay đổi commit. Bỏ thay đổi khi rollback, lỗi giao dịch hoặc dispose mà chưa commit. |
| `IClassroomRealtime` (Application/Interfaces/Services) | Giao diện duy nhất từ Infrastructure sang API. Application và Domain không phụ thuộc SignalR. |
| `ClassroomRealtime` (API/Hubs) | Quản lý thành viên nhóm, kiểm tra lại quyền khi phát, gửi sự kiện. Lỗi gửi chỉ ghi log. |
| `ClassroomHub` (API/Hubs) | Xác thực kết nối, `JoinClassroom` và `LeaveClassroom`. Không có phương thức phát từ client. |
| Transactional Outbox + RabbitMQ | Giữ nguyên. Chỉ dùng cho thông báo cá nhân. |
| NotificationHub | Giữ nguyên. Toast, số chưa đọc và thông báo offline. |
| YARP Gateway | Route `/hubs/classroom` chỉ có ở Development/Testing. |

```mermaid
flowchart LR
    FE[Frontend] -- REST --> GW[YARP Gateway]
    FE <-- WebSocket /hubs/classroom --> GW
    FE <-- WebSocket /notification/hubs/notifications --> GW
    GW --> API[Classroom API: Controllers + ClassroomHub]
    API --> H[CQRS handlers]
    H --> DB[(ClassroomDbContext / MySQL)]
    DB -- sau commit --> RT[ClassroomRealtime]
    RT -- sự kiện nhẹ --> API
    DB -- Outbox --> MQ[RabbitMQ]
    MQ --> NS[Notification Service] --> NH[NotificationHub]
    GW --> NH
```

### Endpoint và xác thực

- Endpoint trên Classroom: `/hubs/classroom`. Qua Gateway: `/hubs/classroom`, hoặc `/classroom/hubs/classroom` qua route tiền tố sẵn có. Transport: WebSockets, LongPolling dự phòng. SSE bị tắt.
- Bearer JWT dùng chung cấu hình JWT hiện có. Trình duyệt gửi token qua `accessTokenFactory`. Classroom chỉ đọc `access_token` trên query với đúng đường dẫn hub, khi không có header Authorization, và xóa tham số khỏi request trước khi chạy tiếp. Log Hosting của Classroom và Gateway hạ xuống Warning để URL có token không bị ghi.
- Kết nối bị từ chối 401 nếu ẩn danh, subject không phải GUID, subject là Guid.Empty, hoặc token mang scope chỉ đọc của agent. Policy giống `PostAccess` của REST (Admin, Teacher, User).
- `CloseOnAuthenticationExpiration = true`: server đóng kết nối khi JWT hết hạn. Client phải lấy token mới và kết nối lại.
- Danh tính và vai trò chỉ lấy từ claim qua `ClassroomActorExtensions.GetClassroomActor`. Phương thức hub không nhận userId, role hay tên nhóm.

### Phương thức hub

| Phương thức | Tham số | Kết quả |
|---|---|---|
| `JoinClassroom` | `classId: Guid` | Hoàn tất nếu có quyền. `HubException("classroom_access_denied")` nếu lớp không tồn tại, đã xóa mềm, Guid.Empty, sai định dạng, không còn phân công, đã rút, tài khoản không Active hoặc role trong projection Identity khác role trong token. |
| `LeaveClassroom` | `classId: Guid` | Luôn hoàn tất. Gọi lặp an toàn. |

Server tự tạo tên nhóm `classroom:{classId}`. Join lặp lại an toàn. Một người dùng có thể có nhiều kết nối (nhiều tab), mỗi kết nối join riêng. Thành viên nhóm không còn sau khi kết nối mới được tạo; client phải join lại sau reconnect.

Quyền dùng lại `PostAccess.CheckAsync` (ClassAccessService và quy tắc lớp xóa mềm) cùng projection Identity `TeacherReadModel` (Status, Role). Không nhân bản quy tắc trong hub.

### Thu hồi quyền

Thành viên nhóm không được coi là quyền lâu dài. Với mỗi sự kiện, `ClassroomRealtime` kiểm tra lại quyền của từng người dùng đang join lớp đó (một lần cho mỗi người, dùng chung cho mọi tab). Người mất quyền bị loại khỏi nhóm và không nhận sự kiện. Sự kiện được gửi đến danh sách connectionId đã kiểm tra, không gửi mù cho cả nhóm, nên kết nối vừa bị loại hoặc chưa join xong không nhận được.

| Trường hợp | Hành vi |
|---|---|
| Học viên rút hoặc chuyển lớp (WithdrawnAt khác null, không Active) | Từ chối ở sự kiện kế tiếp và lần join sau |
| Đổi giáo viên (UnassignedAt) | Như trên |
| Lớp bị xóa mềm | Không ai, kể cả Admin, nhận sự kiện tiếp theo |
| Tài khoản bị khóa hoặc đổi role | Từ chối khi projection Identity tại Classroom đã cập nhật. Có độ trễ đồng bộ |
| Token hết hạn | Server đóng kết nối |

Giới hạn: không có thu hồi JWT tức thì vì Identity không hỗ trợ. Kết nối không bị ngắt ngay khi mất quyền, chỉ không nhận sự kiện mới. Thay đổi enrollment đồng thời với một lần phát có thể khiến sự kiện đó được kiểm tra với trạng thái ngay trước commit. Mỗi sự kiện tốn một truy vấn cho mỗi người dùng đang mở lớp, phù hợp quy mô lớp hiện tại.

### Sự kiện server → client

Payload chung (camelCase, JSON):

```json
{
  "eventId": "6f1c…",
  "classId": "11111111-1111-4111-8111-111111111111",
  "postId": "22222222-2222-4222-8222-222222222222",
  "replyId": null,
  "occurredAt": "2026-12-12T08:00:00Z"
}
```

| Sự kiện | Khi nào | replyId | Phản ứng của frontend |
|---|---|---|---|
| `PostCreated` | Bài thủ công mới, bài tự động mới (Assignment, Material, Session/Schedule/Room/Meeting) | null | Refetch trang feed đầu hoặc GET chi tiết rồi chèn |
| `PostUpdated` | Sửa title/content, gỡ tệp, sửa nguồn Assignment/Material còn Published | null | GET chi tiết nếu đang hiển thị |
| `PostDeleted` | Xóa bài (kiểm duyệt hoặc chủ bài) | null | Bỏ khỏi danh sách. Không refetch chi tiết |
| `PostVisibilityChanged` | Nguồn Assignment/Material đổi trạng thái hoặc bị xóa (ẩn hoặc hiện lại) | null | Refetch feed. GET chi tiết có thể trả 404 nếu đang ẩn |
| `PostPinnedChanged` | Ghim hoặc bỏ ghim có thay đổi thực sự | null | Refetch feed để sắp xếp lại |
| `PostReplyPermissionChanged` | Mở hoặc khóa phản hồi | null | GET chi tiết, cập nhật ô nhập phản hồi |
| `PostHeartChanged` | Thêm hoặc bỏ tim có hiệu lực | null | GET chi tiết để lấy `heartCount` và `isHeartedByMe` của chính mình |
| `PostReplyCreated` | Phản hồi mới | id phản hồi | Refetch phản hồi và `replyCount` |
| `PostReplyUpdated` | Sửa nội dung phản hồi | id phản hồi | Refetch phản hồi |
| `PostReplyDeleted` | Xóa phản hồi | id phản hồi | Bỏ phản hồi, refetch `replyCount` |

- Nhóm đích: các kết nối đã join `classroom:{classId}` và vừa vượt qua kiểm tra quyền.
- `eventId`: bằng postId với `PostCreated`, bằng replyId với `PostReplyCreated`, là GUID ngẫu nhiên cho các sự kiện còn lại. Dùng để bỏ sự kiện trùng.
- Không gửi nội dung bài, tên, tệp, URL R2 đã ký, điểm, đáp án, bài nộp, thông tin Meet, token hoặc `isHeartedByMe`. Bài tự động gộp lịch định kỳ phát một `PostCreated`, không phát từng buổi.
- Không phát khi validation, phân quyền hoặc ghi thất bại, khi thêm/bỏ tim lặp lại không đổi dữ liệu, khi đặt ghim hay quyền phản hồi trùng giá trị cũ, khi xuất bản lại tạo bài trùng, hoặc khi tắt tính năng.
- Không thêm cột DB hay version toàn cục. Sự kiện không mang số tim; client không được dùng sự kiện cũ làm số liệu chuẩn mà luôn đọc lại REST.

### Thời điểm phát và đảm bảo giao dịch

1. `SaveChangesAsync` xác định thay đổi trước khi ghi, rồi gọi `base.SaveChangesAsync`.
2. Nếu không có giao dịch (InMemory), phát ngay sau khi ghi thành công.
3. Nếu có giao dịch, giữ thay đổi theo TransactionId. Chỉ `TransactionCommitted` của đúng giao dịch đó mới phát. Nhiều lần SaveChanges trong một giao dịch được gộp và phát theo thứ tự sau commit.
4. Rollback, lỗi giao dịch, dispose khi chưa commit hoặc ngoại lệ ở SaveChanges không phát gì. Giao dịch kế tiếp không mang theo thay đổi cũ.
5. Lỗi SignalR, Redis hoặc quá hạn 5 giây được bắt và ghi log Warning với EventId và ClassId. Commit không bị ảnh hưởng.

Áp dụng cho mọi đường ghi qua `ClassroomDbContext`: handler dùng UnitOfWork, giao dịch do UnitOfWork mở (AssignTeacher, UnassignTeacher, SetDefaultRoom), ClassSchedulingService, GoogleMeetOperations, GoogleMeetProvisioningJob, AttendanceRepository và PostRepository (tim). Repo không dùng ExecuteUpdate/ExecuteDelete. Chế độ seed (`SuppressActivityEvents`) không phát.

Đảm bảo thực tế: at-most-once, best-effort, chỉ cho client đang kết nối. Không replay, không lưu sự kiện, không đảm bảo thứ tự giữa các request đồng thời. Thông báo cá nhân vẫn đi qua Outbox (at-least-once, consumer loại trùng).

### Kết nối lại và đồng bộ trạng thái

1. `withAutomaticReconnect` thiết lập lại kết nối. Khi JWT hết hạn, `accessTokenFactory` trả token mới.
2. Trong `onreconnected`, gọi lại `JoinClassroom(classId)` cho lớp đang mở. Nếu bị từ chối, đóng màn hình lớp và xử lý như 403/404.
3. Refetch feed, chi tiết bài đang mở, phản hồi và trạng thái tim cá nhân qua REST.
4. Trong lúc refetch, sự kiện đến chỉ đánh dấu cần làm mới (invalidate), không ghép dữ liệu cục bộ. Sau khi refetch xong, xử lý tiếp bình thường.
5. Thông báo bị lỡ khi offline vẫn đọc được qua Notification Service.

### NotificationHub và ClassroomHub

ClassroomHub chỉ đồng bộ màn hình lớp. Không tạo bản ghi thông báo và không hiển thị toast. NotificationHub vẫn là nơi duy nhất cho thông báo cá nhân, số chưa đọc và deep link (xem phần Task 2). Frontend không hiển thị toast từ sự kiện ClassroomHub, tránh trùng với `NotificationCreated`.

### Bật tính năng

`ClassroomDbContext.PostsEnabled` (Development, Testing) điều khiển cả MVC, hub, job dọn tệp, bài tự động và phát sự kiện. Ngoài hai môi trường này: không đăng ký SignalR cho Classroom, không map hub (request `/hubs/classroom*` trả 404), không đăng ký `IClassroomRealtime`. Gateway không thêm route `/hubs/classroom` và trả 404 cho `/classroom/hubs/classroom*` cùng `/classroom/api/v1/classes/{id}/posts*`. NotificationHub và các route Classroom khác giữ nguyên.

### Nhiều instance

Mặc định `SignalR:Mode = SingleInstance`, đúng với docker-compose hiện tại (một Classroom API). Chế độ `Redis` dùng cùng quy ước với Notification (`ConnectionStrings:Redis`, `SignalR:ChannelPrefix`) nhưng chỉ phát sự kiện qua kênh `{prefix}:classroom:changes`. Mỗi node tự kiểm tra quyền cho kết nối của mình. Chưa kiểm chứng trên nhiều replica và chưa bật trong compose. Khi có nhiều replica cần sticky session cho LongPolling và negotiate, giống `NotificationAffinity`. Thành viên nhóm nằm trong bộ nhớ của từng node.

### Ví dụ frontend (React + @microsoft/signalr + TanStack Query)

Chỉ dùng cho tài liệu. Frontend chưa thay đổi.

```ts
import { HubConnectionBuilder, HubConnectionState } from "@microsoft/signalr";

type PostChange = { eventId: string; classId: string; postId: string; replyId: string | null; occurredAt: string };

export function useClassroomRealtime(classId: string, getToken: () => string) {
  const queryClient = useQueryClient();
  useEffect(() => {
    const seen = new Set<string>();
    const hub = new HubConnectionBuilder()
      .withUrl(env.apiBaseUrl + "/hubs/classroom", { accessTokenFactory: getToken })
      .withAutomaticReconnect()
      .build();
    const refresh = (keys: unknown[][]) => keys.forEach((queryKey) => queryClient.invalidateQueries({ queryKey }));
    const on = (name: string, keys: (e: PostChange) => unknown[][]) =>
      hub.on(name, (e: PostChange) => {
        if (e.classId !== classId || seen.has(e.eventId)) return;
        seen.add(e.eventId);
        refresh(keys(e));
      });
    const feed = ["class-posts", classId];
    const detail = (e: PostChange) => ["class-post", classId, e.postId];
    const replies = (e: PostChange) => ["class-post-replies", classId, e.postId];
    for (const name of ["PostCreated", "PostDeleted", "PostVisibilityChanged", "PostPinnedChanged"]) on(name, () => [feed]);
    for (const name of ["PostUpdated", "PostReplyPermissionChanged", "PostHeartChanged"]) on(name, (e) => [feed, detail(e)]);
    for (const name of ["PostReplyCreated", "PostReplyUpdated", "PostReplyDeleted"]) on(name, (e) => [replies(e), detail(e)]);
    const join = () => hub.invoke("JoinClassroom", classId).then(() => refresh([feed, ["class-post", classId], ["class-post-replies", classId]]));
    hub.onreconnected(() => join().catch(() => {/* mất quyền: xử lý như 403/404 */}));
    hub.start().then(join).catch(() => {/* hiển thị trạng thái mất kết nối */});
    return () => {
      if (hub.state === HubConnectionState.Connected) hub.invoke("LeaveClassroom", classId).catch(() => {});
      hub.stop();
    };
  }, [classId]);
}
```

Frontend hiện kết nối NotificationHub qua `/notification/hubs/notifications`; giữ nguyên kết nối đó.

### Phạm vi mã nguồn Task 3

| Khu vực | Tệp |
|---|---|
| API/Hubs | ClassroomHub.cs (hub và `IClassroomClient`), ClassroomHubExtensions.cs (JWT trên query, đăng ký, map), ClassroomRealtime.cs |
| API | Program.cs gọi `AddClassroomHub`, `MapClassroomHub`. csproj thêm StackExchange.Redis cho chế độ Redis tùy chọn |
| Application | DTOs/Posts/PostChange.cs, Interfaces/Services/IClassroomRealtime.cs |
| Infrastructure | Persistence/ClassroomDbContext.cs, Services/Posts/PostCommitInterceptor.cs, Services/Posts/PostActivityStager.cs (`ChangesAsync`) |
| Gateway | Program.cs: route `classroom-hub` và chặn Posts/hub ngoài Development/Testing |
| Tests | ClassroomHubTests.cs (Kestrel + WebSocket thật, tùy chọn qua Gateway), ClassPostPublicationTests.cs, ClassPostRealtimeTransactionTests.cs (SQLite, giao dịch thật) |

Không có migration hay thay đổi schema cho Task 3.

### Kiểm thử Task 3

| Project | Đạt | Lỗi | Bỏ qua |
|---|---:|---:|---:|
| Classroom | 340 | 0 | 13 |
| Notification | 15 | 0 | 1 |
| Content | 431 | 0 | 11 |
| Assessment Application | 385 | 0 | 11 |
| Assessment Domain | 30 | 0 | 0 |
| Identity Application Unit | 153 | 0 | 0 |
| Identity Application | 67 | 0 | 0 |
| Identity Domain | 7 | 0 | 0 |
| Tổng | 1.428 | 0 | 36 |

- `ClassroomHubTests` chạy Kestrel thật và WebSocket thật với JWT ECDSA: ẩn danh, subject sai, Guid.Empty, Admin, Teacher, User, nhiều tab, join lặp, leave lặp, nhóm sai lớp, chuỗi `classroom:{id}` thay cho GUID, reconnect, rút học viên, đổi giáo viên, tài khoản Suspended, lớp xóa mềm và 404 ở Production. Đã chạy thêm một lần qua Gateway thật (Testing) bằng `CLASSROOM_TEST_GATEWAY_PORT`.
- `ClassPostRealtimeTransactionTests` dùng SQLite file với DDL do EF tạo (thay IF bằng IIF cho cột tính toán của InstantMeeting): phát sau commit, giao dịch ngoài gộp nhiều SaveChanges, rollback, dispose chưa commit, lỗi unique, lỗi SignalR không ảnh hưởng dữ liệu và Outbox.
- Sự kiện LMS tự động, xuất bản lại, tim lặp, ghim, khóa phản hồi và cách ly `isHeartedByMe` được kiểm tra bằng EF InMemory và bộ ghi giả `IClassroomRealtime`.
- Classroom.Tests không nằm trong ToeicSpace.slnx (từ trước Task 3) nên phải chạy riêng.
- Chưa xác minh: MySQL thật, RabbitMQ, Redis nhiều replica, R2, Hangfire. Docker daemon không khả dụng và không có `CLASSROOM_SCHEDULING_TEST_DB`, `NOTIFICATION_TEST_MYSQL`.
