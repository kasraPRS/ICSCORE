using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models.DTOs.Payments;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/v1/wallet")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class WalletController(ApiDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<WalletSummaryResponseDto>> Get(CancellationToken ct)
    {
        var wallet = await db.Wallets
            .AsNoTracking()
            .Where(candidate => candidate.UserId == GetUserId())
            .Select(candidate => new WalletSummaryResponseDto(
                candidate.Id,
                candidate.Balance,
                "IRR"))
            .SingleOrDefaultAsync(ct);

        return wallet is null
            ? throw new BusinessException(WalletErrors.NotFound)
            : Ok(wallet);
    }

    [HttpGet("ledger")]
    public async Task<ActionResult<WalletLedgerPageResponseDto>> GetLedger(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var userId = GetUserId();

        var query = db.WalletLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId);
        var totalItems = await query.LongCountAsync(ct);
        var items = await query
            .OrderByDescending(entry => entry.WalletLedgerEntryId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(entry => new WalletLedgerEntryResponseDto(
                entry.WalletLedgerEntryId,
                entry.Direction,
                entry.Amount,
                entry.BalanceAfter,
                entry.Currency,
                entry.EntryType,
                entry.ReferenceType,
                entry.ReferenceId,
                entry.CreatedAtUtc))
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return Ok(new WalletLedgerPageResponseDto(
            items,
            page,
            pageSize,
            totalItems,
            totalPages,
            page < totalPages,
            page > 1));
    }

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new BusinessException(AuthErrors.InvalidToken);
}
