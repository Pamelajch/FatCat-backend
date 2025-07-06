using api_backend.Models;
using api_backend.rrDOTs; // 👈 記得 using 你的 DTOs 資料夾
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    [Route("api/admin/[controller]")] // 👈 建議加上 /admin 前綴，表明這是後台管理 API
    [ApiController]
    public class CampaignsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public CampaignsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/admin/Campaigns
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CampaignDto>>> GetCampaigns()
        {
            var campaigns = await _context.Campaigns
                .Include(c => c.Admin) // 載入關聯的 Admin 資料
                .OrderByDescending(c => c.UploadedAt)
                .Select(c => new CampaignDto // 轉換成 DTO
                {
                    CampaignId = c.CampaignId,
                    Title = c.Title,
                    Content = c.Content,
                    CoverImageUrl = c.CoverImageUrl,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    IsPublished = c.IsPublished,
                    CallToActionUrl = c.CallToActionUrl,
                    UploadedAt = c.UploadedAt,
                    AdminName = c.Admin.Name // 從關聯物件取得 AdminName
                })
                .ToListAsync();

            return Ok(campaigns);
        }

        // GET: api/admin/Campaigns/5
        [HttpGet("{id}")]
        public async Task<ActionResult<CampaignDto>> GetCampaign(int id)
        {
            var campaign = await _context.Campaigns
                .Include(c => c.Admin)
                .Select(c => new CampaignDto
                {
                    CampaignId = c.CampaignId,
                    Title = c.Title,
                    Content = c.Content,
                    CoverImageUrl = c.CoverImageUrl,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    IsPublished = c.IsPublished,
                    CallToActionUrl = c.CallToActionUrl,
                    UploadedAt = c.UploadedAt,
                    AdminName = c.Admin.Name
                })
                .FirstOrDefaultAsync(c => c.CampaignId == id);

            if (campaign == null)
            {
                return NotFound();
            }

            return Ok(campaign);
        }

        // PUT: api/admin/Campaigns/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCampaign(int id, [FromBody] CampaignUpdateDto campaignUpdateDto)
        {
            var campaign = await _context.Campaigns.FindAsync(id);
            if (campaign == null)
            {
                return NotFound();
            }

            // 從 DTO 更新資料，避免 over-posting
            campaign.Title = campaignUpdateDto.Title;
            campaign.Content = campaignUpdateDto.Content;
            campaign.CoverImageUrl = campaignUpdateDto.CoverImageUrl;
            campaign.StartDate = campaignUpdateDto.StartDate;
            campaign.EndDate = campaignUpdateDto.EndDate;
            campaign.IsPublished = campaignUpdateDto.IsPublished;
            campaign.CallToActionUrl = campaignUpdateDto.CallToActionUrl;
            // AdminId 和 UploadedAt 不應該在這裡被修改

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // POST: api/admin/Campaigns
        [HttpPost]
        public async Task<ActionResult<CampaignDto>> PostCampaign([FromBody] CampaignCreateDto campaignCreateDto)
        {
            var adminId = 1; // 假設是 1 號管理員，之後從 Token 拿

            var campaign = new Campaign
            {
                Title = campaignCreateDto.Title,
                Content = campaignCreateDto.Content,
                CoverImageUrl = campaignCreateDto.CoverImageUrl,
                StartDate = campaignCreateDto.StartDate,
                EndDate = campaignCreateDto.EndDate,
                IsPublished = campaignCreateDto.IsPublished,
                CallToActionUrl = campaignCreateDto.CallToActionUrl,
                UploadedAt = DateTime.UtcNow,
                AdminId = adminId
            };

            _context.Campaigns.Add(campaign);
            await _context.SaveChangesAsync();

            // 查詢剛新增的資料以包含 AdminName
            var newCampaignDto = await GetCampaign(campaign.CampaignId);

            return CreatedAtAction(nameof(GetCampaign), new { id = campaign.CampaignId }, newCampaignDto.Value);
        }

        // DELETE: api/admin/Campaigns/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCampaign(int id)
        {
            var campaign = await _context.Campaigns.FindAsync(id);
            if (campaign == null)
            {
                return NotFound();
            }

            _context.Campaigns.Remove(campaign); // 活動頁通常可以真的刪除
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool CampaignExists(int id)
        {
            return _context.Campaigns.Any(e => e.CampaignId == id);
        }
    }
}
