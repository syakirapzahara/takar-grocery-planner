using GroceryPlanner.Api.Models;
using GroceryPlanner.Api.Services;
using Xunit;

namespace GroceryPlanner.Tests;

public class PlannerEngineTests
{
    // A tiny fixture: rice, eggs, chicken, beef, veg, plus one offer each.
    private static (List<Ingredient>, List<Offer>) Fixture()
    {
        var ingredients = new List<Ingredient>
        {
            new("rice",    "Rice",       "g",     1000, IngredientRole.Staple,    false),
            new("egg",     "Eggs",       "piece", 60,   IngredientRole.Protein,   false),
            new("chicken", "Chicken",    "g",     1000, IngredientRole.Protein,   false),
            new("beef",    "Beef",       "g",     1000, IngredientRole.Protein,   true),
            new("veg",     "Vegetables", "g",     1000, IngredientRole.Vegetable, false),
        };
        var offers = new List<Offer>
        {
            new("o-rice", "rice",    "A", "Rice 1 kg",     1000, 16000),
            new("o-egg",  "egg",     "B", "Eggs 10 pcs",   10,   27000),
            new("o-chk",  "chicken", "A", "Chicken 500 g", 500,  25000),
            new("o-beef", "beef",    "C", "Beef 500 g",    500,  70000),
            new("o-veg",  "veg",     "B", "Veg 1 kg",      1000, 20000),
        };
        return (ingredients, offers);
    }

    private static readonly PlannerEngine Engine = new();

    [Fact]
    public void Estimates_scale_with_days_and_meals()
    {
        var (ing, off) = Fixture();
        var small = Engine.Plan(new PlanRequest(500000, 1, 1, PortionSize.Medium, false, null), ing, off);
        var big   = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Medium, false, null), ing, off);

        var smallRice = small.Needs.First(n => n.IngredientId == "rice").RequiredGrams;
        var bigRice   = big.Needs.First(n => n.IngredientId == "rice").RequiredGrams;
        Assert.True(bigRice > smallRice);
    }

    [Fact]
    public void NoBeef_removes_beef_from_plan()
    {
        var (ing, off) = Fixture();
        var r = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Medium, true, null), ing, off);

        Assert.DoesNotContain(r.Needs, n => n.IngredientId == "beef");
        Assert.DoesNotContain(r.Basket, b => b.IngredientId == "beef");
        Assert.DoesNotContain(r.MealPlan, m => m.IngredientIds.Contains("beef"));
    }

    [Fact]
    public void Pantry_items_are_not_bought()
    {
        var (ing, off) = Fixture();
        var pantry = new List<string> { "rice" };
        var r = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Medium, false, pantry), ing, off);

        Assert.DoesNotContain(r.Basket, b => b.IngredientId == "rice");
    }

    [Fact]
    public void Larger_portion_needs_more_food()
    {
        var (ing, off) = Fixture();
        var med   = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Medium, false, null), ing, off);
        var large = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Large,  false, null), ing, off);

        var medRice   = med.Needs.First(n => n.IngredientId == "rice").RequiredGrams;
        var largeRice = large.Needs.First(n => n.IngredientId == "rice").RequiredGrams;
        Assert.True(largeRice > medRice);
    }

    [Fact]
    public void Basket_covers_the_estimated_need()
    {
        var (ing, off) = Fixture();
        var r = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Large, false, null), ing, off);

        foreach (var line in r.Basket)
            Assert.True(line.UnitsBought >= line.UnitsNeeded,
                $"{line.IngredientName}: bought {line.UnitsBought} < needed {line.UnitsNeeded}");
    }

    [Fact]
    public void Tight_budget_keeps_food_and_warns_instead_of_cutting()
    {
        var (ing, off) = Fixture();
        // Budget far too small on purpose.
        var r = Engine.Plan(new PlanRequest(1000, 7, 2, PortionSize.Large, false, null), ing, off);

        Assert.False(r.WithinBudget);                 // honestly reports over budget
        Assert.NotEmpty(r.Basket);                    // but still buys the food (sufficiency first)
        Assert.Contains(r.Warnings, w => w.Contains("over your budget"));
    }

    [Fact]
    public void MealPlan_has_one_row_per_cooked_meal()
    {
        var (ing, off) = Fixture();
        var r = Engine.Plan(new PlanRequest(500000, 7, 2, PortionSize.Medium, false, null), ing, off);
        Assert.Equal(7 * 2, r.MealPlan.Count);
    }
}

public class AdaptiveEstimatorTests
{
    [Fact]
    public void Suggests_raising_estimate_after_two_run_outs()
    {
        var est = new AdaptiveEstimator();
        var logs = new List<ConsumptionLogEntity>
        {
            new() { IngredientId = "egg", State = ConsumptionState.RanOutEarly },
            new() { IngredientId = "egg", State = ConsumptionState.RanOutEarly },
            new() { IngredientId = "rice", State = ConsumptionState.UsedAll },
        };
        var names = new Dictionary<string, string> { ["egg"] = "Eggs", ["rice"] = "Rice" };

        var sugg = est.Suggest(logs, names);

        Assert.Single(sugg);
        Assert.Equal("egg", sugg[0].IngredientId);
        Assert.Equal(2, sugg[0].RanOutCount);
    }

    [Fact]
    public void No_suggestion_below_threshold()
    {
        var est = new AdaptiveEstimator();
        var logs = new List<ConsumptionLogEntity>
        {
            new() { IngredientId = "egg", State = ConsumptionState.RanOutEarly },
        };
        var sugg = est.Suggest(logs, new Dictionary<string, string> { ["egg"] = "Eggs" });
        Assert.Empty(sugg);
    }
}
