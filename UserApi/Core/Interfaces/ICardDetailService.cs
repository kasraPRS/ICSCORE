using UserApi.Core.Models.DTOs;

namespace UserApi.Core.Interfaces;

public interface ICardDetailService
{
    Task<CardResponseDto> AddCardAsync(
        string userId,
        UpsertCardRequestDto request,
        CancellationToken ct = default);

    Task<IReadOnlyList<CardResponseDto>> GetUserCardsAsync(
        string userId,
        CancellationToken ct = default);

    Task DeleteCardAsync(
        string userId,
        int cardId,
        CancellationToken ct = default);

    Task<CardResponseDto> UpdateCardAsync(
        string userId,
        int cardId,
        UpsertCardRequestDto request,
        CancellationToken ct = default);
}
