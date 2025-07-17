// Controllers/AnalysisController.cs
using api_backend.Models;
using api_backend.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace api_backend.Controllers
{
    // =================== 分析報表 - 會員 ===================
    [Route("api/[controller]")]
    [ApiController]
    public class AnalysisController : ControllerBase
    {
        private readonly TeamDb2Context _context; // 請替換成你的 DbContext 名稱

        public AnalysisController(TeamDb2Context context)
        {
            _context = context;
        }

        [HttpGet("member")]
        public async Task<ActionResult<MemberAnalysisDto>> GetMemberAnalysis(
            [FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {
            // 確保 endDate 包含當天結束的時間
            var adjustedEndDate = endDate.Date.AddDays(1).AddTicks(-1);

            // 1. 新註冊會員趨勢 (只看註冊日期)
            var newMemberTrend = await _context.Users
                .Where(u => u.Registerdate >= startDate && u.Registerdate <= adjustedEndDate)
                .GroupBy(u => u.Registerdate.Month)
                .Select(g => new { Month = g.Key, Count = g.Count() })
                .OrderBy(x => x.Month)
                .ToListAsync();

            var newMemberChart = new ChartData<int>
            {
                Labels = newMemberTrend.Select(x => $"{x.Month}月").ToList(),
                Values = newMemberTrend.Select(x => x.Count).ToList()
            };

            // 2. 會員忠誠度 & 3. 高消費會員排行榜 (看訂單日期)
            // 注意：這邊需要 Order Model，我先假設你有一個 Order Model 且包含 UserId, Orderdate, TotalAmount
            var userOrderStats = await _context.Orders
                .Where(o => o.Orderdate >= startDate && o.Orderdate <= adjustedEndDate)
                .GroupBy(o => o.UserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    OrderCount = g.Count(),
                    TotalSpending = g.Sum(o => o.TotalAmount) // 假設訂單總額欄位為 TotalAmount
                })
                .ToListAsync();

            // 2. 會員忠誠度分布
            var loyaltyCounts = new Dictionary<string, int>
            {
                { "1 次", 0 }, { "2-4 次", 0 }, { "5-10 次", 0 }, { "10+ 次", 0 }
            };
            foreach (var stat in userOrderStats)
            {
                if (stat.OrderCount == 1) loyaltyCounts["1 次"]++;
                else if (stat.OrderCount <= 4) loyaltyCounts["2-4 次"]++;
                else if (stat.OrderCount <= 10) loyaltyCounts["5-10 次"]++;
                else loyaltyCounts["10+ 次"]++;
            }
            var loyaltyChart = new ChartData<int>
            {
                Labels = loyaltyCounts.Keys.ToList(),
                Values = loyaltyCounts.Values.ToList()
            };

            // 3. 高消費會員排行榜
            var topSpenderIds = userOrderStats
                .OrderByDescending(s => s.TotalSpending)
                .Take(10)
                .ToList();
            var userIds = topSpenderIds.Select(s => s.UserId).ToList();
            var userNames = await _context.Users
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.Name);

            var topSpenders = topSpenderIds.Select(s => new TopSpenderDto
            {
                UserName = userNames.ContainsKey(s.UserId) ? userNames[s.UserId] : "未知用戶",
                TotalAmount = s.TotalSpending
            }).ToList();


            // 4. 會員性別分布 (此項不需時間篩選，分析的是所有會員)
            var genderDistribution = await _context.Users
                .GroupBy(u => u.Gender)
                .Select(g => new DistributionDto { Key = g.Key == 1 ? "男性" : (g.Key == 2 ? "女性" : "未提供"), Count = g.Count() })
                .ToListAsync();

            // 5. 會員年齡分布 (此項也不需時間篩選)
            var ageGroups = new Dictionary<string, Func<DateTime, bool>>
            {
                { "20歲以下", d => (DateTime.Today.Year - d.Year) < 20 },
                { "20-29歲", d => (DateTime.Today.Year - d.Year) >= 20 && (DateTime.Today.Year - d.Year) <= 29 },
                { "30-39歲", d => (DateTime.Today.Year - d.Year) >= 30 && (DateTime.Today.Year - d.Year) <= 39 },
                { "40-49歲", d => (DateTime.Today.Year - d.Year) >= 40 && (DateTime.Today.Year - d.Year) <= 49 },
                { "50歲以上", d => (DateTime.Today.Year - d.Year) >= 50 }
            };
            var allUsersWithBirthdate = await _context.Users.Where(u => u.Birthdate.HasValue).ToListAsync();
            var ageDistribution = ageGroups
                .Select(g => new DistributionDto
                {
                    Key = g.Key,
                    Count = allUsersWithBirthdate.Count(u => g.Value(u.Birthdate.Value))
                })
                .ToList();


            // 組合最終回傳的 DTO
            var result = new MemberAnalysisDto
            {
                NewMemberTrend = newMemberChart,
                LoyaltyDistribution = loyaltyChart,
                TopSpenders = topSpenders,
                GenderDistribution = genderDistribution,
                AgeDistribution = ageDistribution
            };

            return Ok(result);
        }


        // =================== 分析報表 - 產品 ===================

        [HttpGet("product")]
        public async Task<ActionResult<ProductAnalysisDto>> GetProductAnalysis(
        [FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {

            // ▼▼▼ 請將這段偵錯碼暫時貼在這裡 ▼▼▼
            var debug_OrderDetails = await _context.OrderDetails
                .Where(od => od.Order.Orderdate >= startDate && od.Order.Orderdate <= endDate)
                .Select(od => new {
                    od.OrderdetailId,
                    od.ProductName,
                    od.Quantity, // 直接看原始的 Quantity
                    OrderDate = od.Order.Orderdate
                })
                .Take(20) // 只取 20 筆來看就夠了
                .ToListAsync();

            // ▲▲▲ 偵錯碼結束 ▲▲▲
            var adjustedEndDate = endDate.Date.AddDays(1).AddTicks(-1);

            var query = _context.OrderDetails
                .Where(od => od.Order.Orderdate >= startDate && od.Order.Orderdate <= adjustedEndDate);

            // 產品銷售排行
            var productSales = await query
                .GroupBy(od => od.ProductName)
                .Select(g => new ProductRankingDto { Name = g.Key, TotalQuantity = g.Sum(od => od.Quantity ?? 0) })
                .OrderByDescending(p => p.TotalQuantity)
                .Take(10)
                .ToListAsync();

            // 類別銷售排行
            var categorySales = await query
                .Include(od => od.Item.Category)
                .GroupBy(od => od.Item.Category.Name)
                .Select(g => new ProductRankingDto { Name = g.Key, TotalQuantity = g.Sum(od => od.Quantity ?? 0) })
                .OrderByDescending(c => c.TotalQuantity)
                .Take(10)
                .ToListAsync();

            // 標籤銷售排行
            var tagSales = await query
            // 修正後的關聯路徑
            .Include(od => od.Item.ProductTags) // 從商品關聯到 ProductTag
                .ThenInclude(pt => pt.Tag)      // 再從 ProductTag 關聯到 Tag
            .SelectMany(od => od.Item.ProductTags.Select(pt => new { // 遍歷每個商品的 ProductTags 集合
                Quantity = od.Quantity ?? 0,
                TagName = pt.Tag.Name // 取得 Tag 的名稱
            }))
            .GroupBy(t => t.TagName)
            .Select(g => new ProductRankingDto { Name = g.Key, TotalQuantity = g.Sum(t => t.Quantity) })
            .OrderByDescending(t => t.TotalQuantity)
            .Take(10)
            .ToListAsync();

            // 【新增】商品分類(Sort)銷售排行
            var sortSales = await query
                .Include(od => od.Item.Sort)
                .Where(od => od.Item.Sort != null)
                .GroupBy(od => od.Item.Sort.Name)
                .Select(g => new ProductRankingDto { Name = g.Key, TotalQuantity = g.Sum(od => od.Quantity ?? 0) })
                .OrderByDescending(s => s.TotalQuantity)
                .Take(10)
                .ToListAsync();

            var result = new ProductAnalysisDto
            {
                ProductSales = productSales,
                CategorySales = categorySales,
                TagSales = tagSales, // 保留
                SortSales = sortSales  // 新增
            };

            return Ok(result);
        }

        // =================== 分析報表 - 銷售 ===================

        [HttpGet("sales")]
        public async Task<ActionResult<SalesAnalysisDto>> GetSalesAnalysis(
    [FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {
            var adjustedEndDate = endDate.Date.AddDays(1).AddTicks(-1);
            var currentYear = DateTime.Now.Year;

            // --- 1. 根據傳入日期範圍進行計算 ---
            var filteredOrders = await _context.Orders
                .Where(o => o.Orderdate >= startDate && o.Orderdate <= adjustedEndDate)
                .OrderBy(o => o.Orderdate)
                .ToListAsync();

            var selectedRangeTotal = filteredOrders.Sum(o => o.PayableAmount); //計算總額

            // 月份銷售趨勢 (Line Chart)
            var monthlySales = filteredOrders
                .GroupBy(o => o.Orderdate.ToString("yyyy-MM"))
                .Select(g => new SalesDataPoint
                {
                    Label = $"{DateTime.Parse(g.Key + "-01").Month}月",
                    Value = g.Sum(o => o.PayableAmount)
                })
                .ToList();

            // 每日銷售額 (Bar Chart) & 銷售數據明細 (Table)
            var dailySales = filteredOrders
                .GroupBy(o => o.Orderdate.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    TotalAmount = g.Sum(o => o.PayableAmount)
                })
                .ToList();

            var dailySalesChartData = dailySales.Select(d => new SalesDataPoint
            {
                Label = d.Date.ToString("MM/dd"),
                Value = d.TotalAmount
            }).ToList();

            var salesDetailsData = dailySales.Select(d => new SalesDetail
            {
                Date = d.Date.ToString("yyyy-MM-dd"),
                Amount = d.TotalAmount
            }).OrderByDescending(d => d.Date).ToList(); // 表格通常新的在前面

            // --- 2. 固定計算「今年度」的數據 ---
            var yearOrders = await _context.Orders
               .Where(o => o.Orderdate.Year == currentYear)
               .ToListAsync();

            // 今年營業額趨勢圖 (每月)
            // 1. 先把今年有數據的月份和對應的「營業額」放到字典中，方便查詢
            var revenueByMonth = yearOrders
                .GroupBy(o => o.Orderdate.Month)
                .ToDictionary(g => g.Key, g => g.Sum(o => o.PayableAmount));

            // 2. 先把今年有數據的月份和對應的「訂單量」放到字典中
            var orderCountByMonth = yearOrders
                .GroupBy(o => o.Orderdate.Month)
                .ToDictionary(g => g.Key, g => (decimal)g.Count()); // 使用 decimal 以匹配 DTO

            // 3. 產生一個 1 到 12 的完整月份列表
            var allMonths = Enumerable.Range(1, 12);

            // 4. 遍歷完整月份列表，從字典中取值，如果沒有就補 0
            var yearRevenueTrend = allMonths.Select(month => new SalesDataPoint
            {
                Label = $"{month}月",
                Value = revenueByMonth.ContainsKey(month) ? revenueByMonth[month] : 0
            }).ToList();

            var yearOrderCountTrend = allMonths.Select(month => new SalesDataPoint
            {
                Label = $"{month}月",
                Value = orderCountByMonth.ContainsKey(month) ? orderCountByMonth[month] : 0
            }).ToList();

            var result = new SalesAnalysisDto
            {
                SelectedRangeTotalRevenue = selectedRangeTotal,
                MonthlySales = monthlySales,
                DailySales = dailySalesChartData,
                SalesDetails = salesDetailsData,
                YearRevenueTrend = yearRevenueTrend,
                YearOrderCountTrend = yearOrderCountTrend
            };

            return Ok(result);
        }
    }
}