using GroceryPlanner.Api.Models;

namespace GroceryPlanner.Api.Services;

/// <summary>
/// The deterministic brain. No AI, no randomness: same input -> same output.
///
/// Pipeline:
///   1. EstimateNeeds   - meals + portions  -> grams per ingredient
///   2. BuildBasket     - needs + offers    -> cheapest packages that cover the needs
///   3. BuildMealPlan   - basket            -> a day-by-day meal plan using what was bought
///
/// Priority order baked in: sufficiency first, budget second, convenience third.
///
/// The engine takes its ingredient and offer data as arguments. It does NOT read
/// the database or any static seed. That keeps it pure and easy to unit test.
/// </summary>
public class PlannerEngine
{
    // Grams of each ingredient used in ONE medium meal that features it.
    private static readonly Dictionary<string, double> GramsPerMediumMeal = new()
    {
        ["rice"]    = 120,  // rice is in every meal
        ["egg"]     = 60,   // one egg
        ["chicken"] = 100,
        ["beef"]    = 100,
        ["tempeh"]  = 70,
        ["tofu"]    = 80,
        ["veg"]     = 100,
    };

    private static double PortionFactor(PortionSize p) => p switch
    {
        PortionSize.Small => 0.75,
        PortionSize.Large => 1.3,
        _                 => 1.0,
    };

    /// <param name="req">What the user asked for.</param>
    /// <param name="ingredients">All ingredients the engine may use.</param>
    /// <param name="offers">All product offers available to buy from.</param>
    public PlanResult Plan(PlanRequest req, IReadOnlyList<Ingredient> ingredients, IReadOnlyList<Offer> offers)
    {
        var byId = ingredients.ToDictionary(i => i.Id);
        var warnings = new List<string>();
        var totalMeals = Math.Max(0, req.Days) * Math.Max(0, req.MealsPerDay);
        if (totalMeals == 0)
            warnings.Add("Days and meals per day must both be at least 1.");

        // 1. Pick which proteins to rotate through, respecting the no-beef rule.
        var proteins = ingredients
            .Where(i => i.Role == IngredientRole.Protein)
            .Where(i => !(req.NoBeef && i.ContainsBeef))
            .Where(i => GramsPerMediumMeal.ContainsKey(i.Id))
            .Select(i => i.Id)
            .ToList();

        // 2. Estimate needs.
        var needs = EstimateNeeds(req, totalMeals, proteins, byId);

        // 3. Remove what the user already has in the pantry.
        var pantry = new HashSet<string>(req.PantryIngredientIds ?? new());
        var needsToBuy = needs.Where(n => !pantry.Contains(n.IngredientId)).ToList();

        // 4. Build the basket.
        var (basket, total, sufficiencyMet, basketWarnings) = BuildBasket(needsToBuy, offers);
        warnings.AddRange(basketWarnings);

        var remaining = req.BudgetRupiah - total;
        var withinBudget = total <= req.BudgetRupiah;
        if (!withinBudget)
            warnings.Add($"The cheapest basket that meets your needs costs Rp{total:N0}, " +
                         $"which is Rp{-remaining:N0} over your budget. Sufficiency was kept first.");

        // 5. Meal plan from what the basket actually covers.
        var boughtIds = basket.Select(b => b.IngredientId).Concat(pantry).ToHashSet();
        var mealPlan = BuildMealPlan(req, proteins, boughtIds, byId);

        return new PlanResult(
            needs, basket, total, remaining, withinBudget, sufficiencyMet, warnings, mealPlan);
    }

    private List<IngredientNeed> EstimateNeeds(
        PlanRequest req, int totalMeals, List<string> proteins, Dictionary<string, Ingredient> byId)
    {
        var factor = PortionFactor(req.Portion);
        var grams = new Dictionary<string, double>();

        void Add(string id, double g)
        {
            grams.TryGetValue(id, out var cur);
            grams[id] = cur + g;
        }

        for (int m = 0; m < totalMeals; m++)
        {
            if (byId.ContainsKey("rice")) Add("rice", GramsPerMediumMeal["rice"] * factor);
            if (byId.ContainsKey("veg"))  Add("veg",  GramsPerMediumMeal["veg"]  * factor);

            if (proteins.Count > 0)
            {
                var pid = proteins[m % proteins.Count];
                Add(pid, GramsPerMediumMeal[pid] * factor);
            }
        }

        var needs = new List<IngredientNeed>();
        foreach (var (id, g) in grams)
        {
            if (!byId.TryGetValue(id, out var ing)) continue;
            var units = Math.Ceiling(g / ing.GramsPerUnit);
            needs.Add(new IngredientNeed(id, ing.Name, ing.Unit, units, Math.Round(g)));
        }
        return needs.OrderBy(n => n.Name).ToList();
    }

    /// <summary>
    /// Greedy per-ingredient basket: for each need, pick the offer with the best
    /// price-per-unit, then buy enough whole packages to cover the required units.
    /// Sufficiency is never traded away for budget here.
    /// </summary>
    private (List<BasketLine>, int, bool, List<string>) BuildBasket(
        List<IngredientNeed> needs, IReadOnlyList<Offer> offers)
    {
        var lines = new List<BasketLine>();
        var warnings = new List<string>();
        int total = 0;
        bool sufficiencyMet = true;

        foreach (var need in needs)
        {
            var best = offers
                .Where(o => o.IngredientId == need.IngredientId)
                .OrderBy(o => o.PricePerUnit)
                .FirstOrDefault();

            if (best is null)
            {
                sufficiencyMet = false;
                warnings.Add($"No offer found for {need.Name}; it is left out of the basket.");
                continue;
            }

            var packages = (int)Math.Ceiling(need.RequiredUnits / best.PackageUnits);
            if (packages < 1) packages = 1;

            var lineTotal = packages * best.PriceRupiah;
            var unitsBought = packages * best.PackageUnits;
            total += lineTotal;

            lines.Add(new BasketLine(
                need.IngredientId, need.Name, best.StoreName, best.ProductName,
                packages, lineTotal, unitsBought, need.RequiredUnits));
        }

        return (lines, total, sufficiencyMet, warnings);
    }

    private List<PlannedMeal> BuildMealPlan(
        PlanRequest req, List<string> proteins, HashSet<string> boughtIds, Dictionary<string, Ingredient> byId)
    {
        var meals = new List<PlannedMeal>();
        var usableProteins = proteins.Where(boughtIds.Contains).ToList();
        bool hasRice = boughtIds.Contains("rice");
        bool hasVeg  = boughtIds.Contains("veg");

        int counter = 0;
        for (int day = 1; day <= req.Days; day++)
        {
            for (int meal = 1; meal <= req.MealsPerDay; meal++)
            {
                var ids = new List<string>();
                if (hasRice) ids.Add("rice");

                string proteinName = "Vegetables";
                if (usableProteins.Count > 0)
                {
                    var pid = usableProteins[counter % usableProteins.Count];
                    ids.Add(pid);
                    proteinName = byId.TryGetValue(pid, out var ing) ? ing.Name : pid;
                }
                if (hasVeg) ids.Add("veg");

                var name = hasRice ? $"{proteinName} rice" : proteinName;
                meals.Add(new PlannedMeal(day, meal, name, ids));
                counter++;
            }
        }
        return meals;
    }
}
