using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Web;
using System.Security.Cryptography;
using System.Linq;
using System.Collections.Generic;
using api_backend.Models.DTO;

// 這邊是命名空間，依專案調整
namespace api_backend.Controllers
{

    [Route("api/[controller]")]
    [ApiController]
    public class EcpayController : ControllerBase
    {
        private const string MerchantID = "3002607"; // 測試用 MerchantID
        private const string HashKey = "pwFHCqoQZGmho4w6"; // 測試用 HashKey
        private const string HashIV = "EkRm7iFT261dpevs"; // 測試用 HashIV
        private const string ECPayGateway = "https://payment-stage.ecpay.com.tw/Cashier/AioCheckOut/V5";

        [HttpPost]
        public IActionResult CreateECPayPayment([FromBody] ECPayOrderDto dto)
        {
            // 使用前端傳入的金額 (或從資料庫抓也可，確保一致性)
            int totalAmount = (int)Math.Round(dto.PayableAmount, 0, MidpointRounding.AwayFromZero);
            if (totalAmount <= 0)
                return BadRequest("付款金額必須大於 0");


            var order = new Dictionary<string, string>
            {
                { "MerchantID", MerchantID },
                { "MerchantTradeNo", $"EC{DateTime.Now:yyyyMMddHHmmss}" },
                { "MerchantTradeDate", DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss") },
                { "PaymentType", "aio" },
                { "TotalAmount", totalAmount.ToString() },
                { "TradeDesc", "購物平台訂單付款" },
                { "ItemName", "商品一批" },
                { "ReturnURL", "https://你的網域/api/ecpay/callback" },    // 付款成功綠界會回傳這裡
                { "OrderResultURL", "https://你的前端/checkfinish" },     // 付款完成前端導向
                { "ChoosePayment", "Credit" },
                { "EncryptType", "1" }
            };

            string checkMacValue = GenerateCheckMacValue(order);
            order.Add("CheckMacValue", checkMacValue);

            var sb = new StringBuilder();
            sb.AppendLine($"<form id='ecpay-form' method='post' action='{ECPayGateway}'>");
            foreach (var kv in order)
            {
                sb.AppendLine($"<input type='hidden' name='{kv.Key}' value='{HttpUtility.HtmlEncode(kv.Value)}' />");
            }
            sb.AppendLine("</form>");
            sb.AppendLine("<script>document.getElementById('ecpay-form').submit();</script>");

            return Content(sb.ToString(), "text/html");
        }

        private string GenerateCheckMacValue(Dictionary<string, string> parameters)
        {
            var sorted = parameters.OrderBy(p => p.Key)
                                   .Select(p => $"{p.Key}={p.Value}")
                                   .ToList();

            var raw = $"HashKey={HashKey}&{string.Join("&", sorted)}&HashIV={HashIV}";

            // 先用特殊規則 URL Encode，注意要先 ToLower() 再做替換
            var encoded = UrlEncodeToECPaySpec(raw).ToLower();

            var result = ComputeSHA256Hash(encoded);

            return result.ToUpper();
        }

        private string UrlEncodeToECPaySpec(string input)
        {
            var encoded = HttpUtility.UrlEncode(input).ToLower();

            // 按綠界規範替換（順序不能亂）
            encoded = encoded.Replace("%2d", "-")
                             .Replace("%5f", "_")
                             .Replace("%2e", ".")
                             .Replace("%21", "!")
                             .Replace("%2a", "*")
                             .Replace("%28", "(")
                             .Replace("%29", ")")
                             .Replace("%20", "+");  // 空白用 + 代替

            return encoded;
        }

        private string ComputeSHA256Hash(string raw)
        {
            using var sha256 = SHA256.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(raw);
            byte[] hash = sha256.ComputeHash(bytes);
            // 注意要回傳大寫字串
            return BitConverter.ToString(hash).Replace("-", "").ToUpper();
        }

    }
}
