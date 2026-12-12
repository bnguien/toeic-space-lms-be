# Báo cáo thay đổi backend TOEICSpace LMS

Nhánh `refactor/lms-core-workflows`. Phạm vi triển khai là backend. Nội dung cho frontend được bàn giao riêng.

## Kiến trúc và contract

Identity quản lý cấp tài khoản, kích hoạt và đăng nhập. Classroom quản lý ghi danh, sĩ số và outbox StudentEnrolled. Content, Assessment và Notification giữ trách nhiệm hiện tại. Xem sơ đồ C4, ERD, sequence, phân quyền và quy trình chuyển phiên bản trong [hướng dẫn triển khai](lms-handoff.md).

Các route /payment, API khoản thu, ghi nhận thanh toán, webhook SePay và đối soát đã được gỡ. Identity bỏ các endpoint register, verify-email và resend-verification thuộc luồng đăng ký. API cấp tài khoản trả activationEmailSent. Bổ sung activate-account và resend-activation. Danh sách học viên cho phép tìm cả tài khoản chờ kích hoạt. API ghi danh trả trạng thái tài khoản và ghi danh trong hai trường riêng. Ghi danh hàng loạt trả kết quả từng dòng.

Loại bỏ PaymentReconciliationRequested, PaymentReconciliationConsumer cùng các loại hoạt động TuitionCreated, TuitionPaymentRecorded, TuitionWaived và ReconciliationRequired. Identity dùng SMTP trực tiếp để gửi mật khẩu tạm. Token không đi qua RabbitMQ. Thông báo nội bộ tiếp tục qua outbox, Notification và SignalR.

## Cấu hình và migration

Bổ sung ACTIVATION_LIFETIME_HOURS. Gỡ PAYMENT_API_PORT, PAYMENT_DB_PORT, PAYMENT_DB_NAME, PAYMENT_DB_USER, PAYMENT_DB_PASSWORD, PAYMENT_DB_ROOT_PASSWORD, SEPAY_BANK, SEPAY_ACCOUNT_NUMBER và SEPAY_WEBHOOK_API_KEY khỏi cấu hình mẫu. File .env thực tế do người vận hành quản lý.

Classroom thêm AddClassCapacity. Content thêm RetireCourseCommerce để tách dữ liệu lịch sử khỏi EF model. Identity dùng bảng UserTokens hiện có. Tài khoản cũ không có cờ phân biệt mật khẩu tạm và mật khẩu đã đổi, cần danh sách đã đối chiếu của trung tâm cho mọi chuyển đổi có chủ đích.

## Kết quả xác minh

Restore và build solution thành công. Tám assembly kiểm thử backend đã được build và chạy bằng xUnit trong tiến trình do VSTest không được mở socket. Kết quả cuối theo từng assembly gồm 1.275 đạt, 30 skip và 0 thất bại. EF đã sinh script idempotent và kiểm tra model của năm service. Cấu hình Compose profile full hợp lệ. Còn cảnh báo NuGet NU1902 và NU1903.

Chưa chạy được MySQL với bản sao dữ liệu đang triển khai, health checks container, RabbitMQ, SMTP thật hoặc CI trên GitHub. Chưa có kết quả E2E xuyên hai portal. Chưa áp dụng migration lên môi trường triển khai. Cần kiểm tra các bước này trước khi phát hành. Access token đã cấp có thể còn hiệu lực đến khi hết hạn ở những API kiểm tra chữ ký cục bộ.

## Đã xoá

