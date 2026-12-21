using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Authorize(
        AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme,
        Roles = "Admin,Staff"
    )]
    public abstract class StaffBaseController : Controller
    {
    }
}