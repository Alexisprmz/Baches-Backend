using Baches.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Baches.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Citizen> Citizens => Set<Citizen>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportNote> ReportNotes => Set<ReportNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.PasswordHash).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<Citizen>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(30);
            entity.Property(x => x.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<Report>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Address).HasMaxLength(300);
            entity.Property(x => x.PhotoUrl).HasMaxLength(500);
            entity.Property(x => x.Location)
                .HasColumnType("geometry (point)")
                .IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Urgency).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Jurisdiction).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(x => x.Jurisdiction);
            entity.HasIndex(x => x.Status);

            entity.HasOne(x => x.UpdatedByAdmin)
                .WithMany()
                .HasForeignKey(x => x.UpdatedByAdminId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.ReportedByCitizen)
                .WithMany(c => c.Reports)
                .HasForeignKey(x => x.ReportedByCitizenId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(x => x.ReportedByCitizenId);
        });

        modelBuilder.Entity<ReportNote>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Text).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.StatusAtTime).HasConversion<string>().HasMaxLength(20);

            entity.HasOne(x => x.Report)
                .WithMany(r => r.Notes)
                .HasForeignKey(x => x.ReportId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Admin)
                .WithMany(u => u.Notes)
                .HasForeignKey(x => x.AdminId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
