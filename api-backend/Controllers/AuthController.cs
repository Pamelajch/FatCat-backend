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

        // 上傳用戶頭像
        [HttpPost("upload-avatar")]
        [Authorize]
        public async Task<IActionResult> UploadAvatar(IFormFile file)
        {
            try
            {
                // 1. 驗證檔案
                if (file == null || file.Length == 0)
                    return BadRequest(new { message = "請選擇圖片檔案" });

                // 2. 檢查檔案類型
                var allowedTypes = new[] { "image/jpeg", "image/png", "image/gif" };
                if (!allowedTypes.Contains(file.ContentType))
                    return BadRequest(new { message = "只支援 JPG、PNG、GIF 格式" });

                // 3. 檢查檔案大小（2MB）
                if (file.Length > 2 * 1024 * 1024)
                    return BadRequest(new { message = "檔案大小不能超過 2MB" });

                // 4. 取得用戶ID
                var userIdClaim = User.FindFirst("UserId")?.Value;
                if (!int.TryParse(userIdClaim, out int userId))
                    return Unauthorized(new { message = "無效的認證Token" });

                // 5. 產生唯一檔名
                var fileExtension = Path.GetExtension(file.FileName);
                var fileName = $"user_{userId}_{DateTime.Now:yyyyMMdd_HHmmss}{fileExtension}";

                // 6. 設定儲存路徑
                var uploadPath = Path.Combine("wwwroot", "Userpic");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                var filePath = Path.Combine(uploadPath, fileName);

                // 7. 儲存檔案
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                // 8. 更新用戶資料中的圖片路徑
                var relativePath = $"/Userpic/{fileName}";
                var updateRequest = new UpdateUserRequestDTO { PicPath = relativePath };
                var result = await _authService.UpdateUserAsync(userId, updateRequest);

                if (!result)
                    return BadRequest(new { message = "更新用戶頭像失敗" });

                // 9. 返回結果
                return Ok(new
                {
                    success = true,
                    message = "頭像上傳成功",
                    data = new { picPath = relativePath }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "上傳失敗", error = ex.Message });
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

        // 密碼變更
        // POST: api/auth/change-password
        [HttpPost("change-password")]
        [Authorize] // 需要JWT Token才能存取
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDTO request)
        {
            try
            {
                // 1. 驗證請求資料
                if (request == null || string.IsNullOrEmpty(request.CurrentPassword) ||
                    string.IsNullOrEmpty(request.NewPassword) || string.IsNullOrEmpty(request.ConfirmPassword))
                {
                    return BadRequest(new { success = false, message = "請提供完整的密碼變更資訊" });
                }

                // 2. 從JWT Token中取得用戶ID
                var userIdClaim = User.FindFirst("UserId")?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
                {
                    return Unauthorized(new { success = false, message = "無效的認證Token" });
                }

                // 3. 調用認證服務進行密碼變更
                var result = await _authService.ChangePasswordAsync(userId, request);

                if (result)
                {
                    return Ok(new { success = true, message = "密碼變更成功" });
                }
                else
                {
                    return BadRequest(new { success = false, message = "密碼變更失敗，請檢查目前密碼是否正確" });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "伺服器內部錯誤", error = ex.Message });
            }
        }

    }
}
