using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UserApi.Core.DTOs.Fulfillment.Requests;
using UserApi.Core.DTOs.Fulfillment.Responses;
using UserApi.Core.Exceptions;
using UserApi.Core.Services.Fulfillment;
using UserApi.Configurations.Options;
using UserApi.Helper;

namespace UserApi.Services.Fulfillment
{
    public class FulfillmentHttpClient : IFulfillmentClient
    {

        private readonly HttpClient _http;
        private readonly FulfillmentOptions _options;
        private readonly JsonSerializerOptions _jsonOptions = CreateJsonOptions();
        private string? _cachedToken;
        private DateTime _tokenExpiresAtUtc;

        public FulfillmentHttpClient(HttpClient http, IOptions<FulfillmentOptions> options)
        {
            _http = http;
            _options = options.Value;
        }

        public async Task<TokenResponseDto> GetTokenAsync(CancellationToken ct = default)
        {
            var request = new TokenRequestDto
            {
                Username = _options.Username,
                Password = _options.Password
            };

            var result = await PostAsync<TokenRequestDto, TokenResponseDto>("/core/token", request, null, ct);

            if (string.IsNullOrWhiteSpace(result.Token))
                throw new FulfillmentException("Fulfillment token response did not include a token.");

            _cachedToken = result.Token;

            var minutes = 30;
            if (int.TryParse(result.ExpirationMinutes, out var parsed) && parsed > 0)
                minutes = parsed;

            _tokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(Math.Max(1, minutes - 2));
            return result;
        }

        public async Task<InsertGoodTypeResponseDto> InsertGoodTypeAsync(InsertGoodTypeRequestDto request, CancellationToken ct = default)
            => await PostAsync<InsertGoodTypeRequestDto, InsertGoodTypeResponseDto>("/core/v1/goodTypes/insertMyGoodType", request, await GetValidTokenAsync(ct), ct);

        public async Task<GetOrderStateResponseDto> GetOrderStateAsync(string trackingCode, CancellationToken ct = default)
            => await PostAsync<GetOrderStateRequestDto, GetOrderStateResponseDto>(
                "/core/v1/orders/getOrderState",
                new GetOrderStateRequestDto { TrackingCode = trackingCode },
                await GetValidTokenAsync(ct),
                ct);
        private async Task<string> GetValidTokenAsync(CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(_cachedToken) && DateTime.UtcNow < _tokenExpiresAtUtc)
                return _cachedToken;

            var token = await GetTokenAsync(ct);
            return token.Token!;
        }

        private async Task<TResponse> PostAsync<TRequest, TResponse>(
            string url,
            TRequest request,
            string? token,
            CancellationToken ct)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, url);
            message.Content = new StringContent(JsonSerializer.Serialize(request, _jsonOptions), Encoding.UTF8, "application/json");

            if (!string.IsNullOrWhiteSpace(token))
                message.Headers.Authorization = new AuthenticationHeaderValue(token);

            using var response = await _http.SendAsync(message, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Fulfillment HTTP error {(int)response.StatusCode}: {body}");

            var result = JsonSerializer.Deserialize<TResponse>(body, _jsonOptions);
            if (result is null)
                throw new InvalidOperationException($"Fulfillment empty/invalid response: {body}");

            return result;
        }

        private static JsonSerializerOptions CreateJsonOptions()
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            options.Converters.Add(new FlexibleStringJsonConverter());
            return options;
        }

    }
}
