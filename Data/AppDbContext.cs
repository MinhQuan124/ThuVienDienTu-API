        // Data/AppDbContext.cs
        using Microsoft.EntityFrameworkCore;
        using ThuVienDienTuApi.Models;
        using ThuVienDienTuApi.Models.Cart;
        using ThuVienDienTuApi.Models.Forum;
        using ThuVienDienTuApi.Models.Membership;
        using ThuVienDienTuApi.Models.News;
        using ThuVienDienTuApi.Models.Notifications;
        using ThuVienDienTuApi.Models.Organization;
        using ThuVienDienTuApi.Models.Payments;
        using ThuVienDienTuApi.Models.Social;
        using ThuVienDienTuApi.Models.Transactions;
        using ThuVienDienTuApi.Models.UserSecurity;
    using ThuVienDienTuApi.Models.ContentModeration;
using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.Data
        {
            public class AppDbContext : DbContext
            {
                public AppDbContext(DbContextOptions<AppDbContext> options)
                    : base(options) { }

                public DbSet<Book> Books => Set<Book>();
        public DbSet<Warehouse> Warehouses => Set<Warehouse>();
        public DbSet<Author> Authors => Set<Author>();
                public DbSet<Category> Categories => Set<Category>();
                public DbSet<Publisher> Publishers => Set<Publisher>();
                public DbSet<Subject> Subjects => Set<Subject>();

                public DbSet<BookSubject> BookSubjects => Set<BookSubject>();

                // ===== Book many-to-many relations =====
                public DbSet<BookAuthor> BookAuthors => Set<BookAuthor>();
                public DbSet<BookCategory> BookCategories => Set<BookCategory>();
                public DbSet<BookPublisher> BookPublishers => Set<BookPublisher>();
        public DbSet<BookBorrow> BookBorrows { get; set; }
        public DbSet<Page> Pages => Set<Page>();
                public DbSet<User> Users => Set<User>();

                // ============================================================
                // ROLE / PERMISSION (RBAC)
                // ============================================================

                public DbSet<Role> Roles => Set<Role>();
                public DbSet<Permission> Permissions => Set<Permission>();
                public DbSet<UserRole> UserRoles => Set<UserRole>();
                public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
                public DbSet<UserPermission> UserPermissions => Set<UserPermission>();

                public DbSet<AdminLoginLog> AdminLoginLogs => Set<AdminLoginLog>();
        // ============================================================
        // SYSTEM ACTIVITY LOGS
        // ============================================================

        public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
        public DbSet<SystemUpdateLog> SystemUpdateLogs
         => Set<SystemUpdateLog>();

        public DbSet<SystemErrorLog> SystemErrorLogs => Set<SystemErrorLog>();
        // ============================================================
        // MFA RECOVERY CODES
        // ============================================================

        public DbSet<UserMfaRecoveryCode> UserMfaRecoveryCodes
            => Set<UserMfaRecoveryCode>();

        public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
            public DbSet<BookRating> BookRatings => Set<BookRating>();
            public DbSet<Comment> Comments => Set<Comment>();
            public DbSet<BannedWord> BannedWords => Set<BannedWord>();
            public DbSet<CommentReaction> CommentReactions => Set<CommentReaction>();
            public DbSet<Favorite> Favorites => Set<Favorite>();

            public DbSet<UserBookRead> UserBookReads => Set<UserBookRead>();

        // Quản lý mã/slot giới hạn lượt đọc đồng thời của từng sách
        public DbSet<BookReadingSlot> BookReadingSlots => Set<BookReadingSlot>();
        public DbSet<ReadingHistory> ReadingHistories => Set<ReadingHistory>();
                public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
                public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();

                public DbSet<BookNote> BookNotes => Set<BookNote>();

                public DbSet<UserWallet> UserWallets { get; set; }
                public DbSet<WalletTransaction> WalletTransactions { get; set; }
                public DbSet<BookRental> BookRentals { get; set; }
                public DbSet<RentalPlan> RentalPlans { get; set; }

                //Dien dan
                public DbSet<ForumCategory> ForumCategories { get; set; }
                public DbSet<ForumTopic> ForumTopics { get; set; }
                public DbSet<ForumPost> ForumPosts { get; set; }
                public DbSet<ForumReport> ForumReports { get; set; }
                public DbSet<ForumPostReaction> ForumPostReactions { get; set; }
                public DbSet<ForumTag> ForumTags { get; set; }
                public DbSet<ForumTopicTag> ForumTopicTags { get; set; }
                public DbSet<Notification> Notifications { get; set; }
                public DbSet<Cart> Carts => Set<Cart>();
                public DbSet<CartItem> CartItems => Set<CartItem>();

                public DbSet<Statistic> Statistics => Set<Statistic>();
                public DbSet<Report> Reports { get; set; }

                public DbSet<Friend> Friends { get; set; }
                public DbSet<FriendRequest> FriendRequests { get; set; }
                public DbSet<Message> Messages { get; set; }

                public DbSet<MembershipPlan> MembershipPlans { get; set; }

                public DbSet<UserMembership> UserMemberships { get; set; }

                public DbSet<Organization> Organizations { get; set; }

                public DbSet<UserOrganization> UserOrganizations { get; set; }

                public DbSet<TopupOrder> TopupOrders => Set<TopupOrder>();

                public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

                public DbSet<PaymentQueue> PaymentQueues => Set<PaymentQueue>();

                public DbSet<PaymentSettings> PaymentSettings => Set<PaymentSettings>();

                public DbSet<PaymentPackage> PaymentPackages
                    => Set<PaymentPackage>();


                public DbSet<MarcRecord> MarcRecords
            => Set<MarcRecord>();

                public DbSet<MarcSubfield> MarcSubfields
                    => Set<MarcSubfield>();

                //News
                public DbSet<NewsArticle> NewsArticles { get; set; }
            = null!;

                public DbSet<NewsCategory> NewsCategories { get; set; }
                    = null!;


                public DbSet<SiteConfiguration> SiteConfigurations
                    => Set<SiteConfiguration>();

                public DbSet<SitePage> SitePages => Set<SitePage>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                    base.OnModelCreating(modelBuilder);

            // ============================================================
            // QUAN HỆ SÁCH - KHO LƯU TRỮ
            // ============================================================

            modelBuilder.Entity<Book>()
                .HasOne(b => b.Warehouse)
                .WithMany()
                .HasForeignKey(b => b.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Book>()
                .HasIndex(b => b.WarehouseId)
                .HasDatabaseName("IX_Books_WarehouseId");


            // ============================================================
            // WAREHOUSE - QUẢN LÝ KHO LƯU TRỮ
            // ============================================================

            modelBuilder.Entity<Warehouse>(entity =>
            {
                entity.ToTable("Warehouses");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .HasMaxLength(450)
                    .IsRequired();

                entity.Property(x => x.Code)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.Name)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.Description)
                    .HasMaxLength(1000);

                entity.Property(x => x.Location)
                    .HasMaxLength(500);

                entity.Property(x => x.ManagerName)
                    .HasMaxLength(200);

                entity.Property(x => x.IsActive)
                    .HasDefaultValue(true)
                    .IsRequired();

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.UpdatedAt)
                    .HasColumnType("datetime2");

                // ========================================================
                // CẤU HÌNH SỐ ĐĂNG KÝ CÁ BIỆT
                // ========================================================

                // Tiền tố mã đăng ký của từng kho.
                // Ví dụ: CA, CB, KHO01.
                entity.Property(x => x.AccessionPrefix)
                    .HasMaxLength(12)
                    .HasDefaultValue(string.Empty)
                    .IsRequired();

                // Số thứ tự tiếp theo cần cấp.
                entity.Property(x => x.NextAccessionNumber)
                    .HasColumnType("bigint")
                    .HasDefaultValue(1L)
                    .IsRequired();

                // Số chữ số của phần số.
                // Ví dụ 6: CA000001.
                entity.Property(x => x.AccessionNumberLength)
                    .HasDefaultValue(6)
                    .IsRequired();

                // ========================================================
                // INDEX
                // ========================================================

                // Mã kho không được trùng.
                entity.HasIndex(x => x.Code)
                    .IsUnique()
                    .HasDatabaseName("IX_Warehouses_Code");

                // Prefix chỉ được duy nhất khi đã được cấu hình.
                // Các kho cũ có prefix rỗng vẫn được phép tồn tại.
                entity.HasIndex(x => x.AccessionPrefix)
                    .IsUnique()
                    .HasFilter("[AccessionPrefix] <> ''")
                    .HasDatabaseName("IX_Warehouses_AccessionPrefix");

                // Tối ưu truy vấn kho đang hoạt động.
                entity.HasIndex(x => x.IsActive)
                    .HasDatabaseName("IX_Warehouses_IsActive");
            });


            // ============================================================
            // CONTENT MODERATION - BANNED WORDS
            // ============================================================

            modelBuilder.Entity<BannedWord>(entity =>
            {
                entity.ToTable("BannedWords");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Word)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.NormalizedWord)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.IsActive)
                    .IsRequired()
                    .HasDefaultValue(true);

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.CreatedBy)
                    .HasMaxLength(450)
                    .IsRequired(false);

                entity.Property(x => x.UpdatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                entity.Property(x => x.UpdatedBy)
                    .HasMaxLength(450)
                    .IsRequired(false);

                // Hỗ trợ lọc các từ đang được bật.
                entity.HasIndex(x => x.IsActive)
                    .HasDatabaseName("IX_BannedWords_IsActive");

                // Hỗ trợ tìm kiếm từ đã chuẩn hóa.
                entity.HasIndex(x => x.NormalizedWord)
                    .HasDatabaseName("IX_BannedWords_NormalizedWord");
            });


            modelBuilder.Entity<SiteConfiguration>(entity =>
                    {
                        entity.ToTable("SiteConfigurations");

                        entity.HasKey(x => x.Id);

                        entity.Property(x => x.Key)
                            .HasMaxLength(100)
                            .IsRequired();

                        entity.HasIndex(x => x.Key)
                            .IsUnique();

                        entity.Property(x => x.ValueJson)
                            .IsRequired();

                        entity.Property(x => x.UpdatedAt)
                            .IsRequired();

                        entity.Property(x => x.UpdatedBy)
                            .HasMaxLength(450);
                    });

                    //site pages
                    modelBuilder.Entity<SitePage>(entity =>
                    {
                        entity.ToTable("SitePages");

                        entity.HasKey(e => e.Id);

                        entity.Property(e => e.Title)
                            .IsRequired()
                            .HasMaxLength(200);

                        entity.Property(e => e.Slug)
                            .IsRequired()
                            .HasMaxLength(200);

                        entity.HasIndex(e => e.Slug)
                            .IsUnique();

                        entity.Property(e => e.Summary)
                            .HasMaxLength(1000);

                        entity.Property(e => e.Content)
                            .IsRequired()
                            .HasColumnType("nvarchar(max)");

                        entity.Property(e => e.MetaTitle)
                            .HasMaxLength(300);

                        entity.Property(e => e.MetaDescription)
                            .HasMaxLength(1000);

                        entity.Property(e => e.CreatedBy)
                            .HasMaxLength(450);

                        entity.Property(e => e.UpdatedBy)
                            .HasMaxLength(450);

                        entity.Property(e => e.CreatedAt)
                            .IsRequired();

                        entity.Property(e => e.UpdatedAt)
                            .IsRequired();

                        entity.Property(e => e.IsPublished)
                            .IsRequired();
                    });

                    // ===== Book relations =====
                    modelBuilder.Entity<Book>()
                        .HasOne(b => b.Author)
                        .WithMany(a => a.Books)
                        .HasForeignKey(b => b.AuthorId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<Book>()
                        .HasOne(b => b.Category)
                        .WithMany(c => c.Books)
                        .HasForeignKey(b => b.CategoryId)
                        .OnDelete(DeleteBehavior.SetNull);

                    modelBuilder.Entity<Book>()
                        .HasOne(b => b.Publisher)
                        .WithMany(p => p.Books)
                        .HasForeignKey(b => b.PublisherId)
                        .OnDelete(DeleteBehavior.SetNull);

                    // =====================================================
                    // BOOK - AUTHOR (MANY-TO-MANY)
                    // =====================================================

                    modelBuilder.Entity<BookAuthor>()
                        .HasKey(x => new
                        {
                            x.BookId,
                            x.AuthorId
                        });

                    modelBuilder.Entity<BookAuthor>()
                        .HasOne(x => x.Book)
                        .WithMany(x => x.BookAuthors)
                        .HasForeignKey(x => x.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookAuthor>()
                        .HasOne(x => x.Author)
                        .WithMany()
                        .HasForeignKey(x => x.AuthorId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<BookAuthor>()
                        .HasIndex(x => x.AuthorId);


                    // =====================================================
                    // BOOK - CATEGORY (MANY-TO-MANY)
                    // =====================================================

                    modelBuilder.Entity<BookCategory>()
                        .HasKey(x => new
                        {
                            x.BookId,
                            x.CategoryId
                        });

                    modelBuilder.Entity<BookCategory>()
                        .HasOne(x => x.Book)
                        .WithMany(x => x.BookCategories)
                        .HasForeignKey(x => x.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookCategory>()
                        .HasOne(x => x.Category)
                        .WithMany()
                        .HasForeignKey(x => x.CategoryId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<BookCategory>()
                        .HasIndex(x => x.CategoryId);


                    // =====================================================
                    // BOOK - PUBLISHER (MANY-TO-MANY)
                    // =====================================================

                    modelBuilder.Entity<BookPublisher>()
                        .HasKey(x => new
                        {
                            x.BookId,
                            x.PublisherId
                        });

                    modelBuilder.Entity<BookPublisher>()
                        .HasOne(x => x.Book)
                        .WithMany(x => x.BookPublishers)
                        .HasForeignKey(x => x.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookPublisher>()
                        .HasOne(x => x.Publisher)
                        .WithMany()
                        .HasForeignKey(x => x.PublisherId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<BookPublisher>()
                        .HasIndex(x => x.PublisherId);


                    // ===== Subject =====

                    // Chỉ cho phép trùng tên giữa các bản ghi đã xóa mềm.
                    // Các Subject đang hoạt động phải có Name duy nhất.
                    modelBuilder.Entity<Subject>()
                        .HasIndex(x => x.Name)
                        .IsUnique()
                        .HasFilter("[IsDeleted] = 0");

                    modelBuilder.Entity<BookSubject>()
                        .HasKey(x => new
                        {
                            x.BookId,
                            x.SubjectId
                        });

                    modelBuilder.Entity<BookSubject>()
                        .HasOne(x => x.Book)
                        .WithMany(x => x.BookSubjects)
                        .HasForeignKey(x => x.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookSubject>()
                        .HasOne(x => x.Subject)
                        .WithMany(x => x.BookSubjects)
                        .HasForeignKey(x => x.SubjectId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookSubject>()
                        .HasIndex(x => x.SubjectId);

                    modelBuilder.Entity<BookSubject>()
                        .HasIndex(x => x.BookId);

                    // ===== Bookmark =====
                    modelBuilder.Entity<Bookmark>()
                        .HasOne(b => b.User)
                        .WithMany(u => u.Bookmarks)
                        .HasForeignKey(b => b.UserId);

                    modelBuilder.Entity<Bookmark>()
                        .HasOne(b => b.Book)
                        .WithMany()
                        .HasForeignKey(b => b.BookId);


                    // ===== Comment =====
                    modelBuilder.Entity<Comment>()
                        .HasOne(c => c.User)
                        .WithMany(u => u.Comments)
                        .HasForeignKey(c => c.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<Comment>()
                        .HasOne(c => c.Book)
                        .WithMany()
                        .HasForeignKey(c => c.BookId);

                    modelBuilder.Entity<Comment>()
                        .HasOne(c => c.Parent)
                        .WithMany(c => c.Replies)
                        .HasForeignKey(c => c.ParentId)
                        .OnDelete(DeleteBehavior.NoAction);

                    // ===== CommentReaction =====
                    modelBuilder.Entity<CommentReaction>()
                        .HasOne(r => r.Comment)
                        .WithMany(c => c.Reactions)
                        .HasForeignKey(r => r.CommentId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<CommentReaction>()
                        .HasOne(r => r.User)
                        .WithMany()
                        .HasForeignKey(r => r.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<CommentReaction>()
                        .HasIndex(r => new { r.CommentId, r.UserId })
                        .IsUnique();

                    // ===== BookRating =====
                    modelBuilder.Entity<BookRating>()
              .HasOne(r => r.Book)
              .WithMany(b => b.Ratings)
              .HasForeignKey(r => r.BookId)
              .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<BookRating>()
                        .HasOne(r => r.User)
                        .WithMany()
                        .HasForeignKey(r => r.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<BookRating>()
                        .HasIndex(r => new { r.BookId, r.UserId })
                        .IsUnique();

                    modelBuilder.Entity<BookRating>()
                        .HasIndex(r => new { r.BookId, r.CreatedAt });

                    // ===== Favorite =====
                    modelBuilder.Entity<Favorite>()
                        .HasOne(f => f.User)
                        .WithMany(u => u.Favorites)
                        .HasForeignKey(f => f.UserId);

                    modelBuilder.Entity<Favorite>()
                        .HasOne(f => f.Book)
                        .WithMany()
                        .HasForeignKey(f => f.BookId);

                    modelBuilder.Entity<UserBookRead>()
                    .HasIndex(x => new { x.UserId, x.BookId });

            // ================= BORROW =================

            modelBuilder.Entity<BookBorrow>()
                .HasOne(x => x.Book)
                .WithMany()
                .HasForeignKey(x => x.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BookBorrow>()
                .HasOne(x => x.User)
                .WithMany(x => x.Borrows)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Index tối ưu truy vấn
            modelBuilder.Entity<BookBorrow>()
                .HasIndex(x => new
                {
                    x.UserId,
                    x.Status
                });

            modelBuilder.Entity<BookBorrow>()
                .HasIndex(x => new
                {
                    x.BookId,
                    x.Status
                });

            // Soft delete filter
            modelBuilder.Entity<BookBorrow>()
                .HasQueryFilter(x => !x.IsDeleted);

            // ============================================================
            // BOOK READING SLOTS - GIỚI HẠN LƯỢT ĐỌC ĐỒNG THỜI
            // ============================================================

            modelBuilder.Entity<BookReadingSlot>(entity =>
            {
                entity.ToTable("BookReadingSlots");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Code)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.BookId)
                    .HasMaxLength(450)
                    .IsRequired();

                entity.Property(x => x.UserId)
                    .HasMaxLength(450)
                    .IsRequired(false);

                entity.Property(x => x.IsOccupied)
                    .IsRequired()
                    .HasDefaultValue(false);

                entity.Property(x => x.AssignedAt)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                entity.Property(x => x.ReleasedAt)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.UpdatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                // Mỗi mã đọc chỉ xuất hiện một lần trong hệ thống.
                entity.HasIndex(x => x.Code)
                    .IsUnique()
                    .HasDatabaseName("IX_BookReadingSlots_Code");

                // Tra cứu các slot theo sách.
                entity.HasIndex(x => new { x.BookId, x.IsOccupied })
                    .HasDatabaseName("IX_BookReadingSlots_BookId_IsOccupied");

                // Liên kết với sách.
                entity.HasOne(x => x.Book)
                    .WithMany(x => x.ReadingSlots)
                    .HasForeignKey(x => x.BookId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Liên kết mã đọc với phiên đọc cụ thể
                // Không dùng SetNull để tránh lỗi multiple cascade paths trên SQL Server.
                entity.HasOne(x => x.UserBookRead)
                    .WithMany()
                    .HasForeignKey(x => x.UserBookReadId)
                    .OnDelete(DeleteBehavior.NoAction);

                // Index tra cứu theo phiên đọc
                entity.HasIndex(x => x.UserBookReadId)
     .IsUnique()
     .HasFilter("[UserBookReadId] IS NOT NULL")
     .HasDatabaseName("IX_BookReadingSlots_UserBookReadId");
            });

            modelBuilder.Entity<BookNote>(entity =>
                    {
                        // Index tối ưu query
                        entity.HasIndex(n => new
                        {
                            n.BookId,
                            n.UserId,
                            n.PageNumber,
                            n.IsDeleted
                        });

                        entity.Property(n => n.SelectedText)
                              .HasMaxLength(2000)
                              .IsRequired();

                        entity.Property(n => n.Color)
                              .HasMaxLength(20);

                        entity.Property(n => n.Content)
                              .HasMaxLength(2000);
                    });

                    // Soft delete
                    modelBuilder.Entity<BookNote>()
                        .HasQueryFilter(n => !n.IsDeleted);

                    // ===== RefreshToken =====
                    modelBuilder.Entity<RefreshToken>()
                        .HasIndex(x => x.TokenHash)
                        .IsUnique();

            // =====================================================
            // USER - CITIZEN ID
            // Cho phép tài khoản mới không cần CCCD.
            // Nếu có CCCD thì vẫn đảm bảo không trùng.
            // =====================================================

            modelBuilder.Entity<User>()
                .HasIndex(x => x.CitizenId)
                .IsUnique()
                .HasDatabaseName("IX_Users_CitizenId")
                .HasFilter("[CitizenId] IS NOT NULL AND [CitizenId] <> ''");

            // =====================================================
            // USER - WALLET
            // =====================================================

            modelBuilder.Entity<User>()
                .HasOne(u => u.Wallet)
                .WithOne(w => w.User)
                .HasForeignKey<UserWallet>(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);


            // =====================================================
            // ROLE / PERMISSION (RBAC)
            // =====================================================

            modelBuilder.Entity<Role>()
                        .HasIndex(x => x.Code)
                        .IsUnique();

                    modelBuilder.Entity<Permission>()
                        .HasIndex(x => x.Code)
                        .IsUnique();

                    // ================= USER ROLE =================

                    modelBuilder.Entity<UserRole>()
                        .HasKey(x => new
                        {
                            x.UserId,
                            x.RoleId
                        });

                    modelBuilder.Entity<UserRole>()
                        .HasOne(x => x.User)
                        .WithMany(x => x.UserRoles)
                        .HasForeignKey(x => x.UserId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<UserRole>()
                        .HasOne(x => x.Role)
                        .WithMany(x => x.UserRoles)
                        .HasForeignKey(x => x.RoleId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<UserRole>()
                        .HasIndex(x => x.RoleId);

                    // ================= ROLE PERMISSION =================

                    modelBuilder.Entity<RolePermission>()
                        .HasKey(x => new
                        {
                            x.RoleId,
                            x.PermissionId
                        });

                    modelBuilder.Entity<RolePermission>()
                        .HasOne(x => x.Role)
                        .WithMany(x => x.RolePermissions)
                        .HasForeignKey(x => x.RoleId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<RolePermission>()
                        .HasOne(x => x.Permission)
                        .WithMany(x => x.RolePermissions)
                        .HasForeignKey(x => x.PermissionId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<RolePermission>()
                        .HasIndex(x => x.PermissionId);


                    // ================= USER PERMISSION =================

                    modelBuilder.Entity<UserPermission>()
                        .HasKey(x => new
                        {
                            x.UserId,
                            x.PermissionId
                        });

                    modelBuilder.Entity<UserPermission>()
                        .HasOne(x => x.User)
                        .WithMany(x => x.UserPermissions)
                        .HasForeignKey(x => x.UserId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<UserPermission>()
                        .HasOne(x => x.Permission)
                        .WithMany()
                        .HasForeignKey(x => x.PermissionId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<UserPermission>()
                        .HasIndex(x => x.PermissionId);

                    //Dien dan
                    modelBuilder.Entity<ForumTopic>()
              .HasOne(t => t.Book)
              .WithMany(b => b.ForumTopics)
              .HasForeignKey(t => t.BookId)
              .OnDelete(DeleteBehavior.SetNull);

                    modelBuilder.Entity<ForumTopic>()
                        .HasOne(t => t.User)
                        .WithMany()
                        .HasForeignKey(t => t.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<ForumPost>()
                        .HasOne(p => p.Topic)
                        .WithMany(t => t.Posts)
                        .HasForeignKey(p => p.TopicId);

                    modelBuilder.Entity<ForumPost>()
                        .HasOne(p => p.User)
                        .WithMany()
                        .HasForeignKey(p => p.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<ForumPostReaction>()
            .HasIndex(r => new { r.PostId, r.UserId })
            .IsUnique();

                    modelBuilder.Entity<ForumPostReaction>()
                        .HasOne(r => r.Post)
                        .WithMany(p => p.Reactions)
                        .HasForeignKey(r => r.PostId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<ForumPostReaction>()
                        .HasOne(r => r.User)
                        .WithMany()
                        .HasForeignKey(r => r.UserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<ForumPost>()
            .HasOne(p => p.Parent)
            .WithMany(p => p.Replies)
            .HasForeignKey(p => p.ParentId).OnDelete(DeleteBehavior.Restrict);


                    // ==============================
                    // FORUM REPORT
                    // ==============================

                    modelBuilder.Entity<ForumReport>()
                        .HasOne(r => r.Post)
                        .WithMany()
                        .HasForeignKey(r => r.PostId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<ForumReport>()
                        .HasOne(r => r.ReporterUser)
                        .WithMany()
                        .HasForeignKey(r => r.ReporterUserId)
                        .OnDelete(DeleteBehavior.Restrict);

                    // Không cho một bạn đọc báo cáo cùng một bài viết nhiều lần
                    modelBuilder.Entity<ForumReport>()
                        .HasIndex(r => new
                        {
                            r.PostId,
                            r.ReporterUserId
                        })
                        .IsUnique();

                    // Tìm các báo cáo đang chờ xử lý nhanh
                    modelBuilder.Entity<ForumReport>()
                        .HasIndex(r => new
                        {
                            r.Status,
                            r.CreatedAt
                        });

                    // Tìm báo cáo theo bài viết
                    modelBuilder.Entity<ForumReport>()
                        .HasIndex(r => r.PostId);

                    // Tìm báo cáo theo người báo cáo
                    modelBuilder.Entity<ForumReport>()
                        .HasIndex(r => r.ReporterUserId);


                    modelBuilder.Entity<ForumTopicTag>()
            .HasKey(tt => new { tt.TopicId, tt.TagId });

                    // ===== Notification =====

                    modelBuilder.Entity<Notification>()
                        .HasOne(n => n.User)
                        .WithMany()
                        .HasForeignKey(n => n.UserId)
                        .OnDelete(DeleteBehavior.Cascade);

                    // load bell nhanh
                    modelBuilder.Entity<Notification>()
                        .HasIndex(n => new
                        {
                            n.UserId,
                            n.IsRead,
                            n.CreatedAt
                        });

                    // query theo object liên quan
                    modelBuilder.Entity<Notification>()
                        .HasIndex(n => n.TargetId);

                    // chống duplicate notify
                    modelBuilder.Entity<Notification>()
                        .HasIndex(n => n.DeduplicationKey);

                    // filter theo loại notify
                    modelBuilder.Entity<Notification>()
                        .HasIndex(n => n.Type);

                    // sort timeline nhanh
                    modelBuilder.Entity<Notification>()
                        .HasIndex(n => n.CreatedAt);

                    // ===== Forum Index =====
                    modelBuilder.Entity<ForumPost>()
                        .HasIndex(p => p.TopicId);

                    modelBuilder.Entity<ForumPost>()
                        .HasIndex(p => p.ParentId);

                    modelBuilder.Entity<ForumPost>()
                        .HasIndex(p => p.UserId);

                    modelBuilder.Entity<ForumPost>()
                        .HasIndex(p => new { p.TopicId, p.CreatedAt });

                    modelBuilder.Entity<ForumTopic>()
                        .HasIndex(t => t.CategoryId);

                    modelBuilder.Entity<ForumTopic>()
                        .HasIndex(t => t.UserId);

                    modelBuilder.Entity<ForumTopic>()
                        .HasIndex(t => new { t.CategoryId, t.CreatedAt });
                    modelBuilder.Entity<ForumTopic>()
            .HasIndex(t => new { t.IsPinned, t.CreatedAt });

                    modelBuilder.Entity<ForumCategory>()
            .HasOne(c => c.Parent)
            .WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<ForumCategory>()
        .HasIndex(c => new { c.ParentId, c.Order });

                    modelBuilder.Entity<ForumCategory>()
        .HasIndex(c => new { c.IsDeleted, c.IsHidden });

                    modelBuilder.Entity<ForumTag>()
            .HasIndex(t => t.Name)
            .IsUnique();

                    modelBuilder.Entity<ForumTopicTag>()
            .HasOne(tt => tt.Topic)
            .WithMany(t => t.TopicTags)
            .HasForeignKey(tt => tt.TopicId);

                    modelBuilder.Entity<ForumTopicTag>()
                        .HasOne(tt => tt.Tag)
                        .WithMany(t => t.TopicTags)
                        .HasForeignKey(tt => tt.TagId);

                    // ===== CART =====

                    modelBuilder.Entity<Cart>()
                        .HasOne(c => c.User)
                        .WithMany()
                        .HasForeignKey(c => c.UserId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<Cart>()
                        .HasMany(c => c.Items)
                        .WithOne(i => i.Cart)
                        .HasForeignKey(i => i.CartId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<Cart>()
                        .HasIndex(c => c.UserId);

                    modelBuilder.Entity<CartItem>()
                        .HasOne(ci => ci.Book)
                        .WithMany()
                        .HasForeignKey(ci => ci.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<CartItem>()
                        .HasIndex(ci => new { ci.CartId, ci.BookId })
                        .IsUnique();

                    // ================= FRIEND SYSTEM =================

                    // Friend
                    modelBuilder.Entity<Friend>()
                        .HasOne(f => f.User1)
                        .WithMany(u => u.Friends1)
                        .HasForeignKey(f => f.UserId1)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<Friend>()
                        .HasOne(f => f.User2)
                        .WithMany(u => u.Friends2)
                        .HasForeignKey(f => f.UserId2)
                        .OnDelete(DeleteBehavior.Restrict);


                    // FriendRequest
                    modelBuilder.Entity<FriendRequest>()
                        .HasOne(fr => fr.Sender)
                        .WithMany(u => u.SentFriendRequests)
                        .HasForeignKey(fr => fr.SenderId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<FriendRequest>()
                        .HasOne(fr => fr.Receiver)
                        .WithMany(u => u.ReceivedFriendRequests)
                        .HasForeignKey(fr => fr.ReceiverId)
                        .OnDelete(DeleteBehavior.Restrict);


                    // Message
                    modelBuilder.Entity<Message>()
                        .HasOne(m => m.Sender)
                        .WithMany(u => u.SentMessages)
                        .HasForeignKey(m => m.SenderId)
                        .OnDelete(DeleteBehavior.Restrict);

                    modelBuilder.Entity<Message>()
                        .HasOne(m => m.Receiver)
                        .WithMany(u => u.ReceivedMessages)
                        .HasForeignKey(m => m.ReceiverId)
                        .OnDelete(DeleteBehavior.Restrict);

                    // ================= MEMBERSHIP =================

                    // User 1 - n Membership
                    modelBuilder.Entity<UserMembership>()
                        .HasOne(x => x.User)
                        .WithMany(x => x.Memberships) // ✅ FIX
                        .HasForeignKey(x => x.UserId)
                        .OnDelete(DeleteBehavior.Cascade);


                    // Plan 1 - n Membership
                    modelBuilder.Entity<UserMembership>()
                        .HasOne(x => x.Plan)
                        .WithMany(x => x.Memberships) // ✅ FIX
                        .HasForeignKey(x => x.PlanId)
                        .OnDelete(DeleteBehavior.Restrict);


                    // index tối ưu query membership middleware
                    modelBuilder.Entity<UserMembership>()
                        .HasIndex(x => x.UserId);

                    modelBuilder.Entity<UserMembership>()
                        .HasIndex(x => x.IsActive);

                    modelBuilder.Entity<UserMembership>()
                        .HasIndex(x => x.ExpireDate);

                    modelBuilder.Entity<UserMembership>()
                        .HasIndex(x => new
                        {
                            x.UserId,
                            x.IsActive
                        });

                   


                    // ================= ORGANIZATION =================

                    modelBuilder.Entity<UserOrganization>()
                        .HasOne(x => x.User)
                        .WithMany(x => x.Organizations)
                        .HasForeignKey(x => x.UserId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<UserOrganization>()
                        .HasOne(x => x.Organization)
                        .WithMany(x => x.Members)
                        .HasForeignKey(x => x.OrganizationId)
                        .OnDelete(DeleteBehavior.Cascade);


                    // organization plan

                    modelBuilder.Entity<MembershipPlan>()
                        .HasOne<Organization>()
                        .WithMany()
                        .HasForeignKey(x => x.OrganizationId)
                        .OnDelete(DeleteBehavior.SetNull);

                    //Transactions
                    modelBuilder.Entity<WalletTransaction>()
            .HasIndex(x => x.UserId);

                    modelBuilder.Entity<WalletTransaction>()
                        .HasIndex(x => x.Type);

                    modelBuilder.Entity<WalletTransaction>()
                        .HasIndex(x => x.CreatedAt);

                    modelBuilder.Entity<WalletTransaction>()
                        .HasIndex(x => new { x.UserId, x.CreatedAt });

                    /*
        =====================================
        PAYMENT SYSTEM
        =====================================
        */

                    // ================= TOPUP ORDER =================

                    modelBuilder.Entity<TopupOrder>()
                        .HasIndex(x => x.OrderCode)
                        .IsUnique();

                    modelBuilder.Entity<TopupOrder>()
                        .HasIndex(x => x.UserId);

                    modelBuilder.Entity<TopupOrder>()
                        .HasIndex(x => x.Status);

                    modelBuilder.Entity<TopupOrder>()
                        .Property(x => x.OrderCode)
                        .HasMaxLength(100);

                    modelBuilder.Entity<TopupOrder>()
                        .Property(x => x.Status)
                        .HasMaxLength(50);

                    modelBuilder.Entity<TopupOrder>()
              .Property(x => x.ProviderName)
              .HasMaxLength(50);

                    modelBuilder.Entity<TopupOrder>()
                        .Property(x => x.BankCode)
                        .HasMaxLength(50);

                    modelBuilder.Entity<TopupOrder>()
                        .Property(x => x.BankTransactionId)
                        .HasMaxLength(255);


                    // ================= PAYMENT TRANSACTION =================

                    modelBuilder.Entity<PaymentTransaction>()
                        .HasIndex(x => x.BankTransactionId)
                        .IsUnique();

                    modelBuilder.Entity<PaymentTransaction>()
                        .HasIndex(x => x.OrderCode);

                    modelBuilder.Entity<PaymentTransaction>()
                        .HasIndex(x => x.Status);

                    modelBuilder.Entity<PaymentTransaction>()
                        .Property(x => x.BankTransactionId)
                        .HasMaxLength(255);

                    modelBuilder.Entity<PaymentTransaction>()
             .Property(x => x.ProviderName)
             .HasMaxLength(50);

                    modelBuilder.Entity<PaymentTransaction>()
                        .Property(x => x.BankCode)
                        .HasMaxLength(50);


                    // ================= PAYMENT QUEUE =================

                    modelBuilder.Entity<PaymentQueue>()
                        .HasIndex(x => x.Status);

                    modelBuilder.Entity<PaymentQueue>()
                        .HasIndex(x => x.IsLocked);

                    modelBuilder.Entity<PaymentQueue>()
                        .HasIndex(x => x.CreatedAt);

                    modelBuilder.Entity<PaymentQueue>()
                        .HasOne(x => x.PaymentTransaction)
                        .WithMany()
                        .HasForeignKey(x => x.PaymentTransactionId)
                        .OnDelete(DeleteBehavior.Cascade);

                    /*
        =====================================
        PAYMENT SETTINGS
        =====================================
        */

                    modelBuilder.Entity<PaymentSettings>()
                        .HasIndex(x => x.IsEnabled);

                    modelBuilder.Entity<PaymentSettings>()
                        .HasIndex(x => x.Priority);

                    modelBuilder.Entity<PaymentSettings>()
                        .Property(x => x.BankName)
                        .HasMaxLength(100);

                    modelBuilder.Entity<PaymentSettings>()
                        .Property(x => x.BankCode)
                        .HasMaxLength(50);

                    modelBuilder.Entity<PaymentSettings>()
                        .Property(x => x.BankBin)
                        .HasMaxLength(20);

                    modelBuilder.Entity<PaymentSettings>()
                        .Property(x => x.AccountNumber)
                        .HasMaxLength(50);

                    modelBuilder.Entity<PaymentSettings>()
                        .Property(x => x.AccountName)
                        .HasMaxLength(255);



                    /*
                    =====================================
                    PAYMENT PACKAGE
                    =====================================
                    */

                    modelBuilder.Entity<PaymentPackage>()
                        .HasIndex(x => x.IsActive);

                    modelBuilder.Entity<PaymentPackage>()
                        .HasIndex(x => x.DisplayOrder);

                    modelBuilder.Entity<PaymentPackage>()
                        .Property(x => x.Name)
                        .HasMaxLength(100);

                    modelBuilder.Entity<PaymentPackage>()
                        .Property(x => x.Description)
                        .HasMaxLength(500);


                    // ================= ADMIN LOGIN LOG =================

                    modelBuilder.Entity<AdminLoginLog>()
                        .HasIndex(x => x.LoginTime);

                    modelBuilder.Entity<AdminLoginLog>()
                        .HasIndex(x => x.Email);

                    modelBuilder.Entity<AdminLoginLog>()
                        .HasIndex(x => x.Result);

                    modelBuilder.Entity<AdminLoginLog>()
                        .HasIndex(x => new
                        {
                            x.Email,
                            x.LoginTime
                        });

                    modelBuilder.Entity<AdminLoginLog>()
                        .Property(x => x.Result)
                        .HasMaxLength(50);

                    modelBuilder.Entity<AdminLoginLog>()
                        .Property(x => x.Email)
                        .HasMaxLength(100);

                    modelBuilder.Entity<AdminLoginLog>()
                        .Property(x => x.IpAddress)
                        .HasMaxLength(100);

                    modelBuilder.Entity<AdminLoginLog>()
                        .Property(x => x.UserAgent)
                        .HasMaxLength(500);

                    modelBuilder.Entity<AdminLoginLog>()
                        .Property(x => x.Message)
                        .HasMaxLength(500);



            // ============================================================
            // SYSTEM ACTIVITY LOGS
            // ============================================================

            modelBuilder.Entity<ActivityLog>(entity =>
            {
                entity.ToTable("ActivityLogs");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .ValueGeneratedOnAdd();

                entity.Property(x => x.UserId)
                    .HasMaxLength(450);

                entity.Property(x => x.UserName)
                    .HasMaxLength(255);

                entity.Property(x => x.FullName)
                    .HasMaxLength(200);

                entity.Property(x => x.UserRole)
                    .HasMaxLength(50);

                entity.Property(x => x.UserType)
                    .HasMaxLength(50);

                entity.Property(x => x.Action)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Module)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Description)
                    .HasMaxLength(1000);

                entity.Property(x => x.EntityType)
                    .HasMaxLength(100);

                entity.Property(x => x.EntityId)
                    .HasMaxLength(450);

                entity.Property(x => x.EntityName)
                    .HasMaxLength(255);

                entity.Property(x => x.OldValues)
                    .HasColumnType("nvarchar(max)");

                entity.Property(x => x.NewValues)
                    .HasColumnType("nvarchar(max)");

                entity.Property(x => x.IpAddress)
                    .HasMaxLength(100);

                entity.Property(x => x.UserAgent)
                    .HasMaxLength(500);

                entity.Property(x => x.RequestPath)
                    .HasMaxLength(500);

                entity.Property(x => x.HttpMethod)
                    .HasMaxLength(10);

                entity.Property(x => x.IsSuccess)
                    .HasDefaultValue(true)
                    .IsRequired();

                entity.Property(x => x.ErrorMessage)
                    .HasMaxLength(1000);

                entity.Property(x => x.CorrelationId)
                    .HasMaxLength(100);

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                // 1. Tra cứu nhật ký theo thời gian
                entity.HasIndex(x => x.CreatedAt)
                    .HasDatabaseName("IX_ActivityLogs_CreatedAt");

                // 2. Tra cứu hoạt động của từng tài khoản
                entity.HasIndex(x => new { x.UserId, x.CreatedAt })
                    .HasDatabaseName("IX_ActivityLogs_UserId_CreatedAt");

                // 3. Lọc theo phân hệ
                entity.HasIndex(x => new { x.Module, x.CreatedAt })
                    .HasDatabaseName("IX_ActivityLogs_Module_CreatedAt");

                // 4. Lọc theo nhóm người dùng
                entity.HasIndex(x => new { x.UserType, x.CreatedAt })
                    .HasDatabaseName("IX_ActivityLogs_UserType_CreatedAt");

                // 5. Lọc theo trạng thái
                entity.HasIndex(x => new { x.IsSuccess, x.CreatedAt })
                    .HasDatabaseName("IX_ActivityLogs_IsSuccess_CreatedAt");

                // 6. Truy vết yêu cầu
                entity.HasIndex(x => x.CorrelationId)
                    .HasDatabaseName("IX_ActivityLogs_CorrelationId");
            });

            // ============================================================
            // SYSTEM UPDATE LOGS - NHẬT KÝ CẬP NHẬT HỆ THỐNG
            // ============================================================

            modelBuilder.Entity<SystemUpdateLog>(entity =>
            {
                entity.ToTable("SystemUpdateLogs");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .ValueGeneratedOnAdd();

                entity.Property(x => x.Version)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Title)
                    .HasMaxLength(250)
                    .IsRequired();

                entity.Property(x => x.Category)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Description)
                    .HasMaxLength(5000)
                    .IsRequired();

                entity.Property(x => x.ChangedItems)
                    .HasColumnType("nvarchar(max)");

                entity.Property(x => x.DeployedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.DeployedBy)
                    .HasMaxLength(450);

                entity.Property(x => x.DeployedByName)
                    .HasMaxLength(150);

                entity.Property(x => x.Status)
                    .HasMaxLength(30)
                    .IsRequired();

                entity.Property(x => x.Notes)
                    .HasMaxLength(2000);

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                // Tra cứu theo thời gian triển khai
                entity.HasIndex(x => x.DeployedAt)
                    .HasDatabaseName("IX_SystemUpdateLogs_DeployedAt");

                // Lọc theo nhóm cập nhật và thời gian
                entity.HasIndex(x => new { x.Category, x.DeployedAt })
                    .HasDatabaseName("IX_SystemUpdateLogs_Category_DeployedAt");

                // Lọc theo trạng thái
                entity.HasIndex(x => new { x.Status, x.DeployedAt })
                    .HasDatabaseName("IX_SystemUpdateLogs_Status_DeployedAt");
            });

            // ============================================================
            // SYSTEM ERROR LOGS - NHẬT KÝ LỖI KỸ THUẬT
            // ============================================================

            modelBuilder.Entity<SystemErrorLog>(entity =>
            {
                entity.ToTable("SystemErrorLogs");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .ValueGeneratedOnAdd();

                entity.Property(x => x.OccurredAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.Level)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.Category)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Source)
                    .HasMaxLength(200);

                entity.Property(x => x.Message)
                    .HasMaxLength(2000)
                    .IsRequired();

                entity.Property(x => x.ExceptionType)
                    .HasMaxLength(300);

                entity.Property(x => x.StackTrace)
                    .HasColumnType("nvarchar(max)");

                entity.Property(x => x.RequestPath)
                    .HasMaxLength(500);

                entity.Property(x => x.HttpMethod)
                    .HasMaxLength(20);

                entity.Property(x => x.UserId)
                    .HasMaxLength(450);

                entity.Property(x => x.UserName)
                    .HasMaxLength(150);

                entity.Property(x => x.IpAddress)
                    .HasMaxLength(100);

                entity.Property(x => x.CorrelationId)
                    .HasMaxLength(100);

                entity.Property(x => x.IsResolved)
                    .HasDefaultValue(false)
                    .IsRequired();

                entity.Property(x => x.ResolvedBy)
                    .HasMaxLength(450);

                entity.Property(x => x.ResolutionNote)
                    .HasMaxLength(2000);

                entity.Property(x => x.ResolvedAt)
                    .HasColumnType("datetime2");

                // Lọc lỗi theo thời gian
                entity.HasIndex(x => x.OccurredAt)
                    .HasDatabaseName("IX_SystemErrorLogs_OccurredAt");

                // Lọc theo mức độ lỗi và thời gian
                entity.HasIndex(x => new { x.Level, x.OccurredAt })
                    .HasDatabaseName("IX_SystemErrorLogs_Level_OccurredAt");

                // Lọc lỗi chưa xử lý
                entity.HasIndex(x => new { x.IsResolved, x.OccurredAt })
                    .HasDatabaseName("IX_SystemErrorLogs_IsResolved_OccurredAt");

                // Truy vết theo mã yêu cầu
                entity.HasIndex(x => x.CorrelationId)
                    .HasDatabaseName("IX_SystemErrorLogs_CorrelationId");
            });


            // ============================================================
            // MFA RECOVERY CODES
            // ============================================================

            modelBuilder.Entity<UserMfaRecoveryCode>(entity =>
            {
                entity.ToTable("UserMfaRecoveryCodes");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.UserId)
                    .HasMaxLength(450)
                    .IsRequired();

                entity.Property(x => x.CodeHash)
                    .HasMaxLength(64)
                    .IsRequired();

                entity.Property(x => x.CreatedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.UsedAt)
                    .HasColumnType("datetime2")
                    .IsRequired(false);

                // Liên kết mỗi mã với một tài khoản.
                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Không cho một tài khoản lưu trùng cùng một hash.
                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.CodeHash
                })
                    .IsUnique()
                    .HasDatabaseName("IX_UserMfaRecoveryCodes_UserId_CodeHash");

                // Hỗ trợ tìm mã chưa sử dụng của một tài khoản.
                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.UsedAt
                })
                    .HasDatabaseName("IX_UserMfaRecoveryCodes_UserId_UsedAt");
            });



            // =====================================================
            // MARC21
            // =====================================================

            modelBuilder.Entity<MarcRecord>()
                        .HasOne(x => x.Book)
                        .WithMany(x => x.MarcRecords)
                        .HasForeignKey(x => x.BookId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<MarcRecord>()
                        .HasMany(x => x.Subfields)
                        .WithOne(x => x.MarcRecord)
                        .HasForeignKey(x => x.MarcRecordId)
                        .OnDelete(DeleteBehavior.Cascade);

                    modelBuilder.Entity<MarcSubfield>()
                        .HasIndex(x => new
                        {
                            x.MarcRecordId,
                            x.SortOrder
                        });


                    // ================= NEWS CATEGORY =================

                    modelBuilder.Entity<NewsCategory>(entity =>
                    {
                        entity.ToTable("NewsCategories");

                        entity.HasKey(x => x.Id);

                        entity.Property(x => x.Id)
                            .HasMaxLength(36)
                            .IsRequired();

                        entity.Property(x => x.Name)
                            .HasMaxLength(255)
                            .IsRequired();

                        entity.Property(x => x.Slug)
                            .HasMaxLength(300)
                            .IsRequired();

                        entity.Property(x => x.Description)
                            .HasMaxLength(1000);

                        entity.HasIndex(x => x.Slug)
                            .IsUnique();

                        entity.HasIndex(x => new
                        {
                            x.IsDeleted,
                            x.IsActive,
                            x.SortOrder
                        });
                    });

                    // ================= NEWS ARTICLE =================

                    modelBuilder.Entity<NewsArticle>(entity =>
                    {
                        entity.ToTable("NewsArticles");

                        entity.HasKey(x => x.Id);

                        entity.Property(x => x.Id)
                            .HasMaxLength(36)
                            .IsRequired();

                        entity.Property(x => x.Title)
                            .HasMaxLength(300)
                            .IsRequired();

                        entity.Property(x => x.Slug)
                            .HasMaxLength(350)
                            .IsRequired();

                        entity.Property(x => x.Summary)
                            .HasMaxLength(1000);

                        entity.Property(x => x.Content)
                            .IsRequired();

                        entity.Property(x => x.ThumbnailUrl)
                            .HasMaxLength(1000);

                        entity.Property(x => x.CategoryId)
                            .HasMaxLength(36)
                            .IsRequired();

                        entity.Property(x => x.AuthorId)
                            .HasMaxLength(450);

                        entity.Property(x => x.PublishedBy)
                            .HasMaxLength(450);

                        entity.Property(x => x.MetaTitle)
                            .HasMaxLength(300);

                        entity.Property(x => x.MetaDescription)
                            .HasMaxLength(500);

                        entity.Property(x => x.Status)
                            .HasConversion<string>()
                            .HasMaxLength(20)
                            .IsRequired();

                        // Slug duy nhất trên toàn bảng, kể cả tin đã xóa mềm.
                        entity.HasIndex(x => x.Slug)
                            .IsUnique();

                        entity.HasIndex(x => new
                        {
                            x.Status,
                            x.IsDeleted,
                            x.PublishedAt
                        });

                        entity.HasIndex(x => new
                        {
                            x.CategoryId,
                            x.Status,
                            x.IsDeleted
                        });

                        entity.HasIndex(x => new
                        {
                            x.IsFeatured,
                            x.Status,
                            x.IsDeleted
                        });

                        entity.HasOne(x => x.Category)
                            .WithMany(x => x.Articles)
                            .HasForeignKey(x => x.CategoryId)
                            .OnDelete(DeleteBehavior.Restrict);

                        // Tác giả: giữ liên kết tài khoản để phục vụ kiểm toán.
                        entity.HasOne<User>()
                            .WithMany()
                            .HasForeignKey(x => x.AuthorId)
                            .OnDelete(DeleteBehavior.Restrict);

                        // Người xuất bản gần nhất.
                        entity.HasOne<User>()
                            .WithMany()
                            .HasForeignKey(x => x.PublishedBy)
                            .OnDelete(DeleteBehavior.Restrict);



                    });

            modelBuilder.Entity<ReadingHistory>(entity =>
            {
                entity.ToTable("ReadingHistories");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Id)
                    .HasMaxLength(36)
                    .IsRequired();

                entity.Property(x => x.UserId)
                    .IsRequired();

                entity.Property(x => x.BookId)
                    .IsRequired();

                entity.Property(x => x.StartedAt)
                    .HasColumnType("datetime2")
                    .IsRequired();

                entity.Property(x => x.EndedAt)
                    .HasColumnType("datetime2");

                entity.Property(x => x.LastPage)
                    .IsRequired()
                    .HasDefaultValue(1);

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Book)
                    .WithMany()
                    .HasForeignKey(x => x.BookId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.BookId,
                    x.StartedAt
                }).HasDatabaseName("IX_ReadingHistories_User_Book_StartedAt");

                entity.HasIndex(x => x.StartedAt)
                    .HasDatabaseName("IX_ReadingHistories_StartedAt");
            });

        }

            }
        }
