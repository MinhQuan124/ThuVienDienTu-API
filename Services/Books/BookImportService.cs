using System.Text;
using System.Net;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using ThuVienDienTuApi.Models;
using UglyToad.PdfPig;

using A = DocumentFormat.OpenXml.Drawing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace ThuVienDienTuApi.Services.Books
{
    public class BookImportService : IBookImportService
    {
        public Task<List<Page>> ImportPdfAsync(
    string bookId,
    IFormFile file)
        {
            ArgumentNullException.ThrowIfNull(file);

            var result = new List<Page>();

            using var stream =
                file.OpenReadStream();

            using var pdf =
                PdfDocument.Open(stream);

            int pageNumber = 1;

            foreach (var pdfPage in pdf.GetPages())
            {
                // Phải tăng số trang theo PDF thật
                int currentPageNumber = pageNumber++;

                var content =
                    pdfPage.Text?.Trim();

                // Trang không có text:
                // không tạo Page để tìm kiếm,
                // nhưng vẫn giữ đúng số trang PDF.
                if (string.IsNullOrWhiteSpace(content))
                {
                    continue;
                }

                result.Add(new Page
                {
                    Id = Guid.NewGuid().ToString(),

                    BookId = bookId,

                    PageNumber = currentPageNumber,

                    Title =
                        GetTitle(
                            content,
                            currentPageNumber),

                    Content = content,

                    CreatedAt = DateTime.UtcNow
                });
            }

            return Task.FromResult(result);
        }

        public Task<List<Page>> ImportWordAsync(
      string bookId,
      IFormFile file)
        {
            ArgumentNullException.ThrowIfNull(file);

            using var stream = file.OpenReadStream();

            using var document =
                WordprocessingDocument.Open(
                    stream,
                    false);

            var body =
                document.MainDocumentPart?
                    .Document?
                    .Body;

            if (body == null)
            {
                return Task.FromResult(
                    new List<Page>());
            }

            var htmlBuilder =
                new StringBuilder();

            foreach (var element in body.Elements())
            {
                switch (element)
                {
                    case Paragraph paragraph:

                        htmlBuilder.AppendLine(
    ExtractImages(
        bookId,
        paragraph,
        document));

                        var paragraphHtml =
      ConvertParagraphToHtml(
          paragraph);

                        if (paragraphHtml.StartsWith("<li>"))
                        {
                            htmlBuilder.AppendLine("<ul>");
                            htmlBuilder.AppendLine(paragraphHtml);
                            htmlBuilder.AppendLine("</ul>");
                        }
                        else
                        {
                            htmlBuilder.AppendLine(paragraphHtml);
                        }

                        break;

                    case Table table:

                        htmlBuilder.AppendLine(
                            ConvertTableToHtml(
                                table));

                        break;
                }
            }

            string html =
                htmlBuilder.ToString();

            var htmlPages =
       SplitHtmlContent(
           html,
           4000);

            var pages =
                new List<Page>();

            int pageNumber = 1;

            foreach (var pageHtml in htmlPages)
            {
                pages.Add(new Page
                {
                    Id = Guid.NewGuid().ToString(),
                    BookId = bookId,
                    PageNumber = pageNumber,
                    Title = $"Trang {pageNumber}",
                    Content = pageHtml,
                    CreatedAt = DateTime.UtcNow
                });

                pageNumber++;
            }

            return Task.FromResult(pages);
        }

        private static string ConvertParagraphToHtml(
        Paragraph paragraph)
        {
            var styleId =
                paragraph
                    .ParagraphProperties?
                    .ParagraphStyleId?
                    .Val?
                    .Value;

            var content =
                new StringBuilder();

            foreach (var run in paragraph.Elements<Run>())
            {
                var textBuilder =
                    new StringBuilder();

                foreach (var text in run.Elements<Text>())
                {
                    textBuilder.Append(
                        WebUtility.HtmlEncode(
                            text.Text));
                }

                if (run.Elements<Break>().Any())
                {
                    textBuilder.Append("<br/>");
                }

                string html =
                    textBuilder.ToString();

                if (string.IsNullOrWhiteSpace(html))
                {
                    continue;
                }

                bool bold =
                    run.RunProperties?.Bold != null;

                bool italic =
                    run.RunProperties?.Italic != null;

                bool underline =
                    run.RunProperties?.Underline != null;

                if (bold)
                {
                    html = $"<strong>{html}</strong>";
                }

                if (italic)
                {
                    html = $"<em>{html}</em>";
                }

                if (underline)
                {
                    html = $"<u>{html}</u>";
                }

                content.Append(html);
            }

            string result =
                content.ToString();

            if (string.IsNullOrWhiteSpace(result))
            {
                return "<br/>";
            }

            bool isBullet =
                paragraph
                    .ParagraphProperties?
                    .NumberingProperties != null;

            if (isBullet)
            {
                return $"<li>{result}</li>";
            }

            if (!string.IsNullOrWhiteSpace(styleId))
            {
                if (styleId.StartsWith(
                    "Heading1",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return $"<h1>{result}</h1>";
                }

                if (styleId.StartsWith(
                    "Heading2",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return $"<h2>{result}</h2>";
                }

                if (styleId.StartsWith(
                    "Heading3",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return $"<h3>{result}</h3>";
                }
            }

            return $"<p>{result}</p>";
        }

        private static string ConvertTableToHtml(
     Table table)
        {
            var html =
                new StringBuilder();

            html.AppendLine(
                "<table class='book-table'>");

            foreach (var row in table.Elements<TableRow>())
            {
                html.AppendLine("<tr>");

                foreach (var cell in row.Elements<TableCell>())
                {
                    html.Append("<td>");

                    html.Append(
                        WebUtility.HtmlEncode(
                            cell.InnerText));

                    html.Append("</td>");
                }

                html.AppendLine("</tr>");
            }

            html.AppendLine("</table>");

            return html.ToString();
        }



        private static List<string> SplitContent(
            string content,
            int pageSize)
        {
            var result = new List<string>();

            if (string.IsNullOrWhiteSpace(content))
            {
                return result;
            }

            content = content.Trim();

            while (content.Length > pageSize)
            {
                int breakPoint =
                    content.LastIndexOf(
                        ' ',
                        pageSize);

                if (breakPoint <= 0)
                {
                    breakPoint = pageSize;
                }

                result.Add(
                    content[..breakPoint].Trim());

                content =
                    content[breakPoint..].Trim();
            }

            if (!string.IsNullOrWhiteSpace(content))
            {
                result.Add(content);
            }

            return result;
        }

        private static string GetTitle(
            string content,
            int pageNumber)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return $"Trang {pageNumber}";
            }

            var firstLine =
                content.Split(
                    Environment.NewLine,
                    StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(firstLine))
            {
                return $"Trang {pageNumber}";
            }

            firstLine = firstLine.Trim();

            if (firstLine.Length > 100)
            {
                return $"Trang {pageNumber}";
            }

            return firstLine;
        }

        private static List<string> SplitHtmlContent(
      string html,
      int maxLength)
        {
            var result =
                new List<string>();

            if (string.IsNullOrWhiteSpace(html))
            {
                return result;
            }

            var blocks =
                html.Split(
                    '\n',
                    StringSplitOptions.RemoveEmptyEntries);

            var current =
                new StringBuilder();

            foreach (var block in blocks)
            {
                if (
                    current.Length +
                    block.Length >
                    maxLength)
                {
                    result.Add(
                        current.ToString());

                    current.Clear();
                }

                current.AppendLine(block);
            }

            if (current.Length > 0)
            {
                result.Add(
                    current.ToString());
            }

            return result;
        }

        private string ExtractImages(
      string bookId,
      Paragraph paragraph,
      WordprocessingDocument document)
        {
            var htmlBuilder = new StringBuilder();

            var drawings =
                paragraph.Descendants<DocumentFormat.OpenXml.Wordprocessing.Drawing>();

            foreach (var drawing in drawings)
            {
                var blip =
                    drawing
                        .Descendants<A.Blip>()
                        .FirstOrDefault();

                if (blip == null)
                    continue;

                string? relId =
                    blip.Embed?.Value;

                if (string.IsNullOrWhiteSpace(relId))
                    continue;

                var imagePart =
                    document
                        .MainDocumentPart?
                        .GetPartById(relId)
                        as ImagePart;

                if (imagePart == null)
                    continue;

                using var imageStream =
                    imagePart.GetStream();

                using var memory =
                    new MemoryStream();

                imageStream.CopyTo(memory);

                string extension =
                    Path.GetExtension(
                        imagePart.Uri.ToString());

                if (string.IsNullOrWhiteSpace(extension))
                {
                    extension = ".jpg";
                }

                string fileName =
                    $"{Guid.NewGuid()}{extension}";

                string folder =
     Path.Combine(
         Directory.GetCurrentDirectory(),
         "wwwroot",
         "uploads",
         "book-content",
         bookId);

                Directory.CreateDirectory(folder);

                string filePath =
                    Path.Combine(
                        folder,
                        fileName);

                File.WriteAllBytes(
                    filePath,
                    memory.ToArray());

                /*
                 * LẤY KÍCH THƯỚC GỐC TỪ WORD
                 */

                long widthPx = 600;

                var extent =
                    drawing
                        .Descendants<DW.Extent>()
                        .FirstOrDefault();

                if (extent?.Cx != null)
                {
                    widthPx =
                        (long)(extent.Cx.Value / 9525.0);

                    if (widthPx < 100)
                        widthPx = 100;

                    if (widthPx > 900)
                        widthPx = 900;
                }

                string imageUrl =
      $"/uploads/book-content/{bookId}/{fileName}";

                htmlBuilder.AppendLine(
                    $"""
            <div class="book-image-wrapper">
                <img
                    src="{imageUrl}"
                    class="book-image"
                    style="max-width:{widthPx}px;width:100%;height:auto;"
                    loading="lazy" />
            </div>
            """);
            }

            return htmlBuilder.ToString();
        }
    }
}