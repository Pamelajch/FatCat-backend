//rr新增來用管理者部分的

// src/Services/AdminAuthService.cs

using api_backend.Models;
using api_backend.rrDOTs;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace api_backend.Services
{
    public class AdminAuthService : IAdminAuthService
    {
        private readonly TeamDb2Context _context;
        private readonly JwtService _jwtService; // 我們會共用你隊友已經做好的 JwtService

        public AdminAuthService(TeamDb2Context context, JwtService jwtService)
        {
            _context = context;
            _jwtService = jwtService;
        }

        public async Task<string> LoginAsync(AdminLoginDto loginDto)
        {
            var admin = await _context.Admins
       .FirstOrDefaultAsync(a => a.Email == loginDto.Email);

            if (admin == null || admin.Password != loginDto.Password)
            {  
                return null;
            }

            //  將 loginDto.RememberMe 傳遞過去
            return _jwtService.GenerateTokenForAdmin(admin, loginDto.RememberMe);

        }
    }
}