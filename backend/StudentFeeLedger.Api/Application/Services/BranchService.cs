using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Api.Validators;

namespace StudentFeeLedger.Api.Application.Services;

public sealed class BranchService : IBranchService
{
    private const int MaxBranchCodes = 100;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<BranchService> _logger;

    public BranchService(AppDbContext dbContext, ILogger<BranchService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<BranchResponse> CreateAsync(
        CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        var (trimmedName, explicitCode) = SetupValidators.ValidateCreateBranch(request);

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var isRelational = _dbContext.Database.IsRelational();
            await using var transaction = isRelational
                ? await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                : null;

            try
            {
                var normalizedName = trimmedName.ToLower();
                var duplicateNameExists = await _dbContext.Branches
                    .AsNoTracking()
                    .AnyAsync(b => b.Name.ToLower() == normalizedName, cancellationToken);

                if (duplicateNameExists)
                {
                    throw new ConflictAppException(
                        "DUPLICATE_BRANCH",
                        $"Branch '{trimmedName}' already exists.");
                }

                string assignedCode;
                if (explicitCode is not null)
                {
                    var duplicateCodeExists = await _dbContext.Branches
                        .AsNoTracking()
                        .AnyAsync(b => b.Code == explicitCode, cancellationToken);

                    if (duplicateCodeExists)
                    {
                        throw new ConflictAppException(
                            "DUPLICATE_BRANCH",
                            $"Branch code '{explicitCode}' already exists.");
                    }

                    assignedCode = explicitCode;
                }
                else
                {
                    assignedCode = await AllocateNextBranchCodeAsync(cancellationToken);
                }

                var now = DateTimeOffset.UtcNow;
                var branch = new Branch
                {
                    Code = assignedCode,
                    Name = trimmedName,
                    CreatedAt = now,
                    ReceiptCounter = new BranchReceiptCounter
                    {
                        LastNumber = 0
                    }
                };

                _dbContext.Branches.Add(branch);
                await _dbContext.SaveChangesAsync(cancellationToken);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                _logger.LogInformation(
                    "Created branch {BranchId} with code {BranchCode} and initialized receipt counter to 0.",
                    branch.Id,
                    branch.Code);

                return new BranchResponse(branch.Id, branch.Code, branch.Name, branch.CreatedAt);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.SerializationFailure && attempt < maxAttempts)
            {
                _dbContext.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Serialization conflict while creating branch (attempt {Attempt}/{MaxAttempts}); retrying.",
                    attempt,
                    maxAttempts);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx)
            {
                _dbContext.ChangeTracker.Clear();

                if (pgEx.SqlState == PostgresErrorCodes.SerializationFailure && attempt < maxAttempts)
                {
                    _logger.LogWarning(
                        "Serialization conflict on SaveChanges while creating branch (attempt {Attempt}/{MaxAttempts}); retrying.",
                        attempt,
                        maxAttempts);
                    continue;
                }

                if (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
                {
                    throw new ConflictAppException(
                        "DUPLICATE_BRANCH",
                        "A branch with the same code or name already exists.");
                }

                throw;
            }
        }

        throw new ConflictAppException(
            "CONFLICT",
            "Could not create branch due to concurrent updates. Please retry.");
    }

    public async Task<IReadOnlyList<BranchResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.Branches
            .AsNoTracking()
            .OrderBy(b => b.Code)
            .Select(b => new BranchResponse(b.Id, b.Code, b.Name, b.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    private async Task<string> AllocateNextBranchCodeAsync(CancellationToken cancellationToken)
    {
        var existingCodes = await _dbContext.Branches
            .AsNoTracking()
            .Select(b => b.Code)
            .ToListAsync(cancellationToken);

        var usedSet = existingCodes.ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < MaxBranchCodes; i++)
        {
            var candidate = i.ToString("D2");
            if (!usedSet.Contains(candidate))
            {
                return candidate;
            }
        }

        throw new UnprocessableAppException(
            "BRANCH_CODE_CAPACITY_EXHAUSTED",
            "Maximum capacity of 100 branch codes (00 to 99) has been reached.");
    }
}
