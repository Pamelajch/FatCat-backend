using api_backend.Models;
using api_backend.rrDOTs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ComplaintsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public ComplaintsController(TeamDb2Context context)
        {
            _context = context;
        }

        // --- Endpoint 1: 取得當前使用者的所有申訴紀錄 ---
        [HttpGet("my-complaints")]
        [Authorize]
        public async Task<ActionResult<IEnumerable<ComplaintDto>>> GetMyComplaints()
        {
            // vvvvvvvvvv 【核心修正】使用你專案中正確的 Claim 名稱 "UserId" vvvvvvvvvvvv
            var userIdStr = User.FindFirst("UserId")?.Value;
            // ^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^

            if (!int.TryParse(userIdStr, out int currentUserId))
            {
                return Unauthorized("無法識別使用者身分。");
            }

            var complaints = await _context.Complaints
                .Where(c => c.UserId == currentUserId)
                .Include(c => c.ComplaintType)
                .Include(c => c.ComplaintStatus)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ComplaintDto
                {
                    ComplaintId = c.ComplaintId,
                    OrderId = c.OrderId,
                    Subject = c.Subject,
                    Description = c.Description,
                    ComplaintTypeName = c.ComplaintType.TypeName,
                    ComplaintStatusName = c.ComplaintStatus.StatusName,
                    CreatedAt = c.CreatedAt,
                    ResponseText = c.ResponseText,
                    ResolvedAt = c.ResolvedAt
                })
                .ToListAsync();

            return Ok(complaints);
        }

        // --- Endpoint 2: 取得所有可用的申訴類型 ---
        [HttpGet("types")]
        public async Task<ActionResult<IEnumerable<ComplaintType>>> GetComplaintTypes()
        {
            return await _context.ComplaintTypes
                .Where(ct => ct.IsActive)
                .ToListAsync();
        }

        // --- Endpoint 3: 提交一個新的申訴 ---
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<Complaint>> CreateComplaint([FromForm] ComplaintCreateDto createDto)
        {
            //   【統一使用你專案中正確的 Claim 名稱 "UserId"】
            var userIdStr = User.FindFirst("UserId")?.Value;

            if (!int.TryParse(userIdStr, out int currentUserId))
            {
                return Unauthorized("無法識別使用者身分。");
            }

            var orderExists = await _context.Orders
                .AnyAsync(o => o.OrderId == createDto.OrderId && o.UserId == currentUserId);
            if (!orderExists)
            {
                return BadRequest("指定的訂單不存在或不屬於您。");
            }

            var complaint = new Complaint
            {
                UserId = currentUserId,
                OrderId = createDto.OrderId,
                Subject = createDto.Subject,
                ComplaintTypeId = createDto.ComplaintTypeId,
                Description = createDto.Description,
                ComplaintStatusId = 1, // 假設 1 = 待處理
                CreatedAt = DateTime.Now
            };

            _context.Complaints.Add(complaint);
            await _context.SaveChangesAsync();

            //          【核心修正補上完整的檔案儲存邏輯】
            if (createDto.Attachments != null && createDto.Attachments.Count > 0)
            {
                var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "complaints");
                Directory.CreateDirectory(uploadsFolder);

                foreach (var file in createDto.Attachments)
                {
                    if (file.Length > 0)
                    {
                        var uniqueFileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                        var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(fileStream);
                        }

                        var attachment = new ComplaintAttachment
                        {
                            ComplaintId = complaint.ComplaintId, // 關聯到剛剛建立的 Complaint
                            FilePath = Path.Combine("/uploads/complaints", uniqueFileName).Replace('\\', '/'),
                            FileName = file.FileName,
                            FileType = file.ContentType,
                            UploadedUserId = currentUserId, // 記錄是哪個使用者上傳的
                            UploadedAt = DateTime.Now
                        };
                        _context.ComplaintAttachments.Add(attachment);
                    }
                }
                await _context.SaveChangesAsync(); // 第二次儲存，寫入所有附件的紀錄
            }

            return CreatedAtAction(nameof(GetMyComplaints), new { id = complaint.ComplaintId }, complaint);
        }
    }
}
