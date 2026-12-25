using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.DTOs.Fulfillment.Requests;
using UserApi.Core.Exceptions;
using UserApi.Services.Fulfillment;

namespace UserApi.Tests;

public sealed class FulfillmentHttpClientTests
{
    [Fact]
    public async Task GetOrderState_ObtainsTokenOnce_AndSendsAuthorizationHeader()
    {
        var handler = new RecordingHandler(request =>
        {
            if (request.RequestUri?.PathAndQuery == "/core/token")
            {
                return Json(HttpStatusCode.OK, new
                {
                    token = "fulfillment-token",
                    expirationMinutes = 30
                });
            }

            if (request.RequestUri?.PathAndQuery == "/core/v1/orders/getOrderState")
            {
                Assert.NotNull(request.Headers.Authorization);
                Assert.Equal("fulfillment-token", request.Headers.Authorization!.Scheme);
                return Json(HttpStatusCode.OK, new
                {
                    status = 0,
                    message = "ok",
                    state = new { trackingCode = "TRACK-1", state = "PROCESSING" }
                });
            }

            throw new InvalidOperationException($"Unexpected fulfillment path: {request.RequestUri?.PathAndQuery}");
        });

        var client = CreateClient(handler);
        var first = await client.GetOrderStateAsync("TRACK-1");
        var second = await client.GetOrderStateAsync("TRACK-1");

        Assert.Equal("TRACK-1", first.State?.TrackingCode);
        Assert.Equal("TRACK-1", second.State?.TrackingCode);
        Assert.Equal(1, handler.Requests.Count(x => x.RequestUri?.PathAndQuery == "/core/token"));
        Assert.Equal(2, handler.Requests.Count(x => x.RequestUri?.PathAndQuery == "/core/v1/orders/getOrderState"));
    }

    [Fact]
    public async Task GetOrderState_DeserializesNumericStatusAsString()
    {
        var handler = new RecordingHandler(request =>
        {
            if (request.RequestUri?.PathAndQuery == "/core/token")
            {
                return Json(HttpStatusCode.OK, new
                {
                    token = "state-token",
                    expirationMinutes = "30"
                });
            }

            return Json(HttpStatusCode.OK, new
            {
                status = 0,
                message = "ok",
                state = new
                {
                    trackingCode = "TRACK-2",
                    state = "DELIVERED",
                    statePersian = "تحویل شده"
                }
            });
        });

        var client = CreateClient(handler);

        var response = await client.GetOrderStateAsync("TRACK-2");

        Assert.True(response.IsSuccess);
        Assert.Equal("0", response.Status);
        Assert.Equal("DELIVERED", response.State?.State);
    }

    [Fact]
    public async Task InsertGoodType_WhenFulfillmentReturnsHttpError_ThrowsWithStatusAndBody()
    {
        var handler = new RecordingHandler(request =>
        {
            if (request.RequestUri?.PathAndQuery == "/core/token")
            {
                return Json(HttpStatusCode.OK, new
                {
                    token = "product-token",
                    expirationMinutes = 30
                });
            }

            return new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("{\"status\":99,\"message\":\"temporary\"}", Encoding.UTF8, "application/json")
            };
        });

        var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.InsertGoodTypeAsync(new InsertGoodTypeRequestDto
            {
                GoodType = new GoodTypeInsertDto
                {
                    Name = "محصول تست",
                    ProductCode = "SKU-FUL-1",
                    Weight = "1000",
                    Length = "10",
                    Width = "10",
                    Height = "10",
                    ProductUrl = "",
                    GoodCategoryId = "18"
                }
            }));

        Assert.Contains("Fulfillment HTTP error 500", ex.Message);
        Assert.Contains("temporary", ex.Message);
    }

    [Fact]
    public async Task GetToken_WhenTokenMissing_ThrowsFulfillmentException()
    {
        var handler = new RecordingHandler(_ => Json(HttpStatusCode.OK, new
        {
            status = 0,
            expirationMinutes = 30
        }));

        var client = CreateClient(handler);

        var ex = await Assert.ThrowsAsync<FulfillmentException>(() => client.GetTokenAsync());

        Assert.Contains("did not include a token", ex.Message);
    }

    private static FulfillmentHttpClient CreateClient(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://fulfillment.test")
        };

        return new FulfillmentHttpClient(
            http,
            Options.Create(new FulfillmentOptions
            {
                BaseUrl = "https://fulfillment.test",
                Username = "icscore",
                Password = "secret"
            }));
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(responder(request));
        }
    }
}
