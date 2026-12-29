using System.Linq.Expressions;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Application.Services;
using JrpgWatchtower.Core.Entities;
using JrpgWatchtower.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace JrpgWatchtower.Infrastructure.Dashboard;

public sealed class WatchlistService(JrpgWatchtowerDbContext dbContext) : IWatchlistService
{
    private static readonly Expression<Func<WatchlistEntry, WatchlistEntryDto>> Projection = entry => new WatchlistEntryDto(
        entry.Id,
        entry.GameId != null ? WatchlistTargetType.Game : WatchlistTargetType.Franchise,
        entry.Game != null ? entry.Game.Title : entry.Franchise!.Name,
        entry.Game != null ? entry.Game.Description : entry.Franchise!.Description,
        entry.Priority,
        entry.IsActive,
        entry.CreatedAt,
        entry.Aliases.OrderBy(alias => alias.Alias).Select(alias => alias.Alias).ToList(),
        entry.ExcludedTopics.OrderBy(topic => topic.Topic).Select(topic => topic.Topic).ToList());

    public async Task<IReadOnlyList<WatchlistEntryDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.WatchlistEntries
            .AsNoTracking()
            .AsSplitQuery()
            .OrderByDescending(entry => entry.IsActive)
            .ThenByDescending(entry => entry.Priority)
            .ThenBy(entry => entry.Game != null ? entry.Game.Title : entry.Franchise!.Name)
            .ThenBy(entry => entry.Id)
            .Select(Projection)
            .ToListAsync(cancellationToken);

    public async Task<WatchlistEntryDto> CreateAsync(
        CreateWatchlistEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name!.Trim();
        var description = request.Description?.Trim() ?? string.Empty;

        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        var entry = new WatchlistEntry { Priority = request.Priority!.Value };
        if (request.TargetType == WatchlistTargetType.Game)
        {
            var game = await FindOrAddGameAsync(name, description, cancellationToken);
            entry.SetTarget(game.Id, null);
        }
        else
        {
            var franchise = await FindOrAddFranchiseAsync(name, description, cancellationToken);
            entry.SetTarget(null, franchise.Id);
        }

        foreach (var alias in RequestRules.NormalizeTerms(request.Aliases!))
        {
            entry.Aliases.Add(new WatchlistAlias { Alias = alias });
        }

        foreach (var topic in RequestRules.NormalizeTerms(request.ExcludedTopics!))
        {
            entry.ExcludedTopics.Add(new ExcludedTopic { Topic = topic });
        }

        dbContext.WatchlistEntries.Add(entry);
        await SaveAsync(cancellationToken);
        var created = await GetAsync(entry.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return created;
    }

    public async Task<WatchlistEntryDto?> UpdateAsync(
        Guid id,
        UpdateWatchlistEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        var entry = await dbContext.WatchlistEntries
            .Include(item => item.Aliases)
            .Include(item => item.ExcludedTopics)
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        entry.Priority = request.Priority!.Value;
        entry.IsActive = request.IsActive!.Value;
        SyncTerms(
            entry.Aliases,
            RequestRules.NormalizeTerms(request.Aliases!),
            alias => alias.Alias,
            (alias, value) => alias.Alias = value,
            value => new WatchlistAlias { WatchlistEntryId = id, Alias = value });
        SyncTerms(
            entry.ExcludedTopics,
            RequestRules.NormalizeTerms(request.ExcludedTopics!),
            topic => topic.Topic,
            (topic, value) => topic.Topic = value,
            value => new ExcludedTopic { WatchlistEntryId = id, Topic = value });

        await SaveAsync(cancellationToken);
        var updated = await GetAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        var deleted = await dbContext.WatchlistEntries
            .Where(entry => entry.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted > 0;
    }

    private Task<WatchlistEntryDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.WatchlistEntries
            .AsNoTracking()
            .AsSplitQuery()
            .Where(entry => entry.Id == id)
            .OrderBy(entry => entry.Id)
            .Select(Projection)
            .FirstAsync(cancellationToken);

    private async Task<Game> FindOrAddGameAsync(string name, string description, CancellationToken cancellationToken)
    {
        // Game titles are not unique in the schema.
        var games = await dbContext.Games
            .Where(game => game.Title == name)
            .OrderBy(game => game.CreatedAt)
            .ThenBy(game => game.Id)
            .ToListAsync(cancellationToken);
        if (await dbContext.WatchlistEntries.AnyAsync(
                entry => entry.Game != null && entry.Game.Title == name,
                cancellationToken))
        {
            throw AlreadyWatched(name);
        }

        var existing = games.FirstOrDefault();
        if (existing is null)
        {
            existing = new Game { Title = name, Description = description };
            dbContext.Games.Add(existing);
        }
        else if (existing.Description.Length == 0 && description.Length > 0)
        {
            existing.Description = description;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        return existing;
    }

    private async Task<Franchise> FindOrAddFranchiseAsync(
        string name,
        string description,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.Franchises
            .FirstOrDefaultAsync(franchise => franchise.Name == name, cancellationToken);
        if (existing is null)
        {
            existing = new Franchise { Name = name, Description = description };
            dbContext.Franchises.Add(existing);
            return existing;
        }

        if (await dbContext.WatchlistEntries.AnyAsync(entry => entry.FranchiseId == existing.Id, cancellationToken))
        {
            throw AlreadyWatched(name);
        }

        if (existing.Description.Length == 0 && description.Length > 0)
        {
            existing.Description = description;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        return existing;
    }

    private void SyncTerms<T>(
        ICollection<T> current,
        IReadOnlyList<string> desired,
        Func<T, string> getValue,
        Action<T, string> setValue,
        Func<string, T> create)
        where T : class
    {
        var remaining = desired.ToDictionary(value => value, RequestRules.TermComparer);
        foreach (var item in current.ToArray())
        {
            if (remaining.Remove(getValue(item), out var value))
            {
                setValue(item, value);
            }
            else
            {
                dbContext.Remove(item);
            }
        }

        dbContext.AddRange(remaining.Values.Select(create));
    }

    // No unique index covers watchlist targets, so writes take a lock to keep out duplicates.
    private async Task<IDbContextTransaction> BeginExclusiveAsync(CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = N'JrpgWatchtower.Watchlist',
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 15000;
                IF @result < 0 THROW 50000, 'The watchlist lock could not be acquired.', 1;
                """,
                cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("The change conflicts with existing watchlist data.", exception);
        }
    }

    private static ConflictException AlreadyWatched(string name) =>
        new($"'{name}' is already on the watchlist.");
}
