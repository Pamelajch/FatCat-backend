//using Amazon.IVSChat;
//using Amazon.IVSChat.Model;
//using api_backend.DTOs;
//using api_backend.Models;
//using api_backend.rrDTOs;
//using Microsoft.AspNetCore.Mvc;
//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.Configuration; // 引用 IConfiguration
//using System;
//using System.Linq;
//using System.Threading.Tasks;

//namespace api_backend.Controllers
//{
//    [Route("api/[controller]")]
//    [ApiController]
//    public class StreamingController : ControllerBase
//    {
//        private readonly TeamDb2Context _context;
//        private readonly IConfiguration _configuration; // 用於讀取 appsettings

//        public StreamingController(TeamDb2Context context, IConfiguration configuration)
//        {
//            _context = context;
//            _configuration = configuration;
//        }

//        // POST: /api/streaming/start - 管理員開始直播
//        [HttpPost("start")]
//        public async Task<ActionResult<StreamCredentialsDto>> StartStream([FromBody] StartStreamRequest request)
//        {
//            // 檢查是否已有正在直播的場次
//            var existingLiveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);
//            if (existingLiveStream != null)
//            {
//                return BadRequest("已經有一場直播正在進行中。");
//            }

//            // 從設定檔讀取 IVS 資訊
//            var ivsConfig = _configuration.GetSection("IVS");

//            var newStream = new Livestream
//            {
//                Title = request.Title,
//                StreamStatus = 1, // 1: LIVE
//                StartedAt = DateTime.UtcNow, // 建議使用 UTC 時間
//                CreatedAt = DateTime.UtcNow,
//                AdminId = 1, // 暫時寫死，未來應從使用者驗證中取得
//                IvsChannelArn = ivsConfig["ChannelArn"],
//                IvsPlaybackUrl = ivsConfig["PlaybackUrl"],
//                IvsStreamKey = ivsConfig["StreamKey"]
//            };

//            _context.Livestreams.Add(newStream);
//            await _context.SaveChangesAsync();

//            return Ok(new StreamCredentialsDto
//            {
//                IngestEndpoint = $"rtmps://{ivsConfig["IngestEndpoint"]}:443/app/",
//                StreamKey = ivsConfig["StreamKey"]
//            });
//        }

//        // POST: /api/streaming/end - 管理員結束直播
//        [HttpPost("end")]
//        public async Task<IActionResult> EndStream()
//        {
//            var liveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);
//            if (liveStream == null)
//            {
//                return NotFound("目前沒有正在進行的直播。");
//            }

//            liveStream.StreamStatus = 2; // 2: ENDED
//            liveStream.EndedAt = DateTime.UtcNow;
//            await _context.SaveChangesAsync();

//            return Ok("直播已成功結束。");
//        }

//        // GET: /api/streaming/current - 任何人檢查當前直播
//        [HttpGet("current")]
//        public async Task<ActionResult<CurrentStreamDto>> GetCurrentStream()
//        {
//            var liveStream = await _context.Livestreams.FirstOrDefaultAsync(l => l.StreamStatus == 1);

//            if (liveStream == null)
//            {
//                return Ok(null); // 沒有直播，回傳 null
//            }

//            return Ok(new CurrentStreamDto
//            {
//                Title = liveStream.Title,
//                PlaybackUrl = liveStream.IvsPlaybackUrl,
//                ChatRoomArn = _configuration["IVS:ChatRoomArn"]
//            });
//        }

//        // POST: /api/streaming/chat-token - 登入的使用者取得聊天通行證
//        [HttpPost("chat-token")]
//        public async Task<ActionResult<string>> GetChatToken()
//        {
//            // 在真實世界，這裡需要有使用者驗證機制，例如 [Authorize]
//            var userId = "user-" + Guid.NewGuid().ToString(); // 暫時用隨機ID，未來應從登入資訊取得

//            var chatRoomArn = _configuration["IVS:ChatRoomArn"];
//            if (string.IsNullOrEmpty(chatRoomArn))
//            {
//                return StatusCode(500, "IVS Chat Room ARN 未設定。");
//            }

//            // 建立 IVSChat 客戶端
//            var chatClient = new AmazonIVSChatClient();

//            var request = new CreateChatTokenRequest
//            {
//                RoomIdentifier = chatRoomArn,
//                UserId = userId,
//                Capabilities = new System.Collections.Generic.List<string> { "SEND_MESSAGE" }, // 允許使用者發送訊息
//                SessionDurationInMinutes = 60 // Token 有效期 60 分鐘
//            };

//            try
//            {
//                var response = await chatClient.CreateChatTokenAsync(request);
//                return Ok(response.Token);
//            }
//            catch (Exception ex)
//            {
//                return StatusCode(500, $"產生 Chat Token 失敗: {ex.Message}");
//            }
//        }
//    }
//}