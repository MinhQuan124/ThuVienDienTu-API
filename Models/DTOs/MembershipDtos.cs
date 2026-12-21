namespace ThuVienDienTuApi.Models.DTOs
{
    public class MembershipPlanDto
    {
        public string Id { get; set; } = null!;

        public string Name { get; set; } = null!;

        /*
        dùng cho logic frontend/backend
        không phụ thuộc ngôn ngữ
        */

        public string PlanCode { get; set; } = null!;

        public string Type { get; set; } = null!;

        public int Price { get; set; }

        public string Description { get; set; } = string.Empty;

        public string BadgeColor { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public int SortOrder { get; set; }


        /*
        ====================
        READING
        ====================
        */

        public int MaxConcurrentReading { get; set; }

        public bool AllowVipBooks { get; set; }


        /*
        ====================
        BORROW
        ====================
        */

        public bool AllowPhysicalBooks { get; set; }

        public int MaxPhysicalBooks { get; set; }

        public int MaxBorrowDays { get; set; }

        public int MaxReservations { get; set; }
        public int DurationDays { get; set; }

        /*
        ====================
        SOCIAL
        ====================
        */

        public int MaxFriends { get; set; }

        public int MaxTopicsPerWeek { get; set; }

        public bool AllowGroupChat { get; set; }


        /*
        ====================
        COIN
        ====================
        */

        public int MonthlyCoins { get; set; }


        /*
        legacy
        */

        public int MaxBooksPerMonth { get; set; }
    }


    /*
    ====================
    subscribe
    ====================
    */

    public class SubscribeMembershipDto
    {
        public string PlanId { get; set; } = null!;

        public bool AutoRenew { get; set; }
    }


    /*
    ====================
    admin update
    ====================
    */

    public class UpdateMembershipPlanDto
    {
        public string Name { get; set; } = null!;

        public string PlanCode { get; set; } = null!;

        public int Price { get; set; }

        public string Description { get; set; } = string.Empty;

        public int MaxBooksPerMonth { get; set; }

        public int MaxConcurrentReading { get; set; }

        public int MaxFriends { get; set; }

        public int MaxTopicsPerWeek { get; set; }

        public bool AllowVipBooks { get; set; }

        public int MonthlyCoins { get; set; }

        public string BadgeColor { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public int SortOrder { get; set; }


        /*
        thêm để admin config borrow
        */

        public bool AllowPhysicalBooks { get; set; }

        public int MaxPhysicalBooks { get; set; }

        public int MaxBorrowDays { get; set; }

        public int MaxReservations { get; set; }

        public bool AllowGroupChat { get; set; }
    }
}