namespace GroceryPlanner.Api.Models;

/// <summary>Portion size picked by the user. Scales how much food we estimate.</summary>
public enum PortionSize
{
    Small,
    Medium,
    Large
}

/// <summary>
/// A single ingredient the engine knows about.
/// baseGramsPerMeal = how much of this ingredient one medium meal uses, in grams.
/// It is only used when this ingredient is chosen for a meal.
/// </summary>
public record Ingredient(
    string Id,
    string Name,
    string Unit,          // "g", "piece", "block"
    double GramsPerUnit,  // how many grams one unit weighs (piece/block -> grams)
    IngredientRole Role,  // staple / protein / vegetable / other
    bool ContainsBeef
);

public enum IngredientRole
{
    Staple,     // rice, always present
    Protein,    // egg, chicken, tempeh, tofu
    Vegetable,  // mixed veg
    Other
}

/// <summary>A product a store sells: one package of an ingredient at a price.</summary>
public record Offer(
    string Id,
    string IngredientId,
    string StoreName,
    string ProductName,
    double PackageUnits,   // how many units in the package (e.g. 10 eggs, 1000 g rice)
    int PriceRupiah        // price for the whole package
)
{
    /// <summary>Price per single unit. Used to compare value across package sizes.</summary>
    public double PricePerUnit => PackageUnits <= 0 ? double.MaxValue : (double)PriceRupiah / PackageUnits;
}

/// <summary>The user's stated needs for this planning cycle.</summary>
public record PlanRequest(
    int BudgetRupiah,
    int Days,
    int MealsPerDay,        // meals cooked AT HOME per day (not meals eaten out)
    PortionSize Portion,
    bool NoBeef,
    List<string>? PantryIngredientIds  // ingredients the user already has
);

/// <summary>How much of one ingredient the user needs for the whole period.</summary>
public record IngredientNeed(
    string IngredientId,
    string Name,
    string Unit,
    double RequiredUnits,   // how many units are needed
    double RequiredGrams
);

/// <summary>One line in the shopping basket: buy this product, this many times.</summary>
public record BasketLine(
    string IngredientId,
    string IngredientName,
    string StoreName,
    string ProductName,
    int PackagesToBuy,
    int LineTotalRupiah,
    double UnitsBought,
    double UnitsNeeded
);

/// <summary>One cooked meal in the plan.</summary>
public record PlannedMeal(
    int Day,
    int MealNumber,
    string Name,
    List<string> IngredientIds
);

/// <summary>The full answer the engine returns.</summary>
public record PlanResult(
    List<IngredientNeed> Needs,
    List<BasketLine> Basket,
    int BasketTotalRupiah,
    int RemainingBudgetRupiah,
    bool WithinBudget,
    bool SufficiencyMet,
    List<string> Warnings,
    List<PlannedMeal> MealPlan
);
