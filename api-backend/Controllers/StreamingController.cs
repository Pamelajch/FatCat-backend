using api_backend.DTOs;
using api_backend.Models;
using api_backend.rrDTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StreamingController : ControllerBase
    {
        private readonly TeamDb2Context _context;
        private readonly IConfiguration _configuration;

        // 建構函式維持原樣，不需要做任何修改
        public StreamingController(TeamDb2Context context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }


        // GET: /api/streaming/history - 取得過去的直播紀錄
        [HttpGet("history")]
        public async Task<ActionResult<IEnumerable<Livestream>>> GetStreamHistory()
        {
            var history = await _context.Livestreams
                .Where(l => l.StreamStatus == 2) // 2: ENDED
                .OrderByDescending(l => l.StartedAt)
                .Take(20) // 只取最近 20 筆
                .ToListAsync();

            return Ok(history);
        }


        // POST: /api/streaming/start - 管理員開始直播 (此方法完全不變)
        [HttpPost("start")]
        public async Task<ActionResult<StreamCredentialsDto>> StartStream([FromBody] StartStreamRequest request)
        {
            var existingLiveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);
            if (existingLiveStream != null)
            {
                return BadRequest("已經有一場直播正在進行中。");
            }

            var ivsConfig = _configuration.GetSection("IVS");

            var newStream = new Livestream
            {
                Title = request.Title,
                StreamStatus = 1, // 1: LIVE
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                ScheduledAt = DateTime.Now,
                AdminId = 1, // 暫時寫死
                //IvsChannelArn = ivsConfig["ChannelArn"],
                IvsPlaybackUrl = ivsConfig["PlaybackUrl"],
                IvsStreamKey = ivsConfig["StreamKey"],
            };

            _context.Livestreams.Add(newStream);
            await _context.SaveChangesAsync();

            return Ok(new StreamCredentialsDto
            {
                IngestEndpoint = $"rtmps://{ivsConfig["IngestEndpoint"]}:443/app/",
                StreamKey = ivsConfig["StreamKey"]
            });
        }

        // POST: /api/streaming/end - 管理員結束直播 (此方法完全不變)
        [HttpPost("end")]
        public async Task<IActionResult> EndStream()
        {
            var liveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);
            if (liveStream == null)
            {
                return NotFound("目前沒有正在進行的直播。");
            }

            liveStream.StreamStatus = 2; // 2: ENDED
            liveStream.EndedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok("直播已成功結束。");
        }

        // GET: /api/streaming/current - 任何人檢查當前直播
        [HttpGet("current")]
        public async Task<ActionResult<CurrentStreamDto>> GetCurrentStream()
        {
            var liveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);

            if (liveStream == null)
            {
                return Ok(null);
            }

            return Ok(new CurrentStreamDto
            {
                Title = liveStream.Title,
                PlaybackUrl = liveStream.IvsPlaybackUrl
                // ---【修改】不再回傳 ChatRoomArn ---
            });
        }

        // --- 【修改】將整個 GetChatToken 方法完整移除或註解 ---
        /*
        [HttpPost("chat-token")]
        public async Task<ActionResult<string>> GetChatToken()
        {
           // 所有跟 Chat Token 相關的程式碼都先暫時移除
        }
        */
    }
}
