using GroceryPlanner.Api.Models;

namespace GroceryPlanner.Api.Services;

/// <summary>Turns database entities into the plain records the engine uses.</summary>
public static class Mapping
{
    public static Ingredient ToDomain(this IngredientEntity e) =>
        new(e.Id, e.Name, e.Unit, e.GramsPerUnit, e.Role, e.ContainsBeef);

    public static Offer ToDomain(this OfferEntity e) =>
        new(e.Id, e.IngredientId, e.StoreName, e.ProductName, e.PackageUnits, e.PriceRupiah);
}
