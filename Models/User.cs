
using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Models.Membership;
using ThuVienDienTuApi.Models.Organization;
using ThuVienDienTuApi.Models.Social;
using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Tài khoản người dùng của hệ thống.
    ///
    /// LƯU Ý:
    /// - Role hiện tại được giữ lại để tương thích với hệ thống cũ.
    /// - UserRoles là hệ thống RBAC mới, dùng để quản lý nhiều vai trò
    ///   và quyền chi tiết.
    ///
    /// Role legacy:
    /// - User  : Bạn đọc
    /// - Staff : Nhân viên
    /// - Admin : Quản trị viên
    ///
    /// Status:
    /// - Pending
    /// - Approved
    /// - Rejected
    /// - Locked
    /// - Deleted
    ///
    /// Deleted là soft delete, không xóa dữ liệu vật lý.
    /// </summary>
    public class User
    {
        // ============================================================
        // THÔNG TIN CƠ BẢN
        // ============================================================

        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        /// <summary>
        /// Số CCCD không bắt buộc.
        /// Không yêu cầu khi đăng ký tài khoản bạn đọc thông thường.
        /// Giữ lại để tương thích với dữ liệu tài khoản cũ
        /// và nghiệp vụ xác minh bạn đọc nếu được phê duyệt.
        /// </summary>
        [StringLength(12)]
        public string? CitizenId { get; set; }

        [DataType(DataType.Date)]
        public DateTime? DateOfBirth { get; set; }

        [StringLength(10)]
        public string? Gender { get; set; }

        [Required]
        [StringLength(15)]
        public string PhoneNumber { get; set; } = string.Empty;

        [EmailAddress]
        [StringLength(255)]
        public string? Email { get; set; }


        // ============================================================
        // GIẤY TỜ
        // ============================================================

        /// <summary>
        /// Đường dẫn ảnh CCCD.
        /// Không bắt buộc đối với tài khoản mới.
        /// Giữ lại dữ liệu ảnh của tài khoản cũ.
        /// </summary>
        [StringLength(255)]
        public string? CitizenIdImage { get; set; }

        [StringLength(255)]
        public string? SelfieImage { get; set; }


        // ============================================================
        // MẬT KHẨU / BẢO MẬT
        // ============================================================

        [StringLength(255)]
        public string? PasswordHash { get; set; }

        // ============================================================
        // PASSWORD RECOVERY - KHÔI PHỤC MẬT KHẨU
        // ============================================================

        /// <summary>
        /// Mã khôi phục đã được hash bằng BCrypt.
        /// Không bao giờ lưu mã gốc.
        /// null nghĩa là bạn đọc chưa thiết lập mã khôi phục.
        /// </summary>
        [StringLength(255)]
        public string? RecoveryCodeHash { get; set; }

        /// <summary>
        /// Thời điểm thiết lập hoặc thay đổi mã khôi phục.
        /// </summary>
        public DateTime? RecoveryCodeUpdatedAt { get; set; }


        /// <summary>
        /// Tài khoản đã có mật khẩu hay chưa.
        /// </summary>
        public bool HasPassword { get; set; }

        /// <summary>
        /// Cho phép tài khoản đăng nhập hay không.
        /// </summary>
        public bool IsActive { get; set; } = true;

        // ============================================================
        // XÁC NHẬN ĐIỀU KHOẢN / CHÍNH SÁCH BẢO MẬT
        // ============================================================

        /// <summary>
        /// Người dùng đã xác nhận đồng ý điều khoản hay chưa.
        /// Tài khoản cũ mặc định false, không ảnh hưởng đăng nhập.
        /// </summary>
        public bool TermsAccepted { get; set; } = false;

        /// <summary>
        /// Thời điểm người dùng xác nhận đồng ý.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime? TermsAcceptedAt { get; set; }

        /// <summary>
        /// Phiên bản điều khoản mà người dùng đã chấp nhận.
        /// </summary>
        [StringLength(20)]
        public string? TermsVersion { get; set; }


        /// <summary>
        /// Bắt buộc người dùng đổi mật khẩu ở lần đăng nhập tiếp theo.
        /// </summary>
        public bool MustChangePassword { get; set; }

        /// <summary>
        /// Thời điểm thay đổi mật khẩu gần nhất.
        /// </summary>
        public DateTime? PasswordChangedAt { get; set; }

        /// <summary>
        /// Thời điểm đăng nhập gần nhất.
        /// </summary>
        public DateTime? LastLoginAt { get; set; }

        /// <summary>
        /// IP của lần đăng nhập gần nhất.
        /// </summary>
        [StringLength(100)]
        public string? LastLoginIp { get; set; }


        // ============================================================
        // MFA - XÁC THỰC HAI LỚP OFFLINE (TOTP)
        // ============================================================

        /// <summary>
        /// Tài khoản đã kích hoạt xác thực hai lớp MFA hay chưa.
        ///
        /// Mặc định false để không ảnh hưởng tài khoản hiện có.
        /// Chỉ triển khai MFA cho Admin và Staff.
        /// </summary>
        public bool IsMfaEnabled { get; set; } = false;

        /// <summary>
        /// Secret TOTP đã được mã hóa bằng ASP.NET Core Data Protection.
        ///
        /// Tuyệt đối không lưu secret dạng văn bản thuần.
        /// Chỉ giải mã trong dịch vụ MFA phía server khi cần xác thực.
        /// </summary>
        [StringLength(2048)]
        public string? MfaSecretProtected { get; set; }

        /// <summary>
        /// Secret TOTP tạm thời trong quá trình đăng ký MFA.
        ///
        /// Chỉ chuyển sang MfaSecretProtected sau khi người dùng
        /// nhập đúng mã OTP xác nhận đăng ký.
        /// </summary>
        [StringLength(2048)]
        public string? MfaPendingSecretProtected { get; set; }

        /// <summary>
        /// Thời hạn của Secret MFA đang chờ xác nhận.
        /// Lưu theo UTC.
        ///
        /// Secret đăng ký sẽ hết hạn sau 10 phút.
        /// Khi hết hạn, người dùng phải bắt đầu đăng ký lại.
        /// </summary>
        public DateTime? MfaPendingExpiresAt { get; set; }

        /// <summary>
        /// Thời điểm kích hoạt MFA thành công.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime? MfaEnabledAt { get; set; }

        /// <summary>
        /// Unix time step của mã TOTP đã sử dụng gần nhất.
        ///
        /// Dùng để ngăn sử dụng lại cùng một mã OTP.
        /// Việc cập nhật phải được thực hiện nguyên tử trong database
        /// khi xác thực OTP để tránh hai request đồng thời vượt qua.
        /// </summary>
        public long? MfaLastUsedTimeStep { get; set; }


        // ============================================================
        // ROLE LEGACY / TRẠNG THÁI
        // ============================================================

        /// <summary>
        /// Role legacy được giữ lại để tương thích với hệ thống hiện tại.
        ///
        /// Giá trị hiện tại:
        /// - User
        /// - Staff
        /// - Admin
        ///
        /// Không sử dụng property này cho các quyền chi tiết mới.
        /// Hệ thống RBAC mới sử dụng UserRoles.
        /// </summary>
        [Required]
        [StringLength(20)]
        public string Role { get; set; } = "User";

        /// <summary>
        /// Trạng thái tài khoản.
        /// </summary>
        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "Pending";


        // ============================================================
        // THÔNG TIN BẠN ĐỌC
        // ============================================================

        [StringLength(200)]
        public string? Organization { get; set; }

        [StringLength(50)]
        public string? ReaderType { get; set; }

        [StringLength(255)]
        public string? Avatar { get; set; }


        // ============================================================
        // AUDIT
        // ============================================================

        /// <summary>
        /// Thời điểm tạo tài khoản.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Thời điểm cập nhật gần nhất.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// Người tạo tài khoản.
        /// </summary>
        [StringLength(100)]
        public string? CreatedBy { get; set; }

        /// <summary>
        /// Người cập nhật tài khoản.
        /// </summary>
        [StringLength(100)]
        public string? UpdatedBy { get; set; }

        /// <summary>
        /// Thời điểm tài khoản được duyệt.
        /// </summary>
        public DateTime? ApprovedAt { get; set; }

        /// <summary>
        /// Người duyệt tài khoản.
        /// </summary>
        [StringLength(100)]
        public string? ApprovedBy { get; set; }


        // ============================================================
        // ROLE / PERMISSION - RBAC
        // ============================================================

        /// <summary>
        /// Các Role được gán cho tài khoản.
        ///
        /// Một User có thể có nhiều Role.
        ///
        /// Ví dụ:
        /// - Cán bộ biên mục
        /// - Cán bộ kiểm duyệt
        ///
        /// Role cung cấp bộ quyền mặc định.
        /// </summary>
        public ICollection<UserRole> UserRoles { get; set; }
            = new List<UserRole>();

        /// <summary>
        /// Các quyền được cấp trực tiếp cho tài khoản.
        ///
        /// Đây là quyền thực tế mà Admin có thể tích/bỏ tích
        /// khi tạo hoặc chỉnh sửa tài khoản cán bộ.
        ///
        /// Ví dụ:
        /// - Books.View
        /// - Books.Create
        /// - Books.Edit
        /// - Marc.View
        /// - Marc.Edit
        ///
        /// Không cần tạo Role mới chỉ để cấp thêm một quyền riêng
        /// cho một cán bộ.
        /// </summary>
        public ICollection<UserPermission> UserPermissions { get; set; }
            = new List<UserPermission>();


        // ============================================================
        // BOOKMARK / COMMENT / FAVORITE
        // ============================================================

        public ICollection<Bookmark> Bookmarks { get; set; }
            = new List<Bookmark>();

        public ICollection<Comment> Comments { get; set; }
            = new List<Comment>();

        public ICollection<Favorite> Favorites { get; set; }
            = new List<Favorite>();


        // ============================================================
        // WALLET
        // ============================================================

        public UserWallet Wallet { get; set; } = null!;


        // ============================================================
        // RENTAL / COIN
        // ============================================================

        public ICollection<BookRental> Rentals { get; set; }
            = new List<BookRental>();

        public ICollection<CoinTransaction> CoinTransactions { get; set; }
            = new List<CoinTransaction>();


        // ============================================================
        // FRIEND
        // ============================================================

        public ICollection<FriendRequest> SentFriendRequests { get; set; }
            = new List<FriendRequest>();

        public ICollection<FriendRequest> ReceivedFriendRequests { get; set; }
            = new List<FriendRequest>();

        public ICollection<Friend> Friends1 { get; set; }
            = new List<Friend>();

        public ICollection<Friend> Friends2 { get; set; }
            = new List<Friend>();


        // ============================================================
        // MESSAGE
        // ============================================================

        public ICollection<Message> SentMessages { get; set; }
            = new List<Message>();

        public ICollection<Message> ReceivedMessages { get; set; }
            = new List<Message>();


        // ============================================================
        // MEMBERSHIP
        // ============================================================

        public ICollection<UserMembership> Memberships { get; set; }
            = new List<UserMembership>();


        // ============================================================
        // BORROW
        // ============================================================

        public ICollection<BookBorrow> Borrows { get; set; }
            = new List<BookBorrow>();


        // ============================================================
        // ORGANIZATION
        // ============================================================

        public ICollection<UserOrganization> Organizations { get; set; }
            = new List<UserOrganization>();
    }
}
