namespace ThuVienDienTuApi.Models.Membership
{
    public class MembershipInfo
    {
        /*
        =====================
        PLAN
        =====================
        */

        public string PlanName { get; set; } = "Miễn phí";

        public string PlanCode { get; set; } = "free";

        public string BadgeColor { get; set; } = "gray";

        public string Icon { get; set; } = "book";

        public DateTime? ExpireDate { get; set; }


        /*
        =====================
        ĐỌC SÁCH ĐIỆN TỬ
        =====================
        */

        // số sách có thể đọc đồng thời
        public int MaxConcurrentReading { get; set; } = 1;

        // số lượt mượn ebook mỗi tháng
        public int MaxBooksPerMonth { get; set; } = 1;

        public bool AllowVipBooks { get; set; } = false;


        /*
        =====================
        MƯỢN SÁCH GIẤY
        =====================
        */

        public bool AllowPhysicalBooks { get; set; } = false;

        // số sách giấy mượn cùng lúc
        public int MaxPhysicalBooks { get; set; } = 0;

        // số ngày được mượn
        public int MaxBorrowDays { get; set; } = 0;

        // số lượt đặt trước
        public int MaxReservations { get; set; } = 0;


        /*
        =====================
        CỘNG ĐỒNG
        =====================
        */

        public int MaxFriends { get; set; } = 10;

        public int MaxTopicsPerWeek { get; set; } = 3;

        public bool AllowGroupChat { get; set; } = false;


        /*
        =====================
        XU
        =====================
        */

        public int MonthlyCoins { get; set; } = 0;


        /*
        =====================
        SLOT CÒN LẠI
        =====================
        */

        public int RemainingReadingSlots { get; set; } = 1;

        public int RemainingPhysicalSlots { get; set; } = 0;

        public int RemainingReservations { get; set; } = 0;


        /*
        =====================
        FREE PLAN
        =====================
        */

        public static MembershipInfo Free()
        {
            return new MembershipInfo
            {
                PlanName = "Miễn phí",

                PlanCode = "free",

                BadgeColor = "gray",

                Icon = "book",

                /*
                ebook
                */

                MaxConcurrentReading = 1,

                MaxBooksPerMonth = 1,

                AllowVipBooks = false,

                RemainingReadingSlots = 1,


                /*
                sách giấy
                */

                AllowPhysicalBooks = false,

                MaxPhysicalBooks = 0,

                MaxBorrowDays = 0,

                MaxReservations = 0,

                RemainingPhysicalSlots = 0,

                RemainingReservations = 0,


                /*
                cộng đồng
                */

                MaxFriends = 10,

                MaxTopicsPerWeek = 3,

                AllowGroupChat = false,


                /*
                coin
                */

                MonthlyCoins = 0
            };
        }
    }
}