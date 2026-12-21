namespace ThuVienDienTuApi.Models.DTOs
{
    public class CreateBookNoteRequest
    {
        public int PageNumber { get; set; }
        public int StartOffset { get; set; }
        public int EndOffset { get; set; }

        public string SelectedText { get; set; }

        public string? Content { get; set; }

        public string? Prefix { get; set; }
        public string? Suffix { get; set; }

        public string? HighlightKey { get; set; }
        public string? Color { get; set; }
    }

}
