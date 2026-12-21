namespace ThuVienDienTuApi.Models.DTOs
{
    public class SaveProgressDto
    {
        public int LastPage { get; set; }       // số trang hiện tại
        public int ScrollOffset { get; set; }   // vị trí scroll trong page (px)
    }

}
