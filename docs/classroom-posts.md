# Classroom Posts Core — báo cáo Task 1

Chỉ bật trong Development và Testing. MVC loại ClassPostsController khỏi danh sách route ở các môi trường khác, kể cả Production. Chưa gửi thông báo, chưa tự đăng bài, chưa có SignalR. Chưa triển khai frontend.

## Phạm vi mã nguồn

Các đường dẫn Classroom dưới đây nằm trong `src/Services/Classroom/ToeicSpace.Classroom.*`.

| Khu vực | Tệp mới hoặc thay đổi |
|---|---|
| Domain | Entities/ClassPost.cs, ClassPostReply.cs, ClassPostReaction.cs, ClassPostAttachment.cs |
| Application | Features/Posts/PostAccess.cs, PostRules.cs và 17 thư mục use case tại Commands và Queries. Mỗi thư mục có request, handler, validator riêng. DTOs/Posts/PostDto.cs, Interfaces/Repositories/IPostRepository.cs và DependencyInjection.cs |
| Quy tắc tệp | Services/ClassroomFileTypes.cs tách bảng MIME từ AssignmentWorkService.cs. Assignment giữ nguyên chính sách cũ |
| Infrastructure | Persistence/ClassroomDbContext.cs, bốn cấu hình ClassPost*Configuration.cs, Repositories/PostRepository.cs, migration và snapshot, Services/PostAttachmentCleanupJob.cs, DependencyInjection.cs |
| API | Controllers/ClassPostsController.cs, DTOs/PostRequests.cs, Security/AuthorizationPolicies.cs, Security/PostPreviewConvention.cs, Program.cs |
| Gateway | src/ApiGateways/ToeicSpace.ApiGateway/Program.cs nâng giới hạn riêng cho POST tải tệp. Giữ route YARP hiện có |
| Tests | tests/Services/Classroom/ToeicSpace.Classroom.Tests gồm ClassPostsTests.cs, ClassPostsRoutingTests.cs, ClassPostsMySqlTests.cs và FunctionalAuthorizationTests.cs |

## Quyền truy cập

Dùng Bearer JWT. Lấy ID từ subject của token. Học viên mang role **User**. Mọi thao tác kiểm tra lớp chưa bị xóa. Teacher phải còn phân công, User phải có enrollment Active và WithdrawnAt null. Admin dùng phạm vi của ClassAccessService. Post phải thuộc lớp trên URL, phản hồi và tệp phải thuộc đúng bài.

| Thao tác | Admin | Teacher phụ trách | User đang học |
|---|---|---|---|
| Xem, thả hoặc bỏ tim, tải tệp, đăng Discussion | Có | Có | Có |
| Đăng Announcement, ghim, khóa hoặc mở phản hồi | Có | Có | Không |
| Sửa bài thủ công, gỡ từng tệp | Chính chủ | Chính chủ | Discussion của mình |
| Sửa phản hồi | Chính chủ | Chính chủ | Chính chủ |
| Xóa bài hoặc phản hồi | Cả lớp | Cả lớp | Của mình |
| Phản hồi mới | Khi mở | Khi mở | Khi mở |

Khóa phản hồi vẫn cho đọc, sửa phản hồi của mình và xóa theo quyền. Chỉ có một cấp phản hồi. Không nhận nội dung HTML. Client hiển thị chuỗi dưới dạng text, không chèn vào innerHTML.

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

- ID là GUID, thời điểm UTC ISO 8601, count là số nguyên, cờ là boolean. title, pinnedAt, referenceId, avatarUrl và authorId có thể null. AuthorId null dành cho bài hệ thống sau này.
- Reply gồm id, postId, authorId, authorName, avatarUrl, content, createdAt, updatedAt. File gồm id, fileName, contentType và sizeBytes (Int64). Heart gồm postId, heartCount và isHeartedByMe.
- Tên lấy từ read model Teacher và Student tại Classroom. Avatar chỉ có nếu Teacher có dữ liệu. Tên thiếu trả Unknown, bài không tác giả trả System. Số truy vấn không tăng theo số tác giả. Feed dùng truy vấn đếm, lấy trang kèm số tim và phản hồi, rồi lấy tệp theo tập ID.
- Tiêu đề tùy chọn tối đa 200 ký tự. Nội dung bài tối đa 10.000 ký tự, cần có chữ khác khoảng trắng hoặc tệp hợp lệ. Chỉ có tiêu đề là chưa đủ. Phản hồi bắt buộc có nội dung, tối đa 3.000 ký tự. Từ chối dấu nhỏ hơn và ký tự điều khiển ngoài tab, CR và LF. PUT bài thay toàn bộ title và content, giữ nguyên tệp. Chỉ gắn tệp khi tạo. Mặc định mở phản hồi.
- Chỉ nhận Discussion và Announcement, đúng hoa thường. Assignment, Material và Session dành cho Task 2. Không có cơ chế chống lặp chung cho POST văn bản trong Classroom. Tránh gửi lại POST khi chưa kiểm tra kết quả. PUT và DELETE tim có thể gửi lại.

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
| ClassPosts | PK Id, FK ClassId, unique (ClassId, SourceEventId) cho nguồn tương lai. MySQL cho phép nhiều NULL. IX_ClassPosts_Feed gồm ClassId, DeletedAt, IsPinned, PinnedAt, CreatedAt, Id |
| ClassPostReplies | PK Id, FK PostId, index (PostId, DeletedAt, CreatedAt, Id) |
| ClassPostReactions | PK (PostId, UserId), FK PostId. Tiền tố PostId hỗ trợ COUNT |
| ClassPostAttachments | PK Id, FK ClassId và PostId nullable, unique ObjectKey, chỉ mục từng FK và (Status, CreatedAt) |

EF lọc DeletedAt cho bài và phản hồi. Các endpoint con luôn kiểm tra bài cha. Version trên bài giúp phát hiện xóa hoặc khóa đồng thời khi ghi phản hồi. Hai lượt ghi trên cùng bài cũng có thể gặp 409. EF lưu bài và gắn tệp trong một SaveChanges. Không công bố sự kiện trong Task 1.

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

## Kết quả kiểm tra và cách xác nhận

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

## Điểm nối các giai đoạn sau

- Task 2 có thể dùng PostRules, cùng DbContext và SaveChangesAsync để ghi bài cùng Outbox. Dùng SourceEventId ổn định theo lớp để chống lặp. Truy vấn học viên Active chưa rút, kể cả tác giả học viên. Cần thống nhất nguồn thông báo bài tập và tài liệu trước khi bật production. Chưa ghi sự kiện hay tạo deep link trong Task 1.
- Task 3 chỉ phát cập nhật sau commit. Tim dùng classId, postId và heartCount. Giữ isHeartedByMe riêng trong REST. Chưa có Hub, route WebSocket hoặc consumer mới.
