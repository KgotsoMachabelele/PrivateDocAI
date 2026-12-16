using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using PrivateDocAI.Domain;

namespace PrivateDocAI.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<MessageSource> MessageSources => Set<MessageSource>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.Role).HasMaxLength(32);
        });

        b.Entity<Workspace>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Owner).WithMany(u => u.Workspaces)
             .HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Document>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(128);
            e.Property(x => x.StoragePath).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.WorkspaceId, x.Status });
            e.HasOne(x => x.Workspace).WithMany(w => w.Documents)
             .HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        });

        // float[] <-> varbinary(max). Works on SQL Server Express 2019/2022.
        var vectorComparer = new ValueComparer<float[]>(
            (a, c) => a!.SequenceEqual(c!),
            v => v.Aggregate(0, (h, f) => HashCode.Combine(h, f.GetHashCode())),
            v => v.ToArray());

        b.Entity<DocumentChunk>(e =>
        {
            e.HasIndex(x => new { x.DocumentId, x.ChunkIndex }).IsUnique();
            e.Property(x => x.Embedding)
             .HasConversion(
                 v => FloatsToBytes(v),
                 v => BytesToFloats(v))
             .HasColumnType("varbinary(max)")
             .Metadata.SetValueComparer(vectorComparer);
            e.HasOne(x => x.Document).WithMany(d => d.Chunks)
             .HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ChatSession>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasOne(x => x.User).WithMany(u => u.ChatSessions)
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Workspace).WithMany(w => w.ChatSessions)
             .HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ChatMessage>(e =>
        {
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.SessionId, x.CreatedAt });
            e.HasOne(x => x.Session).WithMany(s => s.Messages)
             .HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MessageSource>(e =>
        {
            e.HasKey(x => new { x.MessageId, x.ChunkId });
            e.HasOne(x => x.Message).WithMany(m => m.Sources)
             .HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Chunk).WithMany()
             .HasForeignKey(x => x.ChunkId).OnDelete(DeleteBehavior.NoAction);
        });
    }

    private static byte[] FloatsToBytes(float[] v)
    {
        var bytes = new byte[v.Length * sizeof(float)];
        Buffer.BlockCopy(v, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    private static float[] BytesToFloats(byte[] b)
    {
        var floats = new float[b.Length / sizeof(float)];
        Buffer.BlockCopy(b, 0, floats, 0, b.Length);
        return floats;
    }
}
