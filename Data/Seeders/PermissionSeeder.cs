
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Data.Seeders;

/// <summary>
/// Seeder quyền cho Thư viện điện tử tỉnh Phú Thọ.
///
/// - Chạy nhiều lần không tạo quyền trùng.
/// - Đối chiếu theo Code.
/// - Chỉ bổ sung quyền còn thiếu và cập nhật Name, Group.
/// - Không xóa quyền, vai trò, tài khoản hoặc dữ liệu nghiệp vụ.
/// - Không tự động gán quyền cho tài khoản hoặc vai trò.
/// - Không tạo quyền Membership.* hoặc Borrow.*.
/// - Giữ nguyên Id, Code và IsActive của quyền đã tồn tại.
/// </summary>
public static class PermissionSeeder
{
    private sealed record PermissionDefinition(
        string Code,
        string Name,
        string Group);

    private static readonly PermissionDefinition[] Definitions =
        BuildDefinitions();

    private static PermissionDefinition[] BuildDefinitions()
    {
        var items = new List<PermissionDefinition>();

        void Add(string code, string name, string group)
        {
            items.Add(new PermissionDefinition(code, name, group));
        }

        void AddCrud(
            string prefix,
            string label,
            string group)
        {
            Add($"{prefix}.View", $"Xem {label}", group);
            Add($"{prefix}.Create", $"Thêm {label}", group);
            Add($"{prefix}.Edit", $"Sửa {label}", group);
            Add($"{prefix}.Delete", $"Xóa {label}", group);
        }

        // =====================================================
        // 1. QUẢN LÝ TÀI LIỆU VÀ DANH MỤC THƯ VIỆN
        // =====================================================

        AddCrud(
            "Books",
            "tài liệu",
            "Quản lý tài liệu");

        AddCrud(
            "Authors",
            "tác giả",
            "Quản lý tác giả");

        AddCrud(
            "Categories",
            "danh mục tài liệu",
            "Phân loại tài liệu");

        AddCrud(
            "Publishers",
            "nhà xuất bản",
            "Quản lý nhà xuất bản");

        AddCrud(
            "Subjects",
            "chủ đề biên mục",
            "Quản lý chủ đề");

        // =====================================================
        // 1.1. QUẢN LÝ KHO LƯU TRỮ
        // =====================================================
        // Không khai báo Warehouses.Delete vì hiện tại hệ thống
        // không có chức năng xóa vật lý kho.
        // Việc gỡ tài liệu khỏi kho thuộc quyền Warehouses.Edit.

        Add(
            "Warehouses.View",
            "Xem danh sách và chi tiết kho",
            "Quản lý kho lưu trữ");

        Add(
            "Warehouses.Create",
            "Thêm kho lưu trữ",
            "Quản lý kho lưu trữ");

        Add(
            "Warehouses.Edit",
            "Sửa kho và quản lý tài liệu trong kho",
            "Quản lý kho lưu trữ");

        // =====================================================
        // 2. BIÊN MỤC MARC21
        // =====================================================

        Add(
            "Marc21.View",
            "Xem biên mục MARC21",
            "Biên mục MARC21");

        Add(
            "Marc21.Export",
            "Xuất dữ liệu MARC21",
            "Biên mục MARC21");

        Add(
            "Marc21.Regenerate",
            "Tạo lại dữ liệu MARC21",
            "Biên mục MARC21");

        Add(
            "Marc21.Edit",
            "Sửa dữ liệu MARC21",
            "Biên mục MARC21");

        Add(
            "Marc21.Delete",
            "Xóa dữ liệu MARC21",
            "Biên mục MARC21");

        // =====================================================
        // 3. QUẢN LÝ TÀI KHOẢN BẠN ĐỌC
        // =====================================================

        Add(
            "Users.View",
            "Xem danh sách tài khoản",
            "Quản lý bạn đọc");

        Add(
            "Users.Approve",
            "Duyệt tài khoản",
            "Quản lý bạn đọc");

        Add(
            "Users.Lock",
            "Khóa hoặc mở khóa tài khoản",
            "Quản lý bạn đọc");

        Add(
            "Users.Password.Reset",
            "Đặt lại mật khẩu",
            "Quản lý bạn đọc");

        Add(
            "Users.Delete",
            "Vô hiệu hóa tài khoản",
            "Quản lý bạn đọc");

        Add(
            "Users.Restore",
            "Khôi phục tài khoản",
            "Quản lý bạn đọc");

        Add(
            "Users.CitizenImage.View",
            "Xem ảnh giấy tờ bạn đọc",
            "Quản lý bạn đọc");

        // Quản lý cán bộ được giới hạn riêng cho Admin
        // thông qua [Authorize(Roles = "Admin")].
        // Không tạo nhóm quyền Staff.* trong Seeder này.

        // =====================================================
        // 4. DIỄN ĐÀN BẠN ĐỌC
        // =====================================================

        const string forumGroup = "Diễn đàn bạn đọc";

        // 4.1. Danh mục diễn đàn

        Add(
            "Forum.Categories.View",
            "Xem danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Create",
            "Thêm danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Edit",
            "Sửa danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Delete",
            "Xóa danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Restore",
            "Khôi phục danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Hide",
            "Ẩn danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.Lock",
            "Khóa danh mục diễn đàn",
            forumGroup);

        Add(
            "Forum.Categories.PermanentDelete",
            "Xóa vĩnh viễn danh mục diễn đàn",
            forumGroup);

        // 4.2. Chủ đề diễn đàn

        Add(
            "Forum.Topics.View",
            "Xem chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Create",
            "Tạo chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Edit",
            "Sửa chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Pin",
            "Ghim chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Lock",
            "Khóa chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Unlock",
            "Mở khóa chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Delete",
            "Xóa chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.Restore",
            "Khôi phục chủ đề diễn đàn",
            forumGroup);

        Add(
            "Forum.Topics.PermanentDelete",
            "Xóa vĩnh viễn chủ đề diễn đàn",
            forumGroup);

        // 4.3. Bài viết diễn đàn

        Add(
            "Forum.Posts.View",
            "Xem bài viết diễn đàn",
            forumGroup);

        Add(
            "Forum.Posts.Create",
            "Tạo bài viết diễn đàn",
            forumGroup);

        Add(
            "Forum.Posts.Edit",
            "Sửa bài viết diễn đàn",
            forumGroup);

        Add(
            "Forum.Posts.Delete",
            "Xóa bài viết diễn đàn",
            forumGroup);

        Add(
            "Forum.Posts.Restore",
            "Khôi phục bài viết diễn đàn",
            forumGroup);

        Add(
            "Forum.Posts.PermanentDelete",
            "Xóa vĩnh viễn bài viết diễn đàn",
            forumGroup);

        // 4.4. Báo cáo vi phạm diễn đàn

        Add(
            "Forum.Reports.View",
            "Xem báo cáo vi phạm diễn đàn",
            forumGroup);

        Add(
            "Forum.Reports.Review",
            "Xem xét báo cáo diễn đàn",
            forumGroup);

        Add(
            "Forum.Reports.Reject",
            "Từ chối báo cáo diễn đàn",
            forumGroup);

        Add(
            "Forum.Reports.Resolve",
            "Giải quyết báo cáo diễn đàn",
            forumGroup);

        Add(
            "Forum.Reports.HidePost",
            "Ẩn bài viết bị báo cáo",
            forumGroup);

        Add(
            "Forum.Reports.Reopen",
            "Mở lại báo cáo diễn đàn",
            forumGroup);

        // 4.5. Thống kê diễn đàn

        Add(
            "Forum.Statistics.View",
            "Xem thống kê diễn đàn",
            forumGroup);

        // =====================================================
        // 5. KIỂM DUYỆT NỘI DUNG
        // =====================================================

        Add(
            "BannedWords.View",
            "Xem từ ngữ bị cấm",
            "Kiểm duyệt nội dung");

        Add(
            "BannedWords.Create",
            "Thêm từ ngữ bị cấm",
            "Kiểm duyệt nội dung");

        Add(
            "BannedWords.Edit",
            "Sửa từ ngữ bị cấm",
            "Kiểm duyệt nội dung");

        Add(
            "BannedWords.Delete",
            "Xóa từ ngữ bị cấm",
            "Kiểm duyệt nội dung");

        Add(
            "Reports.View",
            "Xem báo cáo vi phạm",
            "Kiểm duyệt nội dung");

        Add(
            "Reports.Resolve",
            "Xử lý báo cáo vi phạm",
            "Kiểm duyệt nội dung");

        Add(
            "Reports.Delete",
            "Xóa báo cáo vi phạm",
            "Kiểm duyệt nội dung");

        // =====================================================
        // 6. QUẢN LÝ TIN TỨC
        // =====================================================

        Add(
            "News.View",
            "Xem tin tức",
            "Quản lý tin tức");

        Add(
            "News.Create",
            "Thêm tin tức",
            "Quản lý tin tức");

        Add(
            "News.Edit",
            "Sửa tin tức",
            "Quản lý tin tức");

        Add(
            "News.Delete",
            "Xóa tin tức",
            "Quản lý tin tức");

        Add(
            "News.Restore",
            "Khôi phục tin tức",
            "Quản lý tin tức");

        Add(
            "News.ContentImage.Upload",
            "Tải ảnh nội dung tin tức",
            "Quản lý tin tức");

        AddCrud(
            "NewsCategories",
            "danh mục tin tức",
            "Danh mục tin tức");

        // =====================================================
        // 7. QUẢN LÝ GIAO DIỆN VÀ TRANG NỘI DUNG
        // =====================================================

        Add(
            "Homepage.View",
            "Xem cấu hình trang chủ",
            "Quản lý giao diện");

        Add(
            "Homepage.Edit",
            "Sửa cấu hình trang chủ",
            "Quản lý giao diện");

        Add(
            "Footer.View",
            "Xem cấu hình chân trang",
            "Quản lý giao diện");

        Add(
            "Footer.Edit",
            "Sửa cấu hình chân trang",
            "Quản lý giao diện");

        Add(
            "SiteConfiguration.View",
            "Xem cấu hình hệ thống",
            "Quản lý giao diện");

        Add(
            "SiteConfiguration.Edit",
            "Sửa cấu hình hệ thống",
            "Quản lý giao diện");

        Add(
            "SitePages.View",
            "Xem trang nội dung",
            "Quản lý trang nội dung");

        Add(
            "SitePages.Create",
            "Thêm trang nội dung",
            "Quản lý trang nội dung");

        Add(
            "SitePages.Edit",
            "Sửa trang nội dung",
            "Quản lý trang nội dung");

        Add(
            "SitePages.Publish",
            "Xuất bản trang nội dung",
            "Quản lý trang nội dung");

        Add(
            "SitePages.ContentImage.Upload",
            "Tải ảnh nội dung trang",
            "Quản lý trang nội dung");

        // =====================================================
        // 8. THÔNG BÁO HỆ THỐNG
        // =====================================================

        Add(
            "SystemNotifications.View",
            "Xem thông báo hệ thống",
            "Thông báo hệ thống");

        Add(
            "SystemNotifications.Send",
            "Gửi thông báo hệ thống",
            "Thông báo hệ thống");

        Add(
            "SystemNotifications.Edit",
            "Sửa thông báo hệ thống",
            "Thông báo hệ thống");

        Add(
            "SystemNotifications.Delete",
            "Xóa thông báo hệ thống",
            "Thông báo hệ thống");

        // =====================================================
        // KIỂM TRA MÃ QUYỀN TRÙNG
        // =====================================================

        var duplicates = items
            .GroupBy(
                x => x.Code,
                StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();

        if (duplicates.Length > 0)
        {
            throw new InvalidOperationException(
                "PermissionSeeder có mã quyền trùng: " +
                string.Join(", ", duplicates));
        }

        return items.ToArray();
    }

    /// <summary>
    /// Bổ sung quyền còn thiếu và cập nhật tên/nhóm quyền.
    /// Không xóa dữ liệu hiện có và không tự cấp quyền.
    /// </summary>
    public static async Task SeedAsync(
        AppDbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var existingPermissions = await context.Permissions
            .ToListAsync(cancellationToken);

        var permissionsByCode =
            new Dictionary<string, Permission>(
                StringComparer.OrdinalIgnoreCase);

        foreach (var permission in existingPermissions)
        {
            var code = (permission.Code ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            if (!permissionsByCode.TryAdd(code, permission))
            {
                throw new InvalidOperationException(
                    $"Bảng Permissions đang có mã quyền trùng '{code}'. " +
                    "Seeder đã dừng và không tự xóa dữ liệu.");
            }
        }

        var changed = false;

        foreach (var definition in Definitions)
        {
            if (!permissionsByCode.TryGetValue(
                    definition.Code,
                    out var permission))
            {
                permission = new Permission
                {
                    Id = Guid.NewGuid().ToString(),
                    Code = definition.Code,
                    Name = definition.Name,
                    Group = definition.Group,
                    IsActive = true
                };

                context.Permissions.Add(permission);

                permissionsByCode.Add(
                    definition.Code,
                    permission);

                changed = true;
                continue;
            }

            // Giữ nguyên Id, Code và IsActive của quyền đã có.
            if (permission.Name != definition.Name)
            {
                permission.Name = definition.Name;
                changed = true;
            }

            if (permission.Group != definition.Group)
            {
                permission.Group = definition.Group;
                changed = true;
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync(
                cancellationToken);
        }
    }
}
