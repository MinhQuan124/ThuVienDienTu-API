
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Transactions;

namespace ThuVienDienTuApi.Services;

public class WalletService
{
    private readonly AppDbContext _context;

    public WalletService(AppDbContext context)
    {
        _context = context;
    }

    /*
    =========================================
    ADD TRANSACTION
    =========================================
    */
    public async Task AddTransaction(
        string userId,
        int amount,
        string type,
        string description,
        string? referenceId = null,
        string? referenceType = null)
    {
        /*
        =========================================
        VALIDATE
        =========================================
        */
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new Exception("UserId không hợp lệ");
        }

        if (string.IsNullOrWhiteSpace(type))
        {
            throw new Exception("Transaction type không hợp lệ");
        }

        /*
        =========================================
        CHECK EXISTING TRANSACTION
        =========================================
        */
        var hasTransaction =
            _context.Database.CurrentTransaction != null;

        /*
        =========================================
        USE EXISTING TRANSACTION
        =========================================
        */
        if (hasTransaction)
        {
            await ExecuteInternal(
                userId,
                amount,
                type,
                description,
                referenceId,
                referenceType);

            return;
        }

        /*
        =========================================
        CREATE NEW TRANSACTION
        =========================================
        */
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            await ExecuteInternal(
                userId,
                amount,
                type,
                description,
                referenceId,
                referenceType);

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /*
    =========================================
    GET BALANCE
    =========================================
    */
    public async Task<int> GetBalance(string userId)
    {
        var wallet =
            await _context.UserWallets
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.UserId == userId);

        return wallet?.Balance ?? 0;
    }

    /*
    =========================================
    INTERNAL LOGIC
    =========================================
    */
    private async Task ExecuteInternal(
        string userId,
        int amount,
        string type,
        string description,
        string? referenceId,
        string? referenceType)
    {
        /*
        =========================================
        GET WALLET
        =========================================
        */
        var wallet =
            await _context.UserWallets
            .FirstOrDefaultAsync(x =>
                x.UserId == userId);

        /*
        =========================================
        CREATE WALLET
        =========================================
        */
        if (wallet == null)
        {
            wallet = new UserWallet
            {
                UserId = userId,
                Balance = 0,
                UpdatedAt = DateTime.UtcNow
            };

            _context.UserWallets.Add(wallet);
        }

        /*
        =========================================
        NORMALIZE REFERENCE
        =========================================
        */
        referenceId =
            string.IsNullOrWhiteSpace(referenceId)
                ? null
                : referenceId.Trim();

        referenceType =
            string.IsNullOrWhiteSpace(referenceType)
                ? null
                : referenceType.Trim();

        /*
        =========================================
        ANTI DUPLICATE
        =========================================
        */
        if (referenceId != null)
        {
            var exists =
                await _context.WalletTransactions
                .AnyAsync(x =>
                    x.ReferenceId == referenceId &&
                    x.ReferenceType == referenceType &&
                    x.Type == type);

            if (exists)
            {
                return;
            }
        }

        /*
        =========================================
        CHECK BALANCE
        =========================================
        */
        if (wallet.Balance + amount < 0)
        {
            throw new Exception("Không đủ xu");
        }

        /*
        =========================================
        UPDATE BALANCE
        =========================================
        */
        wallet.Balance += amount;

        wallet.UpdatedAt = DateTime.UtcNow;

        /*
        =========================================
        CREATE TRANSACTION
        =========================================
        */
        var transaction =
            new WalletTransaction
            {
                UserId = userId,
                Amount = amount,
                BalanceAfter = wallet.Balance,
                Type = type,
                Description = description,
                ReferenceId = referenceId,
                ReferenceType = referenceType,
                CreatedAt = DateTime.UtcNow
            };

        _context.WalletTransactions.Add(transaction);

        /*
        =========================================
        SAVE
        =========================================
        */
        await _context.SaveChangesAsync();
    }
}
