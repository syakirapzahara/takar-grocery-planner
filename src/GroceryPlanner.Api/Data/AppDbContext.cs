using GroceryPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GroceryPlanner.Api.Data;

/// <summary>EF Core context. Maps the entities to SQL Server tables.</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<IngredientEntity> Ingredients => Set<IngredientEntity>();
    public DbSet<OfferEntity> Offers => Set<OfferEntity>();
    public DbSet<PlanEntity> Plans => Set<PlanEntity>();
    public DbSet<ConsumptionLogEntity> ConsumptionLogs => Set<ConsumptionLogEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<OfferEntity>()
            .HasOne(o => o.Ingredient)
            .WithMany(i => i.Offers)
            .HasForeignKey(o => o.IngredientId);

        b.Entity<ConsumptionLogEntity>()
            .HasOne(c => c.Plan)
            .WithMany(p => p.Logs)
            .HasForeignKey(c => c.PlanId);

        // Seed the starter dataset into the database on migration.
        b.Entity<IngredientEntity>().HasData(
            new IngredientEntity { Id = "rice",    Name = "Rice",       Unit = "g",     GramsPerUnit = 1000, Role = IngredientRole.Staple,    ContainsBeef = false },
            new IngredientEntity { Id = "egg",     Name = "Eggs",       Unit = "piece", GramsPerUnit = 60,   Role = IngredientRole.Protein,   ContainsBeef = false },
            new IngredientEntity { Id = "chicken", Name = "Chicken",    Unit = "g",     GramsPerUnit = 1000, Role = IngredientRole.Protein,   ContainsBeef = false },
            new IngredientEntity { Id = "beef",    Name = "Beef",       Unit = "g",     GramsPerUnit = 1000, Role = IngredientRole.Protein,   ContainsBeef = true },
            new IngredientEntity { Id = "tempeh",  Name = "Tempeh",     Unit = "block", GramsPerUnit = 200,  Role = IngredientRole.Protein,   ContainsBeef = false },
            new IngredientEntity { Id = "tofu",    Name = "Tofu",       Unit = "piece", GramsPerUnit = 40,   Role = IngredientRole.Protein,   ContainsBeef = false },
            new IngredientEntity { Id = "veg",     Name = "Vegetables", Unit = "g",     GramsPerUnit = 1000, Role = IngredientRole.Vegetable, ContainsBeef = false }
        );

        var seededAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        b.Entity<OfferEntity>().HasData(
            new OfferEntity { Id = "o-rice-a", IngredientId = "rice",    StoreName = "Store A", ProductName = "Rice 1 kg",        PackageUnits = 1000, PriceRupiah = 16000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-rice-b", IngredientId = "rice",    StoreName = "Store B", ProductName = "Rice 5 kg",        PackageUnits = 5000, PriceRupiah = 72000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-egg-a",  IngredientId = "egg",     StoreName = "Store B", ProductName = "Eggs 10 pcs",      PackageUnits = 10,   PriceRupiah = 27000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-egg-b",  IngredientId = "egg",     StoreName = "Store A", ProductName = "Eggs 30 pcs tray", PackageUnits = 30,   PriceRupiah = 75000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-chk-a",  IngredientId = "chicken", StoreName = "Store A", ProductName = "Chicken 500 g",    PackageUnits = 500,  PriceRupiah = 25000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-chk-b",  IngredientId = "chicken", StoreName = "Store C", ProductName = "Chicken 1 kg",     PackageUnits = 1000, PriceRupiah = 46000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-beef-a", IngredientId = "beef",    StoreName = "Store C", ProductName = "Beef 500 g",       PackageUnits = 500,  PriceRupiah = 70000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-tmp-a",  IngredientId = "tempeh",  StoreName = "Store C", ProductName = "Tempeh 3 blocks",  PackageUnits = 3,    PriceRupiah = 15000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-tofu-a", IngredientId = "tofu",    StoreName = "Store C", ProductName = "Tofu 10 pcs",      PackageUnits = 10,   PriceRupiah = 10000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-veg-a",  IngredientId = "veg",     StoreName = "Store B", ProductName = "Mixed veg 1 kg",   PackageUnits = 1000, PriceRupiah = 20000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt },
            new OfferEntity { Id = "o-veg-b",  IngredientId = "veg",     StoreName = "Store A", ProductName = "Mixed veg 500 g",  PackageUnits = 500,  PriceRupiah = 12000, PriceKind = PriceKind.MarketBenchmark, ObservedAtUtc = seededAt }
        );
    }
}
