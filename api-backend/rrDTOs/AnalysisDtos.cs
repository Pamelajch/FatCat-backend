// DTOs/AnalysisDtos.cs 
namespace api_backend.DTOs
{
    //=========================== 分析報表 - 會員 ===============================

    // 通用圖表數據結構
    public class ChartData<T>
    {
        public List<string> Labels { get; set; }
        public List<T> Values { get; set; }
    }

    // 高消費會員排行榜的單筆資料結構
    public class TopSpenderDto
    {
        public string UserName { get; set; }
        public decimal TotalAmount { get; set; }
    }

    // 性別/年齡分佈的單筆資料結構
    public class DistributionDto
    {
        public string Key { get; set; } // e.g., "男性", "20-29歲"
        public int Count { get; set; }
    }

    // 會員分析頁面所需的完整數據包
    // DTOs/AnalysisDtos.cs
    public class MemberAnalysisDto
    {
        // 將 (圖表資料結構) >>　NewMemberCount (一個單純的數字)
        public int NewMemberCount { get; set; }

        public List<DistributionDto> GenderDistribution { get; set; }
        public List<DistributionDto> AgeDistribution { get; set; }
        public ChartData<int> LoyaltyDistribution { get; set; }
        public List<TopSpenderDto> TopSpenders { get; set; }
    }

    //=========================== 分析報表 - 產品 ===============================

    // 通用的排行資料結構
    public class ProductRankingDto
    {
        public string Name { get; set; } // 產品/類別/標籤的名稱
        public int TotalQuantity { get; set; } // 總銷售數量
    }

    // 產品分析頁面所需的完整數據包
    public class ProductAnalysisDto
    {
        public List<ProductRankingDto> CategorySales { get; set; }
        public List<ProductRankingDto> TagSales { get; set; }
        public List<ProductRankingDto> ProductSales { get; set; }
        public List<ProductRankingDto> SortSales { get; set; }
    }

    //=========================== 分析報表 - 銷售 ===============================

    // 通用於圖表的資料點結構
    public class SalesDataPoint
    {
        public string Label { get; set; } // X軸標籤 (例如: '一月', '07-15')
        public decimal Value { get; set; } // Y軸數值 (例如: 銷售額, 訂單數)
    }

    // 用於銷售數據明細表格的結構
    public class SalesDetail
    {
        public string Date { get; set; }
        public decimal Amount { get; set; }
    }

    // 銷售分析頁面所需的完整數據包
    public class SalesAnalysisDto
    {
        // --- 以下為根據前端選擇的日期範圍動態計算 ---
        public decimal SelectedRangeTotalRevenue { get; set; }
        public List<SalesDataPoint> MonthlySales { get; set; }
        public List<SalesDataPoint> DailySales { get; set; }
        public List<SalesDetail> SalesDetails { get; set; }

        // --- 以下為固定計算「今年度」的統計數據 ---
        public List<SalesDataPoint> YearRevenueTrend { get; set; }
        public List<SalesDataPoint> YearOrderCountTrend { get; set; }
    }
}