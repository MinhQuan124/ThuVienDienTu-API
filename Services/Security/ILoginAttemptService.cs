namespace ThuVienDienTuApi.Services.Security;

public interface ILoginAttemptService
{
    /// <summary>
    /// Kiểm tra tài khoản/IP có đang bị khóa hay không.
    /// </summary>
    bool IsLocked(string key);

    /// <summary>
    /// Ghi nhận một lần đăng nhập thất bại.
    /// Trả về số lần thất bại hiện tại.
    /// </summary>
    int RegisterFailedAttempt(string key);

    /// <summary>
    /// Xóa toàn bộ trạng thái khi đăng nhập thành công.
    /// </summary>
    void Reset(string key);

    /// <summary>
    /// Thời điểm hết khóa.
    /// </summary>
    DateTime? GetLockoutEnd(string key);

    /// <summary>
    /// Số lần đăng nhập sai hiện tại.
    /// </summary>
    int GetFailedCount(string key);
}