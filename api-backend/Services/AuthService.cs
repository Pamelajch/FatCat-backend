using Microsoft.EntityFrameworkCore;
using api_backend.Models;
using api_backend.Models.DTO;

namespace api_backend.Services
{
    // 檔案結構提示：
    // 1. 使用適當的命名空間
    // 2. 建立 public class AuthService 實作 IAuthService
    // 3. 需要依賴注入 TeamDb2Context 和 JwtService
    // 4. 實作 LoginAsync 方法 - 驗證用戶帳號密碼
    // 5. 實作 RegisterAsync 方法 - 註冊新用戶
    // 6. 使用 BCrypt 驗證和加密密碼
    public class AuthService : IAuthService
    {
        private readonly TeamDb2Context _context;
        private readonly JwtService _jwtService;

        //建構函式：依賴注入資料庫上下文和JWT服務
        //用於存取資料庫和生成Token
        public AuthService(TeamDb2Context context, JwtService jwtService)
        {
            _context = context;
            _jwtService = jwtService;
        }


        //登入方法：驗證用戶帳號密碼,更新最後登入時間,生成JWT Token,回傳登入資料
        public async Task<LoginResponseDTO?> LoginAsync(LoginRequestDTO request)
        {
            try
            {
                //1.根據Email查詢用戶
                var user = await _context.Users.FirstOrDefaultAsync(u=>u.Email == request.Email);
                // 2. 檢查用戶是否存在
                if (user==null)
                {
                    return null; //用戶不存在
                }

                // 3. 驗證密碼
                if (!BCrypt.Net.BCrypt.Verify(request.Password, user.Password)) 
                {
                    return null; //密碼錯誤
                }

                // 4. 檢查用戶狀態（Status=1表示正常）
                if (user.Status != 1) 
                {
                    return null; //帳號被停用
                }

                // 5. 更新最後登入時間
                user.LastLogin = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                // 6. 生成JWT Token
                var token = _jwtService.GenerateToken(user);
                var tokenExpiry = _jwtService.GetTokenExpiry();

                // 7. 回傳登入成功資料
                return new LoginResponseDTO
                {
                    Token = token,
                    UserId = user.UserId,
                    Name = user.Name,
                    Email = user.Email,
                    ExpiresAt = tokenExpiry,
                    PicPath = user.PicPath
                };
            }
            catch (Exception ex)
            {
                // 記錄錯誤（實際專案中可以使用ILogger）
                // 這裡簡化處理
                return null;
            }
        }

        //註冊方法：檢查Email是否已存在,加密密碼,建立新用戶記錄,儲存到資料庫
        public async Task<bool> RegisterAsync(RegisterRequestDTO request) 
        {
            try
            {
                // 1. 檢查Email是否已存在
                var existingUser = await _context.Users.FirstOrDefaultAsync(u=>u.Email == request.Email);
                if (existingUser != null) 
                {
                    return false; //Email已存在
                }

                // 2. 加密密碼
                var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);

                // 3. 建立新用戶
                var newUser = new User
                {
                    Name = request.Name,
                    Email = request.Email,
                    Password = hashedPassword,
                    Phone = request.Phone,
                    Gender = request.Gender,
                    Birthdate = request.Birthdate,
                    Status = 1, //預設為正常狀態
                    Registerdate = DateTime.UtcNow,
                    IsThirdparty = false,
                    LastLogin = null, //註冊時還沒有登入
                    PicPath = null //預設無頭像
                };

                // 4. 儲存到資料庫
                _context.Users.Add(newUser);
                await _context.SaveChangesAsync();
                return true; //註冊成功
            }
            catch (Exception ex) 
            {
                // 記錄錯誤（實際專案中可以使用ILogger）
                return false; //註冊失敗
            
            }
        
        }
    }
}
