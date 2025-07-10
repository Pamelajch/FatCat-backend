using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using api_backend.Models.DTO;
using api_backend.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController] //啟用API控制器
    public class AuthController : ControllerBase //繼承自 ControllerBase，適用於API控制器，而非controller(mvc控制器)
    {
        private readonly IAuthService _authService;
        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }
        //登入
        // 接收JSON格式的登入請求,回傳JWT Token和用戶資料
        // POST: api/auth/login
        [HttpPost("login")]   
        public async Task<IActionResult> Login([FromBody] LoginRequestDTO request)
        {
            try
            {
                if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
                {
                    return BadRequest(new { message = "請提供有效的電子郵件和密碼" });
                }

                // 調用認證服務
                var result = await _authService.LoginAsync(request);
                if (result == null)
                {
                    return Unauthorized(new { message = "電子郵件或密碼錯誤" });
                }

                // 登入成功，回傳JWT Token和用戶資料
                return Ok(new
                {
                    success = true,
                    message = "登入成功",
                    data = result
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "伺服器內部錯誤", error = ex.Message });
            }
        }

        // 註冊
        // POST: api/Auth/register
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequestDTO request)
        {
            try
            {
                //驗證請求數據
                if (request == null || string.IsNullOrEmpty(request.Name) || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
                {
                    return BadRequest(new { message = "請提供完整的註冊資訊" });
                }

                //調用認證服務
                var result = await _authService.RegisterAsync(request);
                if (!result)
                {
                    return BadRequest(new { message = "註冊失敗，電子郵件已存在" });
                }

                //註冊成功
                return Ok(new
                {
                    success = true,
                    message = "註冊成功"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "伺服器內部錯誤", error = ex.Message });
            }
        }

        // 取得目前登入用戶資訊
        // GET: api/Auth/profile
        [HttpGet("profile")]
        [Authorize] // 需要JWT Token才能存取
        public async Task<IActionResult> GetProfile()
        {
            try
            {
                // 從JWT Token中取得用戶ID
                var userIdClaim = User.FindFirst("UserId")?.Value;

                if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
                {
                    return Unauthorized(new { message = "無效的認證Token" });
                }

                // 從資料庫中獲取最新的用戶資料
                var user = await _authService.GetUserByIdAsync(userId);
                
                if (user == null)
                {
                    return NotFound(new { message = "找不到用戶資料" });
                }

                // 回傳最新的用戶資料
                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        userId = user.UserId,
                        name = user.Name,
                        email = user.Email,
                        phone = user.Phone,
                        gender = user.Gender,
                        birthdate = user.Birthdate,
                        picPath = user.PicPath
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "伺服器內部錯誤", error = ex.Message });
            }
        }

        // 登出
        // POST: api/Auth/logout
        [HttpPost("logout")]
        [Authorize]
        public IActionResult Logout()
        {
            try
            {
                // JWT是無狀態的，登出主要由前端處理（移除Token）
                // 這裡可以記錄登出日誌或執行其他清理工作
                return Ok(new { success = true, message = "登出成功" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "伺服器內部錯誤", error = ex.Message });
            }

        }

        // 更新用戶資料
        // PUT: api/Auth/profile
        [HttpPut("profile")]
        [Authorize]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateUserRequestDTO request)
        {
            try
            {
                var userIdClaim = User.FindFirst("UserId")?.Value;

                if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
                {
                    return Unauthorized(new { message = "無效的認證Token" });
                }

                var result = await _authService.UpdateUserAsync(userId, request);

                if (!result)
                {
                    return BadRequest(new { message = "更新失敗，請稍後再試" });
                }

                // 取得更新後的用戶資料
                var updatedUser = await _authService.GetUserByIdAsync(userId);

                return Ok(new
                {
                    success = true,
                    message = "個人資料更新成功",
                    data = new
                    {
                        userId = updatedUser?.UserId,
                        name = updatedUser?.Name,
                        email = updatedUser?.Email,
                        phone = updatedUser?.Phone,
                        gender = updatedUser?.Gender,
                        birthdate = updatedUser?.Birthdate,
                        picPath = updatedUser?.PicPath
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "伺服器內部錯誤", error = ex.Message });
            }
        }
    }
}
