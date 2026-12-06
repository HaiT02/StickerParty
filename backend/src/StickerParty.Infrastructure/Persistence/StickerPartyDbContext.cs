using Microsoft.EntityFrameworkCore;
using StickerParty.Domain.Players;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Stickers;

namespace StickerParty.Infrastructure.Persistence;

public sealed class StickerPartyDbContext(DbContextOptions<StickerPartyDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();

    public DbSet<GameRoomEntity> GameRooms => Set<GameRoomEntity>();

    public DbSet<RoomPlayerEntity> RoomPlayers => Set<RoomPlayerEntity>();

    public DbSet<MatchEntity> Matches => Set<MatchEntity>();

    public DbSet<MatchRoundEntity> MatchRounds => Set<MatchRoundEntity>();

    public DbSet<MatchParticipantEntity> MatchParticipants => Set<MatchParticipantEntity>();

    public DbSet<SubmissionEntity> Submissions => Set<SubmissionEntity>();

    public DbSet<VoteEntity> Votes => Set<VoteEntity>();

    public DbSet<StickerAssetEntity> StickerAssets => Set<StickerAssetEntity>();

    public DbSet<UploadedImageEntity> UploadedImages => Set<UploadedImageEntity>();

    public DbSet<SavedStickerEntity> SavedStickers => Set<SavedStickerEntity>();

    public DbSet<ChallengeEntryEntity> ChallengeEntries => Set<ChallengeEntryEntity>();

    public DbSet<ChallengeLikeEntity> ChallengeLikes => Set<ChallengeLikeEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(user =>
        {
            user.ToTable("Users");
            user.Property(u => u.Nickname).HasMaxLength(Nickname.MaxLength).IsRequired();
            user.Property(u => u.Avatar).HasMaxLength(Avatar.MaxLength).IsRequired().HasDefaultValue("cat");
            user.Property(u => u.Username).HasMaxLength(Username.MaxLength);
            user.Property(u => u.NormalizedUsername).HasMaxLength(Username.MaxLength);
            user.Property(u => u.PasswordHash).HasMaxLength(256);
            user.HasIndex(u => u.NormalizedUsername).IsUnique();
        });

        modelBuilder.Entity<UploadedImageEntity>(image =>
        {
            image.ToTable("UploadedImages");
            image.Property(i => i.ContentType).HasMaxLength(32).IsRequired();
            image.Property(i => i.Data).IsRequired();
            image.Property(i => i.Sha256).HasMaxLength(64).IsRequired();
            image.HasIndex(i => new { i.OwnerUserId, i.Sha256 }).IsUnique();
            image.HasOne<UserEntity>().WithMany().HasForeignKey(i => i.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SavedStickerEntity>(sticker =>
        {
            sticker.ToTable("SavedStickers");
            sticker.Property(s => s.Name).HasMaxLength(CustomImage.MaxNameLength).IsRequired();
            sticker.HasIndex(s => new { s.UserId, s.CreatedAt });
            sticker.HasOne<UserEntity>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            // Restrict: a picture used in a saved sticker is not deleted underneath it.
            sticker.HasOne(s => s.Image).WithMany().HasForeignKey(s => s.ImageId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GameRoomEntity>(room =>
        {
            room.ToTable("GameRooms");
            room.Property(r => r.Code).HasMaxLength(RoomCode.Length).IsRequired();
            room.HasIndex(r => r.Code); // codes are reused once a room closes, so not unique
            room.Property(r => r.SettingsJson).IsRequired();
            room.HasOne(r => r.HostUser).WithMany().HasForeignKey(r => r.HostUserId).OnDelete(DeleteBehavior.Restrict);
            room.HasMany(r => r.Players).WithOne().HasForeignKey(p => p.RoomId).OnDelete(DeleteBehavior.Cascade);
            room.HasMany(r => r.Matches).WithOne().HasForeignKey(m => m.RoomId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoomPlayerEntity>(player =>
        {
            player.ToTable("RoomPlayers");
            player.HasIndex(p => new { p.RoomId, p.UserId }).IsUnique();
            player.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MatchEntity>(match =>
        {
            match.ToTable("Matches");
            match.Property(m => m.Mode).HasMaxLength(20).IsRequired();
            match.HasIndex(m => new { m.RoomId, m.EndedAt });
            match.HasMany(m => m.Rounds).WithOne().HasForeignKey(r => r.MatchId).OnDelete(DeleteBehavior.Cascade);
            match.HasMany(m => m.Participants).WithOne().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.Cascade);
            match.HasMany(m => m.Submissions).WithOne().HasForeignKey(s => s.MatchId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MatchRoundEntity>(round =>
        {
            round.ToTable("MatchRounds");
            round.HasIndex(r => new { r.MatchId, r.RoundNumber }).IsUnique();
            round.Property(r => r.Prompt).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<MatchParticipantEntity>(participant =>
        {
            participant.ToTable("MatchParticipants");
            participant.Property(p => p.Nickname).HasMaxLength(Nickname.MaxLength).IsRequired();
            participant.HasIndex(p => new { p.MatchId, p.UserId }).IsUnique();
            participant.HasOne<UserEntity>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SubmissionEntity>(submission =>
        {
            submission.ToTable("Submissions");
            submission.Property(s => s.CompositionJson).IsRequired();
            submission.HasIndex(s => new { s.MatchId, s.RoundNumber });
            submission.HasOne<UserEntity>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            submission.HasMany(s => s.Votes).WithOne().HasForeignKey(v => v.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VoteEntity>(vote =>
        {
            vote.ToTable("Votes");
            // One vote per round is enforced by the game rules; the index stops duplicates per submission.
            vote.HasIndex(v => new { v.SubmissionId, v.VoterUserId }).IsUnique();
            vote.HasOne<UserEntity>().WithMany().HasForeignKey(v => v.VoterUserId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ChallengeEntryEntity>(entry =>
        {
            entry.ToTable("ChallengeEntries");
            entry.Property(e => e.Nickname).HasMaxLength(Nickname.MaxLength).IsRequired();
            entry.Property(e => e.Avatar).HasMaxLength(Avatar.MaxLength).IsRequired();
            entry.Property(e => e.CompositionJson).IsRequired();
            entry.HasIndex(e => new { e.Day, e.UserId }).IsUnique();
            entry.HasOne<UserEntity>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entry.HasMany(e => e.Likes).WithOne().HasForeignKey(l => l.EntryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChallengeLikeEntity>(like =>
        {
            like.ToTable("ChallengeLikes");
            like.HasKey(l => new { l.EntryId, l.UserId });
            like.HasOne<UserEntity>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<StickerAssetEntity>(sticker =>
        {
            sticker.ToTable("StickerAssets");
            sticker.Property(s => s.Id).HasMaxLength(40);
            sticker.Property(s => s.Name).HasMaxLength(60).IsRequired();
            sticker.Property(s => s.Category).HasMaxLength(30).IsRequired();
            sticker.Property(s => s.AssetPath).HasMaxLength(200);
            sticker.Property(s => s.Emoji).HasMaxLength(16);
            sticker.Property(s => s.Keywords).HasMaxLength(200).IsRequired();
            sticker.HasIndex(s => s.Category);
            sticker.HasData(StickerCatalog.BuiltIn.Select(s => new StickerAssetEntity
            {
                Id = s.Id,
                Name = s.Name,
                Category = s.Category,
                AssetPath = s.AssetPath,
                Emoji = s.Emoji,
                Keywords = s.Keywords,
                IsBuiltIn = true,
            }));
        });
    }
}
