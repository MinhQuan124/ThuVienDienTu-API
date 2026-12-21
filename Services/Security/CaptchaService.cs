
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Cryptography;

namespace ThuVienDienTuApi.Services.Security;

public sealed class CaptchaService
{
    private const int CaptchaLength = 6;
    private const int ExpirationMinutes = 2;

    private const int ImageWidth = 180;
    private const int ImageHeight = 60;

    private const string Characters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly ConcurrentDictionary<string, CaptchaEntry> _captchas = new();

    public (string Id, byte[] Image) CreateCaptcha()
    {
        CleanupExpired();

        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

        var answer = GenerateCode();

        var entry = new CaptchaEntry(
            answer,
            DateTimeOffset.UtcNow.AddMinutes(ExpirationMinutes)
        );

        _captchas[id] = entry;

        return (id, GenerateImage(answer));
    }

    public bool ValidateCaptcha(string? id, string? answer)
    {
        if (string.IsNullOrWhiteSpace(id) ||
            string.IsNullOrWhiteSpace(answer))
        {
            return false;
        }

        // TryRemove bảo đảm CAPTCHA chỉ được sử dụng một lần.
        if (!_captchas.TryRemove(id, out var entry))
        {
            return false;
        }

        if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            return false;
        }

        return string.Equals(
            entry.Answer,
            answer.Trim(),
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static string GenerateCode()
    {
        var chars = new char[CaptchaLength];

        for (int i = 0; i < CaptchaLength; i++)
        {
            chars[i] = Characters[
                RandomNumberGenerator.GetInt32(Characters.Length)
            ];
        }

        return new string(chars);
    }

    private static byte[] GenerateImage(string text)
    {
        using var bitmap = new Bitmap(ImageWidth, ImageHeight);
        using var graphics = Graphics.FromImage(bitmap);

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.WhiteSmoke);

        // Đường nhiễu nền.
        using (var noisePen = new Pen(Color.LightGray, 1))
        {
            for (int i = 0; i < 8; i++)
            {
                int x1 = RandomNumberGenerator.GetInt32(ImageWidth);
                int y1 = RandomNumberGenerator.GetInt32(ImageHeight);
                int x2 = RandomNumberGenerator.GetInt32(ImageWidth);
                int y2 = RandomNumberGenerator.GetInt32(ImageHeight);

                graphics.DrawLine(noisePen, x1, y1, x2, y2);
            }
        }

        // Chấm nhiễu.
        using (var noiseBrush = new SolidBrush(Color.Silver))
        {
            for (int i = 0; i < 100; i++)
            {
                int x = RandomNumberGenerator.GetInt32(ImageWidth);
                int y = RandomNumberGenerator.GetInt32(ImageHeight);

                graphics.FillEllipse(noiseBrush, x, y, 2, 2);
            }
        }

        using var font = new Font(
            FontFamily.GenericSansSerif,
            27,
            FontStyle.Bold,
            GraphicsUnit.Pixel
        );

        using var brush = new SolidBrush(Color.FromArgb(35, 55, 85));

        var state = graphics.Save();

        for (int i = 0; i < text.Length; i++)
        {
            graphics.TranslateTransform(15 + i * 26, 12);

            graphics.RotateTransform(
                RandomNumberGenerator.GetInt32(-15, 16)
            );

            graphics.DrawString(
                text[i].ToString(),
                font,
                brush,
                0,
                RandomNumberGenerator.GetInt32(0, 8)
            );

            graphics.Restore(state);
            state = graphics.Save();
        }

        using var stream = new MemoryStream();

        bitmap.Save(stream, ImageFormat.Png);

        return stream.ToArray();
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;

        foreach (var item in _captchas)
        {
            if (item.Value.ExpiresAt <= now)
            {
                _captchas.TryRemove(item.Key, out _);
            }
        }
    }

    private sealed record CaptchaEntry(
        string Answer,
        DateTimeOffset ExpiresAt
    );
}
