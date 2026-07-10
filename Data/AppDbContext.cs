using Microsoft.EntityFrameworkCore;
using CampaignService.Models;

namespace CampaignService.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Event> Events { get; set; }

    public DbSet<Campaign> Campaigns { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Campaign>(entity =>
        {
            entity.HasIndex(c => c.EventId).IsUnique();
            entity.Property(c => c.CampaignPost).HasMaxLength(4000).IsRequired();
            entity.Property(c => c.Hashtags).HasMaxLength(500);
            entity.Property(c => c.CTA).HasMaxLength(500);
            entity.Property(c => c.ImagePrompt).HasMaxLength(4000);
            entity.Property(c => c.ImageUrl).HasMaxLength(1000);
            entity.Property(c => c.Status).HasMaxLength(50);
        });

        modelBuilder.Entity<Event>(entity =>
        {
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.Location).HasMaxLength(300);
            entity.Property(e => e.EventType).HasMaxLength(100);
            entity.Property(e => e.GoogleEventId).HasMaxLength(150);
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.Property(e => e.DesignerImageUrl).HasMaxLength(1000).IsRequired(false);
            entity.Property(e => e.DesignerUploadedBy).IsRequired(false);
        });
    }
}