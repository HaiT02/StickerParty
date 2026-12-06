using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;

namespace StickerParty.Infrastructure.Persistence;

public sealed class GameArchive(StickerPartyDbContext db) : IGameArchive
{
    public async Task SaveGuestAsync(Guid userId, string nickname, string avatar, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        db.Users.Add(new UserEntity { Id = userId, Nickname = nickname, Avatar = avatar, CreatedAt = createdAt.UtcDateTime });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> EnsureUserAsync(Guid userId, string nickname, string avatar, bool isAccount, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(u => u.Id == userId, cancellationToken))
        {
            return true;
        }

        if (isAccount)
        {
            return false;
        }

        db.Users.Add(new UserEntity { Id = userId, Nickname = nickname, Avatar = avatar, CreatedAt = now.UtcDateTime });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Two requests made the row at the same time; one of them won.
            db.ChangeTracker.Clear();
            return await db.Users.AnyAsync(u => u.Id == userId, cancellationToken);
        }
    }

    public async Task<bool> UpdateGuestAsync(Guid userId, string nickname, string avatar, CancellationToken cancellationToken)
    {
        var user = await db.Users.FindAsync([userId], cancellationToken);
        if (user is null)
        {
            return false;
        }

        user.Nickname = nickname;
        user.Avatar = avatar;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SaveRoomAsync(Guid roomId, string code, Guid hostUserId, RoomSettings settings, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        db.GameRooms.Add(new GameRoomEntity
        {
            Id = roomId,
            Code = code,
            HostUserId = hostUserId,
            SettingsJson = JsonSerializer.Serialize(settings, JsonDefaults.Options),
            CreatedAt = createdAt.UtcDateTime,
            Players = [new RoomPlayerEntity { Id = Guid.NewGuid(), UserId = hostUserId, JoinedAt = createdAt.UtcDateTime, IsHost = true }],
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveRoomPlayerAsync(Guid roomId, Guid userId, bool isHost, DateTimeOffset joinedAt, CancellationToken cancellationToken)
    {
        var exists = await db.RoomPlayers.AnyAsync(p => p.RoomId == roomId && p.UserId == userId, cancellationToken);
        if (exists)
        {
            return;
        }

        db.RoomPlayers.Add(new RoomPlayerEntity { Id = Guid.NewGuid(), RoomId = roomId, UserId = userId, JoinedAt = joinedAt.UtcDateTime, IsHost = isHost });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateRoomSettingsAsync(Guid roomId, RoomSettings settings, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(settings, JsonDefaults.Options);
        await db.GameRooms
            .Where(r => r.Id == roomId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.SettingsJson, json), cancellationToken);
    }

    public async Task SaveCompletedMatchAsync(CompletedMatch match, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(match);

        var votesBySubmission = match.Votes.ToLookup(v => v.SubmissionId);

        db.Matches.Add(new MatchEntity
        {
            Id = match.MatchId,
            RoomId = match.RoomId,
            Mode = match.Mode.ToString(),
            RoundCount = match.RoundCount,
            StartedAt = match.StartedAt.UtcDateTime,
            EndedAt = match.EndedAt.UtcDateTime,
            Rounds = match.Rounds
                .Select(r => new MatchRoundEntity { Id = Guid.NewGuid(), RoundNumber = r.RoundNumber, Prompt = r.Prompt })
                .ToList(),
            Participants = match.Standings
                .Select(s => new MatchParticipantEntity
                {
                    Id = Guid.NewGuid(),
                    UserId = s.PlayerId,
                    Nickname = s.Nickname,
                    FinalScore = s.Score,
                    Placement = s.Placement,
                })
                .ToList(),
            Submissions = match.Submissions
                .Select(s => new SubmissionEntity
                {
                    Id = s.Id,
                    RoundNumber = s.RoundNumber,
                    UserId = s.UserId,
                    CompositionJson = JsonSerializer.Serialize(s.Composition, JsonDefaults.Options),
                    SubmittedAt = s.SubmittedAt.UtcDateTime,
                    Votes = votesBySubmission[s.Id]
                        .Select(v => new VoteEntity { Id = Guid.NewGuid(), VoterUserId = v.VoterId, CreatedAt = v.CreatedAt.UtcDateTime })
                        .ToList(),
                })
                .ToList(),
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MatchSummary>> GetRecentMatchesAsync(Guid roomId, int take, CancellationToken cancellationToken)
    {
        var matches = await db.Matches
            .AsNoTracking()
            .Where(m => m.RoomId == roomId)
            .OrderByDescending(m => m.EndedAt)
            .Take(take)
            .Select(m => new
            {
                m.Id,
                m.Mode,
                m.RoundCount,
                m.EndedAt,
                Participants = m.Participants.OrderBy(p => p.Placement).ThenBy(p => p.Nickname).ToList(),
            })
            .ToListAsync(cancellationToken);

        return matches
            .Select(m => new MatchSummary(
                m.Id,
                Enum.Parse<GameMode>(m.Mode),
                m.RoundCount,
                new DateTimeOffset(DateTime.SpecifyKind(m.EndedAt, DateTimeKind.Utc)),
                m.Participants.Select(p => new Standing(p.UserId, p.Nickname, p.FinalScore, p.Placement)).ToList()))
            .ToList();
    }
}
