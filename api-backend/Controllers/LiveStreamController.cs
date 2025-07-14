//// 檔案路徑: /Controllers/LiveStreamController.cs
//using api_backend.Services;
//using Microsoft.AspNetCore.Mvc;

//namespace api_backend.Controllers;

//[Route("api/[controller]")]
//[ApiController]
//public class LiveStreamController : ControllerBase
//{
//    private readonly LiveStreamService _liveStreamService;

//    public LiveStreamController(LiveStreamService liveStreamService)
//    {
//        _liveStreamService = liveStreamService;
//    }

//    [HttpGet("current")]
//    public async Task<IActionResult> GetCurrentLiveStream()
//    {
//        var stream = await _liveStreamService.GetAndUpdateCurrentStreamAsync();

//        if (stream != null)
//        {
//            return Ok(new
//            {
//                isLive = true,
//                title = stream.Title,
//                description = stream.Description,
//                playbackUrl = stream.IvsPlaybackUrl,
//                startedAt = stream.StartedAt
//            });
//        }

//        return Ok(new { isLive = false });
//    }
//}