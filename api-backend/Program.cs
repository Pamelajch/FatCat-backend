using api_backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using api_backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

//註冊TeamDb2 資料內容類別到DI容器
builder.Services.AddDbContext<TeamDb2Context>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("TeamDb2")).LogTo(Console.WriteLine, LogLevel.Information);

});

//設定CORS權限(先做全開放，後面再一步步限縮)
string CorsPolicyName = "AllowAllOrigins"; //權限名稱 AllowAllOrigins
builder.Services.AddCors(options =>
{
    options.AddPolicy(name: CorsPolicyName, 
        builder => 
        {
            builder.AllowAnyOrigin()
                   .AllowAnyMethod()
                   .AllowAnyHeader();        
        });
});

//設定JWT認證
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]))
        };
    });

//註冊JWT自定義服務
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<JwtService>();

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//套用CORS權限(在program.cs套用，會影響專案所有的api控制器)
app.UseCors(CorsPolicyName);
app.UseHttpsRedirection();
app.UseAuthentication(); //JWT認證
app.UseAuthorization(); 

app.UseAuthorization();
app.UseStaticFiles(); //讓 wwwroot 資料夾裡的圖可以被瀏覽器讀到
app.MapControllers();

app.Run();
