namespace ThuVienDienTuApi.Services.Books;

public static class WordImageService
{
    public static string SaveImage(
      string bookId,
      byte[] bytes,
      string extension)
    {
        var folder =
            Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "book-content",
                bookId);

        Directory.CreateDirectory(folder);

        var fileName =
            $"{Guid.NewGuid()}{extension}";

        var filePath =
            Path.Combine(
                folder,
                fileName);

        File.WriteAllBytes(
            filePath,
            bytes);

        return
            $"/uploads/book-content/{bookId}/{fileName}";
    }
}