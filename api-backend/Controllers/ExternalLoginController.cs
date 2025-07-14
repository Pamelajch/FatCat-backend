using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using api_backend.Models.DTO;
using api_backend.Services;
using System.Security.Claims;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ExternalLoginController : ControllerBase
    {
        //依賴注入
        private readonly IExternalLoginService _externalLoginService;
        private readonly ILogger<ExternalLoginController> _logger;

        //建構函式
        public ExternalLoginController(
            IExternalLoginService externalLoginService,
            ILogger<ExternalLoginController> logger)
        {
            _externalLoginService = externalLoginService;
            _logger = logger;
        }

        // 測試端點 - 不需要認證
        // GET: api/ExternalLogin/test
        [HttpGet("test")]
        public IActionResult Test()
        {
            return Ok(new { 
                message = "ExternalLogin API 正常運作", 
                timestamp = DateTime.UtcNow,
                version = "1.0.0"
            });
        }

        // 取得使用者的外部登入資訊
        // GET: api/ExternalLogin/connections
        [Authorize]
        [HttpGet("connections")]
        public async Task<IActionResult> GetUserConnections()
        {
            try
            {
                // 從 Claims 中取得用戶 ID
                // 使用與其他控制器一致的 UserId claim
                var userIdClaim = User.FindFirst("UserId");
                // 檢查用戶 ID 是否存在且可轉換為整數
                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
                {
                    return Unauthorized(new { message = "無效的用戶身份" });
                }

                // 取得使用者的外部登入資訊(呼叫externalLoginService中的GetUserExternalLoginsAsync方法)
                //會回傳 List<ExternalLoginDTO> (包含登入提供者、提供者ID、建立日期等資訊)(也就是GetUserExternalLoginsAsync方法中的 externalLogins)
                var connections = await _externalLoginService.GetUserExternalLoginsAsync(userId);
                return Ok(new { success = true, data = connections });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user external connections");
                return StatusCode(500, new { message = "取得第三方帳號連結時發生錯誤" });
            }
        }

        //新增或綁定外部登入
        // POST: api/ExternalLogin/bind
        [Authorize]
        [HttpPost("bind")]
        public async Task<IActionResult> BindExternalLogin([FromBody] ExternalLoginRequestDTO request)
        {
            try
            {
                // 從 Claims 中取得用戶 ID
                var userIdClaim = User.FindFirst("UserId");

                // 如果用戶 ID Claim 不存在或無法轉換為整數，則返回未授權
                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
                {
                    return Unauthorized(new { message = "無效的用戶身份" });
                }

                // 驗證第三方 Token
                var isValidToken = await _externalLoginService.ValidateExternalTokenAsync(
                    request.LoginProvider,
                    request.AccessToken
                );

                if (!isValidToken)
                {
                    return BadRequest(new { message = "無效的第三方登入 Token" });
                }

                // 呼叫服務層綁定外部登入
                var result = await _externalLoginService.BindExternalLoginAsync(userId, request);

                if (result.Success)
                {
                    return Ok(result);
                }
                else
                {
                    return BadRequest(result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error binding external login");
                return StatusCode(500, new { message = "綁定第三方帳號時發生錯誤" });
            }
        }

        // 解除綁定外部登入
        // POST: api/ExternalLogin/unbind/{provider}
        [Authorize]
        [HttpPost("unbind/{provider}")]
        public async Task<IActionResult> UnbindExternalLogin(string provider)
        {
            try
            {
                var userIdClaim = User.FindFirst("UserId");
                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
                {
                    return Unauthorized(new { message = "無效的用戶身份" });
                }

                // 呼叫服務層(ExternalLoginService.cs中UnbindExternalLoginAsync方法)解除綁定外部登入
                var result = await _externalLoginService.UnbindExternalLoginAsync(userId, provider);
                
                if (result.Success)
                {
                    return Ok(result);
                }
                else
                {
                    return BadRequest(result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error unbinding external login");
                return StatusCode(500, new { message = "解除綁定第三方帳號時發生錯誤" });
            }
        }
    }
}