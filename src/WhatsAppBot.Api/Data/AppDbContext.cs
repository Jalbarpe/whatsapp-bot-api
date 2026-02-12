using Microsoft.EntityFrameworkCore;
using WhatsAppBot.Api.Models;

namespace WhatsAppBot.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Client> Clients => Set<Client>();
    public DbSet<MessageLog> MessageLogs => Set<MessageLog>();
    public DbSet<ConstructionProject> ConstructionProjects => Set<ConstructionProject>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Client
        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.WhatsAppPhoneNumber).IsUnique();
            entity.Property(e => e.WhatsAppPhoneNumber).HasMaxLength(20).IsRequired();
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.DocumentType).HasMaxLength(20);
            entity.Property(e => e.DocumentNumber).HasMaxLength(50);
            entity.Property(e => e.Email).HasMaxLength(200);
            entity.Property(e => e.City).HasMaxLength(100);
            entity.Property(e => e.ProjectOfInterest).HasMaxLength(200);
            entity.Property(e => e.Budget).HasMaxLength(100);
        });

        // MessageLog
        modelBuilder.Entity<MessageLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Client)
                  .WithMany()
                  .HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Direction).HasMaxLength(10);
            entity.Property(e => e.MessageBody).HasMaxLength(4096);
        });

        // ConstructionProject
        modelBuilder.Entity<ConstructionProject>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Location).HasMaxLength(200);
            entity.Property(e => e.Description).HasMaxLength(500);
        });

        // Seed some sample construction projects
        modelBuilder.Entity<ConstructionProject>().HasData(
            new ConstructionProject { Id = 1, Name = "Torres del Parque Residencial", Location = "Bogotá", Description = "Apartamentos desde 55m² en zona norte", IsActive = true },
            new ConstructionProject { Id = 2, Name = "Mirador de la Sierra", Location = "Chía", Description = "Casas campestres con acabados de lujo", IsActive = true },
            new ConstructionProject { Id = 3, Name = "Edificio Empresarial Centro", Location = "Medellín", Description = "Oficinas corporativas AAA", IsActive = true },
            new ConstructionProject { Id = 4, Name = "Conjunto Residencial Los Robles", Location = "Cali", Description = "Vivienda VIS desde 42m²", IsActive = true }
        );
    }
}
