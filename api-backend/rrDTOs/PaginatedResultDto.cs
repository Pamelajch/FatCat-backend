// 檔案: rrDOTs/PaginatedResultDto.cs 分頁功能DTO
using System;
using System.Collections.Generic;

namespace api_backend.rrDOTs
{
    // 一個泛用的、可用於任何類型資料的分頁結果 DTO
    public class PaginatedResultDto<T> where T : class
    {
        // 當前頁面的資料列表
        public List<T> Items { get; set; }

        // --- 分頁資訊 ---
        public int PageNumber { get; set; } // 當前頁碼
        public int TotalPages { get; set; } // 總共有幾頁
        public int TotalCount { get; set; } // 總共有幾筆資料
        public bool HasPreviousPage => PageNumber > 1; // 是否有上一頁
        public bool HasNextPage => PageNumber < TotalPages; // 是否有下一頁
    }
}