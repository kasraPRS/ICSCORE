using Microsoft.AspNetCore.Mvc;
using UserApi.Core.DTOs.Fulfillment.Requests;

namespace UserApi.Controllers
{
    [ApiController]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class MockFulfillmentController : ControllerBase
    {
        private static readonly Dictionary<string, string> OrderStates = new();
        private readonly IWebHostEnvironment _environment;

        public MockFulfillmentController(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        [HttpPost("core/token")]
        public IActionResult Token([FromBody] FulfillmentTokenRequestDto request)
        {
            if (_environment.IsProduction())
                return NotFound();

            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
                return Ok(new { token = "", expirationMinutes = "0" });

            return Ok(new { token = "mock-token-local", expirationMinutes = "1440" });
        }

        [HttpPost("core/v1/goodTypes/insertMyGoodType")]
        public IActionResult InsertMyGoodType([FromBody] InsertGoodTypeRequestDto request)
        {
            if (_environment.IsProduction())
                return NotFound();

            if (request.GoodType is null || string.IsNullOrWhiteSpace(request.GoodType.ProductCode))
                return Ok(new { status = "2", message = "ورودی نامعتبر" });

            var warehouseCode = $"PRDT-{Math.Abs(request.GoodType.ProductCode.GetHashCode()):00000000}";

            return Ok(new
            {
                status = "0",
                message = "OK",
                goodType = new
                {
                    name = request.GoodType.Name,
                    productCode = request.GoodType.ProductCode,
                    productWarehouseCode = warehouseCode,
                    weight = request.GoodType.Weight,
                    length = request.GoodType.Length,
                    width = request.GoodType.Width,
                    height = request.GoodType.Height,
                    hasSerial = "0",
                    stock = "100",
                    goodCategoryName = "Mock Category"
                }
            });
        }

        [HttpPost("core/v1/orders/getOrderState")]
        public IActionResult GetOrderState([FromBody] GetOrderStateRequestDto request) =>
            _environment.IsProduction()
                ? NotFound()
                : Ok(new { status = "78", message = "کد رهگیری نامعتبر" });
    }
}
