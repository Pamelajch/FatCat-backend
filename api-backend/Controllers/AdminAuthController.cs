// src/Controllers/AdminAuthController.cs

using api_backend.rrDOTs;
using api_backend.Services;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    [Route("api/admin")] // 讓所有驗證相關的路由都在 /api/auth 之下
    [ApiController]
    public class AdminAuthController : ControllerBase
    {
        private readonly IAdminAuthService _adminAuthService;

        public AdminAuthController(IAdminAuthService adminAuthService)
        {
            _adminAuthService = adminAuthService;
        }


        //POST /api/admin/login
        [HttpPost("login")] // 最終路由是 /api/auth/admin/login
        public async Task<IActionResult> Login(AdminLoginDto loginDto)
        {
            var token = await _adminAuthService.LoginAsync(loginDto);

            if (token == null)
            {
                return Unauthorized("無效的帳號或密碼。");
            }

            return Ok(new { token }); // 簡單地回傳 token 即可
        }
    }
}