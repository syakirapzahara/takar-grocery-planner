using System.ComponentModel.DataAnnotations;

namespace GroceryPlanner.Api.Models;

/// <summary>
/// EF Core entities = the SQL Server tables.
/// Kept apart from the domain records in Domain.cs on purpose:
/// records are the engine's language, entities are the database's.
/// </summary>

public class IngredientEntity
{
    [Key, MaxLength(40)]
    public string Id { get; set; } = "";
    [MaxLength(80)]
    public string Name { get; set; } = "";
    [MaxLength(16)]
    public string Unit { get; set; } = "";
    public double GramsPerUnit { get; set; }
    public IngredientRole Role { get; set; }
    public bool ContainsBeef { get; set; }

    public List<OfferEntity> Offers { get; set; } = new();
}

public class OfferEntity
{
    [Key, MaxLength(40)]
    public string Id { get; set; } = "";
    [MaxLength(40)]
    public string IngredientId { get; set; } = "";
    public IngredientEntity? Ingredient { get; set; }
    [MaxLength(80)]
    public string StoreName { get; set; } = "";
    [MaxLength(120)]
    public string ProductName { get; set; } = "";
    public double PackageUnits { get; set; }
    public int PriceRupiah { get; set; }

    /// <summary>live offer / recent observation / market benchmark.</summary>
    public PriceKind PriceKind { get; set; } = PriceKind.MarketBenchmark;
    public DateTime ObservedAtUtc { get; set; } = DateTime.UtcNow;
}

public enum PriceKind
{
    LiveOffer,
    RecentObservation,
    MarketBenchmark
}

/// <summary>One saved planning cycle for a user, with its result stored as JSON.</summary>
public class PlanEntity
{
    [Key]
    public int Id { get; set; }
    [MaxLength(80)]
    public string UserKey { get; set; } = "anonymous";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public int BudgetRupiah { get; set; }
    public int Days { get; set; }
    public int MealsPerDay { get; set; }
    public PortionSize Portion { get; set; }
    public bool NoBeef { get; set; }

    /// <summary>The full PlanResult serialized, so the UI can reload a past plan.</summary>
    public string ResultJson { get; set; } = "{}";

    public List<ConsumptionLogEntity> Logs { get; set; } = new();
}

/// <summary>
/// Release 3: what actually happened to an ingredient in a plan.
/// Simple states, not gram-by-gram weighing.
/// </summary>
public class ConsumptionLogEntity
{
    [Key]
    public int Id { get; set; }
    public int PlanId { get; set; }
    public PlanEntity? Plan { get; set; }
    [MaxLength(40)]
    public string IngredientId { get; set; } = "";
    public ConsumptionState State { get; set; }
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;
}

public enum ConsumptionState
{
    UsedSome,
    UsedAll,
    RanOutEarly,
    StillHaveSome,
    BoughtMore
}
