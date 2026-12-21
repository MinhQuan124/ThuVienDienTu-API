namespace ThuVienDienTuApi.Models.DTOs.Borrow
{
    public class BookStatusResponse
    {
        /*
        ====================
        READING
        ====================
        */

        public bool IsReading { get; set; }

        public int LastPage { get; set; }


        /*
        ====================
        BORROW
        ====================
        */

        public bool IsBorrowed { get; set; }

        public string? BorrowId { get; set; }

        public DateTime? BorrowDueDate { get; set; }


        /*
        ====================
        RESERVE
        ====================
        */

        public bool IsReserved { get; set; }

        public int? QueuePosition { get; set; }


        /*
        ====================
        RENT
        ====================
        */

        public bool IsRented { get; set; }

        public DateTime? ExpiredAt { get; set; }


        /*
        ====================
        MEMBERSHIP
        ====================
        */

        public MembershipInfoDto Membership { get; set; } = new();
    }


    public class MembershipInfoDto
    {
        public string PlanName { get; set; } = "Miễn phí";

        /*
        ====================
        READING (EBOOK)
        ====================
        */

        public int MaxConcurrentReading { get; set; }

        public int RemainingReadingSlots { get; set; }

        public int MaxBooksPerMonth { get; set; }   

        public int RemainingBooksPerMonth { get; set; }
        /*
        ====================
        BORROW (PHYSICAL)
        ====================
        */

        public int MaxBorrowPhysical { get; set; }

        public int RemainingBorrowPhysical { get; set; }

        public int BorrowDurationDays { get; set; }

        public bool AllowPhysicalBooks { get; set; }   // 🔥 THÊM


        /*
        ====================
        RESERVE
        ====================
        */

        public int MaxReservations { get; set; }

        public int RemainingReservations { get; set; }
    }
}