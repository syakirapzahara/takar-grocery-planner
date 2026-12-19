using System.Text.Json;
using System.Text.Json.Serialization;
using GroceryPlanner.Api.Data;
using GroceryPlanner.Api.Models;
using GroceryPlanner.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Services ---
// SQL Server is the real target (internship stack). If UseInMemory=true, or no
// connection string is set, fall back to the in-memory provider so the app runs
// anywhere (e.g. a machine without SQL Server LocalDB).
var useInMemory = builder.Configuration.GetValue<bool>("UseInMemory");
var connString = builder.Configuration.GetConnectionString("Default");

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (useInMemory || string.IsNullOrWhiteSpace(connString))
        opt.UseInMemoryDatabase("SmartGroceryPlanner");
    else
        opt.UseSqlServer(connString);
});

builder.Services.AddSingleton<PlannerEngine>();
builder.Services.AddSingleton<AdaptiveEstimator>();

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// --- Create/seed the database on startup (dev convenience) ---
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();

var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Converters = { new JsonStringEnumConverter() }
};

// ---------------------------------------------------------------------------
// Ingredients
// ---------------------------------------------------------------------------
app.MapGet("/api/ingredients", async (AppDbContext db) =>
{
    var items = await db.Ingredients
        .OrderBy(i => i.Name)
        .Select(i => new { i.Id, i.Name, i.Unit, Role = i.Role.ToString() })
        .ToListAsync();
    return Results.Ok(items);
});

// ---------------------------------------------------------------------------
// Offers / price comparison (Release 2 core: unit price + price kind)
// ---------------------------------------------------------------------------
app.MapGet("/api/offers", async (string? ingredientId, AppDbContext db) =>
{
    var q = db.Offers.Include(o => o.Ingredient).AsQueryable();
    if (!string.IsNullOrWhiteSpace(ingredientId))
        q = q.Where(o => o.IngredientId == ingredientId);

    var offers = await q.ToListAsync();
    var result = offers
        .Select(o => new
        {
            o.Id,
            o.IngredientId,
            IngredientName = o.Ingredient!.Name,
            o.StoreName,
            o.ProductName,
            o.PackageUnits,
            o.PriceRupiah,
            PricePerUnit = Math.Round((double)o.PriceRupiah / o.PackageUnits, 2),
            PriceKind = o.PriceKind.ToString(),
            o.ObservedAtUtc
        })
        .OrderBy(o => o.IngredientName).ThenBy(o => o.PricePerUnit)
        .ToList();
    return Results.Ok(result);
});

// ---------------------------------------------------------------------------
// Plan: run the engine, save the result, return it
// ---------------------------------------------------------------------------
app.MapPost("/api/plan", async (PlanRequest req, string? userKey, PlannerEngine engine, AppDbContext db) =>
{
    if (req.Days < 1 || req.MealsPerDay < 1)
        return Results.BadRequest(new { error = "Days and mealsPerDay must each be at least 1." });
    if (req.BudgetRupiah < 0)
        return Results.BadRequest(new { error = "Budget cannot be negative." });

    var ingredients = (await db.Ingredients.ToListAsync()).Select(e => e.ToDomain()).ToList();
    var offers = (await db.Offers.ToListAsync()).Select(e => e.ToDomain()).ToList();

    var result = engine.Plan(req, ingredients, offers);

    var entity = new PlanEntity
    {
        UserKey = string.IsNullOrWhiteSpace(userKey) ? "anonymous" : userKey,
        BudgetRupiah = req.BudgetRupiah,
        Days = req.Days,
        MealsPerDay = req.MealsPerDay,
        Portion = req.Portion,
        NoBeef = req.NoBeef,
        ResultJson = JsonSerializer.Serialize(result, jsonOpts)
    };
    db.Plans.Add(entity);
    await db.SaveChangesAsync();

    return Results.Ok(new { planId = entity.Id, result });
});

// ---------------------------------------------------------------------------
// Plan history
// ---------------------------------------------------------------------------
app.MapGet("/api/plans", async (string? userKey, AppDbContext db) =>
{
    var key = string.IsNullOrWhiteSpace(userKey) ? "anonymous" : userKey;
    var plans = await db.Plans
        .Where(p => p.UserKey == key)
        .OrderByDescending(p => p.CreatedAtUtc)
        .Select(p => new { p.Id, p.CreatedAtUtc, p.BudgetRupiah, p.Days, p.MealsPerDay, Portion = p.Portion.ToString() })
        .ToListAsync();
    return Results.Ok(plans);
});

app.MapGet("/api/plans/{id:int}", async (int id, AppDbContext db) =>
{
    var plan = await db.Plans.FindAsync(id);
    if (plan is null) return Results.NotFound();
    var result = JsonSerializer.Deserialize<PlanResult>(plan.ResultJson, jsonOpts);
    return Results.Ok(new { plan.Id, plan.CreatedAtUtc, result });
});

// ---------------------------------------------------------------------------
// Consumption logging (Release 3)
// ---------------------------------------------------------------------------
app.MapPost("/api/plans/{id:int}/consumption", async (int id, ConsumptionInput input, AppDbContext db) =>
{
    var plan = await db.Plans.FindAsync(id);
    if (plan is null) return Results.NotFound();

    db.ConsumptionLogs.Add(new ConsumptionLogEntity
    {
        PlanId = id,
        IngredientId = input.IngredientId,
        State = input.State
    });
    await db.SaveChangesAsync();
    return Results.Ok(new { logged = true });
});

// ---------------------------------------------------------------------------
// Adaptive suggestions (Release 3)
// ---------------------------------------------------------------------------
app.MapGet("/api/suggestions", async (string? userKey, AdaptiveEstimator est, AppDbContext db) =>
{
    var key = string.IsNullOrWhiteSpace(userKey) ? "anonymous" : userKey;
    var planIds = await db.Plans.Where(p => p.UserKey == key).Select(p => p.Id).ToListAsync();
    var logs = await db.ConsumptionLogs.Where(l => planIds.Contains(l.PlanId)).ToListAsync();
    var names = await db.Ingredients.ToDictionaryAsync(i => i.Id, i => i.Name);

    var suggestions = est.Suggest(logs, names);
    return Results.Ok(suggestions);
});

app.Run();

/// <summary>Body for POST /api/plans/{id}/consumption.</summary>
public record ConsumptionInput(string IngredientId, ConsumptionState State);
