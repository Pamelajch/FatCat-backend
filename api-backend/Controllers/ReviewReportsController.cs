using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_backend.Models;
using api_backend.rrDOTs;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReviewReportsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public ReviewReportsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/ReviewReports
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewReport>>> GetReviewReports()
        {
            return await _context.ReviewReports.ToListAsync();
        }

        // GET: api/ReviewReports/5
        //[HttpGet("{id}")]
        [HttpGet("user/{userId}")]
        public async Task<ActionResult<IEnumerable<ReportDto>>> GetUserReports(int userId)
        {
            // 這裡回傳你原本的 ReportDto，這樣就不會影響前台功能
            return await _context.ReviewReports
                .Where(r => r.UserId == userId)
                .Include(r => r.Review)
                .Include(r => r.ReasonType)
                .Include(r => r.ReportStatus)
                .Include(r => r.Admin)
                .Select(r => new ReportDto
                {
                    ReportId = r.ReportId,
                    CreatedAt = r.CreatedAt,
                    ReportedReviewId = r.ReviewId,
                    ReportedReviewComment = r.Review.Comment,
                    ReasonName = r.ReasonType.ReasonName,
                    ReasonComment = r.ReasonComment,
                    StatusId = r.ReportStatusId,
                    StatusName = r.ReportStatus.StatusName,
                    AdminName = r.Admin != null ? r.Admin.Name : null
                })
                .ToListAsync();
        }

        // PUT: api/ReviewReports/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutReviewReport(int id, ReviewReport reviewReport)
        {
            if (id != reviewReport.ReportId)
            {
                return BadRequest();
            }

            _context.Entry(reviewReport).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ReviewReportExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        // POST: api/ReviewReports
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<ReviewReport>> PostReviewReport(ReviewReport reviewReport)
        {
            _context.ReviewReports.Add(reviewReport);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetReviewReport", new { id = reviewReport.ReportId }, reviewReport);
        }

        // DELETE: api/ReviewReports/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReviewReport(int id)
        {
            var reviewReport = await _context.ReviewReports.FindAsync(id);
            if (reviewReport == null)
            {
                return NotFound();
            }

            _context.ReviewReports.Remove(reviewReport);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ReviewReportExists(int id)
        {
            return _context.ReviewReports.Any(e => e.ReportId == id);
        }


        // --- 以下是為「後台管理」新增的端點 ---

        // GET: api/ReviewReports/admin-view
        // 這個端點專門給後台管理頁面使用，回傳管理者需要的完整資訊

        // 檔案: ReviewReportsController.cs

        // 檔案: api_backend/Controllers/ReviewReportsController.cs
        [HttpGet("admin-view")]
        public async Task<ActionResult<IEnumerable<AdminReviewReportDto>>> GetReportsForAdmin([FromQuery] int? statusId)
        {
            var query = _context.ReviewReports
                .Include(r => r.Review)
                .Include(r => r.User)
                .Include(r => r.ReasonType)
                .Include(r => r.ReportStatus)
                .Include(r => r.Admin)
                .AsQueryable();

            if (statusId.HasValue)
            {
                query = query.Where(r => r.ReportStatusId == statusId.Value);
            }

            var reports = await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new AdminReviewReportDto
                {
                    ReportId = r.ReportId,
                    ReviewId = r.ReviewId,
                    ReviewContent = r.Review.Comment,      // 請再次確認你 Review Model 中的屬性名
                    UserId = r.UserId,
                    ReporterUserName = r.User.Name,      // 請再次確認你 User Model 中的屬性名
                    ReasonName = r.ReasonType.ReasonName,
                    ReasonComment = r.ReasonComment,
                    CreatedAt = r.CreatedAt,
                    ReportStatusId = r.ReportStatusId,
                    StatusName = r.ReportStatus.StatusName,
                    AdminId = r.AdminId,
                    AdminUserName = r.Admin != null ? r.Admin.Name : "N/A", 
                    ProcessedAt = r.ProcessedAt
                })
                .ToListAsync();

            return Ok(reports);
        }

        //審核檢舉通過或不通過
        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateReportStatus(int id, [FromBody] UpdateReportStatusDto dto)
        {
            // 1. 根據 ID 找出要更新的檢舉紀錄
            var reviewReport = await _context.ReviewReports.FindAsync(id);

            if (reviewReport == null)
            {
                return NotFound("找不到指定的檢舉紀錄。");
            }

            // 2. 更新欄位
            reviewReport.ReportStatusId = dto.NewStatusId;
            reviewReport.AdminId = dto.AdminId;
            reviewReport.ProcessedAt = DateTime.UtcNow; // 使用 UTC 標準時間，避免時區問題

            try
            {
                // 3. 儲存變更到資料庫
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                // 如果儲存失敗，回傳錯誤
                return StatusCode(500, $"更新資料庫時發生錯誤: {ex.Message}");
            }

            // 4. 回傳成功 (NoContent 通常用於 PUT/DELETE 成功後)
            return NoContent();
        }
        
    }

}