- `docs/course-purchases.md`
- `src/BuildingBlocks/SharedPricing/VndDiscount.cs`
- `src/Services/Content/ToeicSpace.Content.Domain/Entities/CoursePromotion.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Configurations/CoursePromotionConfiguration.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Interfaces/Security/ITemporaryPasswordGenerator.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Consumers/PaymentReconciliationConsumer.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Services/Security/TemporaryPasswordGenerator.cs`
- `src/Services/Payment/ToeicSpace.Payment.API/Controllers/OrdersController.cs`
- `src/Services/Payment/ToeicSpace.Payment.API/Controllers/PaymentReconciliationController.cs`
- `src/Services/Payment/ToeicSpace.Payment.API/Controllers/SePayWebhooksController.cs`
- `src/Services/Payment/ToeicSpace.Payment.API/Dockerfile`
- `src/Services/Payment/ToeicSpace.Payment.API/Program.cs`
- `src/Services/Payment/ToeicSpace.Payment.API/Properties/launchSettings.json`
- `src/Services/Payment/ToeicSpace.Payment.API/ToeicSpace.Payment.API.csproj`
- `src/Services/Payment/ToeicSpace.Payment.API/ToeicSpace.Payment.API.http`
- `src/Services/Payment/ToeicSpace.Payment.API/appsettings.Development.json`
- `src/Services/Payment/ToeicSpace.Payment.API/appsettings.json`
- `src/Services/Payment/ToeicSpace.Payment.Application/DTOs/Reconciliation/ReconciliationPage.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/DTOs/SePay/SePayWebhook.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/DependencyInjection.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Features/Reconciliation/Queries/GetTransactionExceptions/GetTransactionExceptionsHandler.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Features/Reconciliation/Queries/GetTransactionExceptions/GetTransactionExceptionsQuery.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Features/SePay/Commands/ProcessSePayWebhook/ProcessSePayWebhookCommand.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Features/SePay/Commands/ProcessSePayWebhook/ProcessSePayWebhookHandler.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Interfaces/Repositories/IPaymentReadRepository.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Interfaces/Services/ISePayWebhookProcessor.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/Interfaces/Services/ITuitionOrders.cs`
- `src/Services/Payment/ToeicSpace.Payment.Application/ToeicSpace.Payment.Application.csproj`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Entities/Coupon.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Entities/CouponReservation.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Entities/PaymentTransaction.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Entities/PurchaseOrder.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Entities/TuitionOrder.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/CouponReservationStatus.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/DiscountType.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/FulfillmentStatus.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/OrderDiscountSource.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/OrderStatus.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Enums/TransactionStatus.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/Exceptions/PaymentException.cs`
- `src/Services/Payment/ToeicSpace.Payment.Domain/ToeicSpace.Payment.Domain.csproj`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/DependencyInjection.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Configurations/CouponConfiguration.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Configurations/CouponReservationConfiguration.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Configurations/PaymentTransactionConfiguration.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Configurations/PurchaseOrderConfiguration.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Configurations/TuitionConfiguration.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109173757_InitialPaymentCoupons.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109173757_InitialPaymentCoupons.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109174825_AddPurchaseOrders.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109174825_AddPurchaseOrders.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109175032_AddPendingOrderUniqueness.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109175032_AddPendingOrderUniqueness.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180040_AddOrderReferences.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180040_AddOrderReferences.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180420_PreserveInvalidBankAmounts.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180420_PreserveInvalidBankAmounts.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180954_TrackCourseSlotReservation.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109180954_TrackCourseSlotReservation.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109181428_AddOrderCodes.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109181428_AddOrderCodes.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109183359_AddPaymentReconciliationMetadata.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261109183359_AddPaymentReconciliationMetadata.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261112073932_AddPromotionOrderSnapshots.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261112073932_AddPromotionOrderSnapshots.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261112075648_SnapshotPromotionExpiry.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261112075648_SnapshotPromotionExpiry.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261119162057_AddClassTuition.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261119162057_AddClassTuition.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261124165017_AddLmsActivityOutbox.Designer.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/20261124165017_AddLmsActivityOutbox.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Migrations/PaymentDbContextModelSnapshot.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/PaymentDbContext.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/PaymentDbContextFactory.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Persistence/Repositories/PaymentReadRepository.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/Services/SePay/SePayWebhookProcessor.cs`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/ToeicSpace.Payment.Infrastructure.csproj`
- `src/Services/Payment/ToeicSpace.Payment.Infrastructure/TuitionOrders.cs`
- `src/WebApps/ToeicSpace.Web/Models/Payment/__Placeholder.cs`
- `tests/Services/Payment/ToeicSpace.Payment.Tests/ToeicSpace.Payment.Tests.csproj`
- `tests/Services/Payment/ToeicSpace.Payment.Tests/TuitionMySqlTests.cs`
- `tests/Services/Payment/ToeicSpace.Payment.Tests/TuitionTests.cs`
- `tests/Services/Payment/ToeicSpace.Payment.Tests/TuitionWorkflowTests.cs`
- `tests/Services/Payment/ToeicSpace.Payment.Tests/WebhookAuthTests.cs`

## Đã sửa

- `.env.example`
- `.github/workflows/ci.yml`
- `README.md`
- `ToeicSpace.slnx`
- `docker-compose.yml`
- `docs/LMS_DOCKER_SETUP_VI.md`
- `docs/USER_MANAGEMENT.md`
- `docs/content-modules.md`
- `docs/folder-structure.md`
- `docs/lms-handoff.md`
- `docs/lms-phase-1.md`
- `docs/notification-service.md`
- `scripts/docker-migrate.sh`
- `scripts/start-lms.sh`
- `src/ApiGateways/ToeicSpace.ApiGateway/Program.cs`
- `src/ApiGateways/ToeicSpace.ApiGateway/appsettings.json`
- `src/BuildingBlocks/SharedOutbox/LmsOutbox.cs`
- `src/BuildingBlocks/ToeicSpace.BuildingBlocks.Messaging/Events/LmsActivityIntegrationEvent.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/DTOs/Classes/ClassDto.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/DTOs/Enrollments/ClassEnrollmentDto.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Classes/Commands/CreateClass/CreateClassCommand.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Classes/Commands/CreateClass/CreateClassHandler.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Classes/Commands/UpdateClass/UpdateClassCommand.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Classes/Commands/UpdateClass/UpdateClassHandler.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Enrollments/Commands/EnrollStudent/EnrollStudentHandler.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Enrollments/Queries/GetClassEnrollments/GetClassEnrollmentsHandler.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Features/Enrollments/Queries/GetTeacherClassStudents/GetTeacherClassStudentsHandler.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Interfaces/Repositories/IEnrollmentRepository.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Mappings/ClassMappingExtensions.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Mappings/EnrollmentMappingExtensions.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Application/Services/StudentEligibilityService.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Domain/Entities/Class.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Infrastructure/Persistence/Migrations/ClassroomDbContextModelSnapshot.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Infrastructure/Persistence/Repositories/EnrollmentRepository.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Infrastructure/Services/Scheduling/EnrollmentConflictPreviewService.cs`
- `src/Services/Content/ToeicSpace.Content.Domain/Entities/Course.cs`
- `src/Services/Content/ToeicSpace.Content.Domain/Entities/CourseEnrollment.cs`
- `src/Services/Content/ToeicSpace.Content.Domain/ToeicSpace.Content.Domain.csproj`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Configurations/CourseConfiguration.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Configurations/CourseEnrollmentConfiguration.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/ContentDbContext.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Migrations/ContentDbContextModelSnapshot.cs`
- `src/Services/Identity/ToeicSpace.Identity.API/Controllers/AdminUsersController.cs`
- `src/Services/Identity/ToeicSpace.Identity.API/Controllers/AuthController.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/DTOs/Users/CreateUserResult.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/DTOs/Users/UserStatisticsResult.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ChangeUserStatus/ChangeUserStatusHandler.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ChangeUserStatus/ChangeUserStatusValidator.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/CreateUser/CreateUserCommand.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/CreateUser/CreateUserHandler.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/CreateUser/CreateUserValidator.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Queries/GetUserStatistics/GetUserStatisticsHandler.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Models/UserCounts.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Services/UserAdministrationRules.cs`
- `src/Services/Identity/ToeicSpace.Identity.Domain/Enums/TokenType.cs`
- `src/Services/Identity/ToeicSpace.Identity.Domain/Enums/UserStatus.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Consumers/StudentSynchronizationRequestedConsumer.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/DependencyInjection.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Persistence/IdentityDbContext.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Persistence/Repositories/UserRepository.cs`
- `src/Services/Notification/ToeicSpace.Notification.Infrastructure/Consumers/LmsActivityConsumer.cs`
- `tests/Services/Classroom/ToeicSpace.Classroom.Tests/ClassManagementTests.cs`
- `tests/Services/Classroom/ToeicSpace.Classroom.Tests/EnrollmentImportTests.cs`
- `tests/Services/Classroom/ToeicSpace.Classroom.Tests/EnrollmentTests.cs`
- `tests/Services/Classroom/ToeicSpace.Classroom.Tests/StudentConflictPreviewTests.cs`
- `tests/UnitTests/ToeicSpace.Identity.Application.UnitTests/Support/IdentityTestContext.cs`
- `tests/UnitTests/ToeicSpace.Identity.Application.UnitTests/Users/UserDirectoryHandlerTests.cs`
- `tests/UnitTests/ToeicSpace.Identity.Application.UnitTests/Users/UserManagementTestContext.cs`

## Đã thêm

- `docs/lms-refactor-report.md`
- `src/Services/Classroom/ToeicSpace.Classroom.Infrastructure/Persistence/Migrations/20261211064023_AddClassCapacity.Designer.cs`
- `src/Services/Classroom/ToeicSpace.Classroom.Infrastructure/Persistence/Migrations/20261211064023_AddClassCapacity.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Migrations/20261211063832_RetireCourseCommerce.Designer.cs`
- `src/Services/Content/ToeicSpace.Content.Infrastructure/Persistence/Migrations/20261211063832_RetireCourseCommerce.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ActivateAccount/ActivateAccountCommand.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ActivateAccount/ActivateAccountHandler.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ActivateAccount/ActivateAccountValidator.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ResendActivation/ResendActivationCommand.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Features/Users/Commands/ResendActivation/ResendActivationHandler.cs`
- `src/Services/Identity/ToeicSpace.Identity.Application/Interfaces/Security/IAccountActivation.cs`
- `src/Services/Identity/ToeicSpace.Identity.Infrastructure/Services/Security/AccountActivation.cs`
