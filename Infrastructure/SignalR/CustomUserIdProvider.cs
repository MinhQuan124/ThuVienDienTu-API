using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace ThuVienDienTuApi.Infrastructure.SignalR
{
    public class CustomUserIdProvider : IUserIdProvider
    {
        public string GetUserId(HubConnectionContext connection)
        {
            return connection.User?
                .FindFirst(ClaimTypes.NameIdentifier)
                ?.Value!;
        }
    }
}