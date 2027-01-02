using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using My_Life_Admin.Models;

namespace My_Life_Admin.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected ApplicationDbContext(DbContextOptions options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<AiUsage> AiUsage => Set<AiUsage>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<PriceWatch> PriceWatches => Set<PriceWatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Document>()
            .HasOne(d => d.User)
            .WithMany(u => u.Documents)
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientCascade);

        modelBuilder.Entity<Event>()
            .HasOne(e => e.User)
            .WithMany(u => u.Events)
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.ClientCascade);

        modelBuilder.Entity<Reminder>()
            .HasOne(r => r.User)
            .WithMany(u => u.Reminders)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.ClientCascade);

        modelBuilder.Entity<User>(u =>
        {
            u.Property(x => x.Name).HasMaxLength(200);
            u.Property(x => x.Email).HasMaxLength(256);
            u.Property(x => x.PasswordHash).HasMaxLength(500);
            u.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Document>(d =>
        {
            d.Property(x => x.Title).HasMaxLength(200);
            d.Property(x => x.FileName).HasMaxLength(255);
            d.Property(x => x.Category).HasMaxLength(100);
            d.Property(x => x.Description).HasMaxLength(1000);
            d.Property(x => x.FilePath).HasMaxLength(500);
            d.Property(x => x.ExtractedText).HasMaxLength(4000);
        });

        modelBuilder.Entity<Event>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Category).HasMaxLength(100);
        });

        modelBuilder.Entity<Event>()
            .HasOne(e => e.Document)
            .WithMany(d => d.Events)
            .HasForeignKey(e => e.DocumentId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Reminder>()
            .HasOne(r => r.Event)
            .WithMany(e => e.Reminders)
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Reminder>()
            .HasOne(r => r.Document)
            .WithMany(d => d.Reminders)
            .HasForeignKey(r => r.DocumentId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<UserSettings>()
            .HasOne(s => s.User)
            .WithOne(u => u.Settings)
            .HasForeignKey<UserSettings>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AiUsage>(a =>
        {
            a.HasKey(x => new { x.Day, x.UserId });
            a.Property(x => x.UserId).ValueGeneratedNever();
        });

        modelBuilder.Entity<AppSettings>(s =>
        {
            s.Property(x => x.Id).ValueGeneratedNever();
            s.Property(x => x.Registration).HasMaxLength(10);
        });

        modelBuilder.Entity<Invite>(i =>
        {
            i.Property(x => x.Id).ValueGeneratedNever();
            i.Property(x => x.CodeHash).HasMaxLength(32);
            i.Property(x => x.Note).HasMaxLength(Invite.MaxNoteLength);
            i.HasIndex(x => x.CodeHash).IsUnique();
        });

        modelBuilder.Entity<PriceWatch>(w =>
        {
            w.Property(x => x.Url).HasMaxLength(PriceWatch.MaxUrlLength);
            w.Property(x => x.Title).HasMaxLength(200);
            w.Property(x => x.Currency).HasMaxLength(3);
            w.Property(x => x.Price).HasPrecision(18, 2);
            w.Property(x => x.PreviousPrice).HasPrecision(18, 2);
            w.Property(x => x.NotifiedPrice).HasPrecision(18, 2);
            w.Property(x => x.LastError).HasMaxLength(300);
            w.HasIndex(x => x.NextCheckAt);
            w.HasIndex(x => x.NotifyAt);
            w.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChatMessage>(c =>
        {
            c.Property(x => x.Content).IsRequired().HasMaxLength(4000);
            c.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            c.HasIndex(x => new { x.UserId, x.CreatedAt });
            c.HasIndex(x => x.DocumentId);
            c.HasOne(x => x.User)
                .WithMany(u => u.ChatMessages)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
