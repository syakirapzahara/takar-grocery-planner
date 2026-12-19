using GroceryPlanner.Api.Models;

namespace GroceryPlanner.Api.Services;

/// <summary>
/// Release 3 adaptive logic. Looks at past consumption logs for a user and
/// says which ingredients should be bought MORE of next time.
///
/// Rule: if an ingredient was logged as "ran out early" in 2+ of the last few
/// plans, suggest raising its estimate. Deterministic, explainable, no ML yet.
/// </summary>
public class AdaptiveEstimator
{
    public const int RanOutThreshold = 2;

    public record Suggestion(string IngredientId, string IngredientName, int RanOutCount, string Message);

    /// <param name="logs">All consumption logs for one user, newest first is fine.</param>
    /// <param name="ingredientNames">id -> display name.</param>
    public List<Suggestion> Suggest(
        IEnumerable<ConsumptionLogEntity> logs,
        IReadOnlyDictionary<string, string> ingredientNames)
    {
        var ranOut = logs
            .Where(l => l.State == ConsumptionState.RanOutEarly)
            .GroupBy(l => l.IngredientId)
            .Where(g => g.Count() >= RanOutThreshold)
            .Select(g =>
            {
                var name = ingredientNames.TryGetValue(g.Key, out var n) ? n : g.Key;
                var count = g.Count();
                return new Suggestion(
                    g.Key, name, count,
                    $"You ran out of {name} early in {count} plans. " +
                    "Raise its estimate next time.");
            })
            .OrderByDescending(s => s.RanOutCount)
            .ToList();

        return ranOut;
    }
}
