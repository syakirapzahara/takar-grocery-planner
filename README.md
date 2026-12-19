# Smart Grocery Planner

Budget-aware grocery intelligence and consumption planning.

## The one problem it solves

People guess how much food they need. They run out early or waste money.
This app estimates real food needs, builds a shopping list inside a budget,
turns it into a meal plan, then learns from what you actually consumed.

**Rule of the system:** food sufficiency first, budget second, convenience third.

## Stack

- Backend: C# + ASP.NET Core 8 Minimal API
- Database: SQL Server via EF Core 8 (LocalDB by default)
- Frontend: HTML + Bootstrap 5 + vanilla JS (served from `wwwroot`)
- Tests: xUnit

## What is built (all three releases, core features)

| Module | What it does | Endpoint |
|---|---|---|
| Needs estimate | meals + portion + pantry -> ingredient amounts | part of `POST /api/plan` |
| Basket optimize | cheapest packages that cover the needs, budget-aware | `POST /api/plan` |
| Meal plan | day-by-day meals from the basket | `POST /api/plan` |
| Price compare | offers per ingredient, unit price, price kind | `GET /api/offers` |
| Plan history | saved plans per user | `GET /api/plans`, `GET /api/plans/{id}` |
| Consumption log | "ran out early / used all / ..." per ingredient | `POST /api/plans/{id}/consumption` |
| Adaptive suggest | ran out 2+ times -> raise estimate | `GET /api/suggestions` |

Prices are a seeded **market benchmark** dataset, labelled as such in the UI.
Live external price sources are the next step (Release 2 integration).

## Project layout

```
project2_kiro/
  src/GroceryPlanner.Api/
    GroceryPlanner.Api.csproj
    Program.cs                 Minimal API + EF wiring + all endpoints
    appsettings.json           SQL Server connection string
    Models/
      Domain.cs                records the engine speaks
      Entities.cs              EF Core tables
    Data/
      AppDbContext.cs          DbContext + seeded data
    Services/
      PlannerEngine.cs         the deterministic brain
      AdaptiveEstimator.cs     Release 3 learning rule
      Mapping.cs               entity -> domain
    wwwroot/                   index.html + app.js (Planner / Compare / History tabs)
  tests/GroceryPlanner.Tests/  xUnit tests for the engine + estimator
```

## Run it

Needs the .NET 8 SDK and SQL Server LocalDB (ships with Visual Studio; or change
the connection string in `appsettings.json` to your SQL Server).

```
cd src/GroceryPlanner.Api
dotnet run
```

Open the URL it prints (default http://localhost:5080). The database is created
and seeded automatically on first run. Swagger UI is at `/swagger`.

## Run the tests

```
dotnet test
```

## What this app does NOT promise

- It does not compare every store in Indonesia. Only the data it has.
- It does not guarantee food lasts exactly N days. It estimates and improves.
- It does not buy groceries for you.
