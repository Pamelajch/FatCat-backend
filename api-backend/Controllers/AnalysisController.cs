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
            var adjustedEndDate = endDate.Date.AddDays(1).AddTicks(-1);

            // 【新】1. 區間新註冊會員數 (從趨勢圖變成一個數字)
            var newMemberCount = await _context.Users
                .CountAsync(u => u.Registerdate >= startDate && u.Registerdate <= adjustedEndDate);

            // 2. 獲取在該區間內有「消費」的會員 UserIds
            var activeUserIds = await _context.Orders
                .Where(o => o.Orderdate >= startDate && o.Orderdate <= adjustedEndDate)
                .Select(o => o.UserId)
                .Distinct()
                .ToListAsync();

            // 【新】3. 會員性別分布 (只分析在該區間有消費的會員)
            var genderDistribution = await _context.Users
                .Where(u => activeUserIds.Contains(u.UserId))
                .GroupBy(u => u.Gender)
                .Select(g => new DistributionDto { Key = g.Key == 1 ? "男性" : (g.Key == 2 ? "女性" : "未提供"), Count = g.Count() })
                .ToListAsync();

            // 【新】4. 會員年齡分布 (也只分析在該區間有消費的會員)
            var now = DateTime.Today;
            var activeUsersWithBirthdate = await _context.Users
                .Where(u => activeUserIds.Contains(u.UserId) && u.Birthdate.HasValue)
                .ToListAsync();

            var ageGroups = new Dictionary<string, int> { { "20歲以下", 0 }, { "20-29歲", 0 }, { "30-39歲", 0 }, { "40-49歲", 0 }, { "50歲以上", 0 } };
            foreach (var user in activeUsersWithBirthdate)
            {
                var age = now.Year - user.Birthdate.Value.Year;
                if (user.Birthdate.Value.Date > now.AddYears(-age)) age--;

                if (age < 20) ageGroups["20歲以下"]++;
                else if (age <= 29) ageGroups["20-29歲"]++;
                else if (age <= 39) ageGroups["30-39歲"]++;
                else if (age <= 49) ageGroups["40-49歲"]++;
                else ageGroups["50歲以上"]++;
            }
            var ageDistribution = ageGroups.Select(g => new DistributionDto { Key = g.Key, Count = g.Value }).ToList();

            // 5. 會員忠誠度 & 高消費會員 (邏輯不變，但改用 PayableAmount)
            var userOrderStats = await _context.Orders
                .Where(o => o.Orderdate >= startDate && o.Orderdate <= adjustedEndDate)
                .GroupBy(o => o.UserId)
                .Select(g => new {
                    UserId = g.Key,
                    OrderCount = g.Count(),
                    TotalSpending = g.Sum(o => o.PayableAmount) // 【推薦】改用實收金額
                }).ToListAsync();

            var loyaltyCounts = new Dictionary<string, int> { { "1 次", 0 }, { "2-4 次", 0 }, { "5-10 次", 0 }, { "10+ 次", 0 } };
            foreach (var stat in userOrderStats)
            {
                if (stat.OrderCount == 1) loyaltyCounts["1 次"]++;
                else if (stat.OrderCount <= 4) loyaltyCounts["2-4 次"]++;
                else if (stat.OrderCount <= 10) loyaltyCounts["5-10 次"]++;
                else loyaltyCounts["10+ 次"]++;
            }
            var loyaltyChart = new ChartData<int> { Labels = loyaltyCounts.Keys.ToList(), Values = loyaltyCounts.Values.ToList() };

            var topSpenderStats = userOrderStats.OrderByDescending(s => s.TotalSpending).Take(10).ToList();
            var userIds = topSpenderStats.Select(s => s.UserId).ToList();
            var userNames = await _context.Users.Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.Name);
            var topSpenders = topSpenderStats.Select(s => new TopSpenderDto { UserName = userNames.ContainsKey(s.UserId) ? userNames[s.UserId] : "未知用戶", TotalAmount = s.TotalSpending }).ToList();

            // 【新】組合最終回傳的 DTO
            var result = new MemberAnalysisDto
            {
                NewMemberCount = newMemberCount, // 改成單一數字
                GenderDistribution = genderDistribution,
                AgeDistribution = ageDistribution,
                LoyaltyDistribution = loyaltyChart,
                TopSpenders = topSpenders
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