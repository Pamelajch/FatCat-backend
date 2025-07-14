//// 檔案路徑: /Services/LiveStreamService.cs
//using Amazon.IVS;
//using Amazon.IVS.Model;
//using api_backend.Models;
//using api_backend.Models.Enums;
//using Microsoft.EntityFrameworkCore; // 假設你用 EF Core
//using api_backend.Data; // 換成你自己的 DbContext 命名空間

//namespace api_backend.Services;

//public class LiveStreamService
//{
//    private readonly YourDbContext _context; // 你的 DB Context
//    private readonly IAmazonIVS _ivsClient;

//    public LiveStreamService(YourDbContext context, IAmazonIVS ivsClient)
//    {
//        _context = context;
//        _ivsClient = ivsClient;
//    }

//    public async Task<Livestream> GetAndUpdateCurrentStreamAsync()
//    {
//        // 策略 1: 檢查資料庫是否已有 'Live' 狀態的直播
//        var liveStream = await _context.Livestreams
//            .FirstOrDefaultAsync(l => l.StreamStatus == (int)StreamStatusEnum.Live);

//        if (liveStream != null)
//        {
//            try
//            {
//                await _ivsClient.GetStreamAsync(new GetStreamRequest { ChannelArn = liveStream.IvsChannelArn });
//                return liveStream; // AWS 說還在線，直接回傳
//            }
//            catch (StreamNotFoundException)
//            {
//                // AWS 說停了，但 DB 狀態是 Live -> 同步狀態
//                liveStream.StreamStatus = (int)StreamStatusEnum.Ended;
//                liveStream.EndedAt = DateTime.UtcNow;
//                await _context.SaveChangesAsync();
//                return null; // 告訴 Controller 現在沒直播了
//            }
//        }

//        // 策略 2: 檢查是否有 'Scheduled' 的直播剛好開播了
//        var nextScheduled = await _context.Livestreams
//            .Where(l => l.StreamStatus == (int)StreamStatusEnum.Scheduled)
//            .OrderBy(l => l.ScheduledAt)
//            .FirstOrDefaultAsync();

//        if (nextScheduled != null)
//        {
//            try
//            {
//                await _ivsClient.GetStreamAsync(new GetStreamRequest { ChannelArn = nextScheduled.IvsChannelArn });
//                // 真的開播了！更新 DB
//                nextScheduled.StreamStatus = (int)StreamStatusEnum.Live;
//                nextScheduled.StartedAt = DateTime.UtcNow;
//                await _context.SaveChangesAsync();
//                return nextScheduled; // 回傳剛開播的這場
//            }
//            catch (StreamNotFoundException)
//            {
//                // 尚未開播，一切正常
//                return null;
//            }
//        }
//        return null; // 都沒有就回傳 null
//    }
//}