// Smart Grocery Planner UI
// API: /api/ingredients, /api/offers, /api/plan, /api/plans, /api/suggestions,
//      /api/plans/{id}/consumption
// One user key for the demo (no login yet).

const USER = "demo";
const pantryState = new Set();
let ingredientsCache = [];
let lastPlanId = null;

function rp(n) {
  return "Rp" + Number(n).toLocaleString("id-ID");
}

// ---------------- tabs ----------------
document.getElementById("tabs").addEventListener("click", (e) => {
  const btn = e.target.closest("[data-tab]");
  if (!btn) return;
  document.querySelectorAll("#tabs .nav-link").forEach((b) => b.classList.remove("active"));
  btn.classList.add("active");
  const tab = btn.dataset.tab;
  ["planner", "compare", "history"].forEach((t) => {
    document.getElementById("tab-" + t).classList.toggle("d-none", t !== tab);
  });
  if (tab === "compare") loadCompare();
  if (tab === "history") loadHistory();
});

// ---------------- ingredients + pantry ----------------
async function loadIngredients() {
  const res = await fetch("/api/ingredients");
  ingredientsCache = await res.json();

  const box = document.getElementById("pantry");
  box.innerHTML = "";
  ingredientsCache.forEach((i) => {
    const chip = document.createElement("span");
    chip.className = "badge rounded-pill text-bg-secondary pantry-chip";
    chip.textContent = i.name;
    chip.onclick = () => {
      if (pantryState.has(i.id)) {
        pantryState.delete(i.id);
        chip.className = "badge rounded-pill text-bg-secondary pantry-chip";
      } else {
        pantryState.add(i.id);
        chip.className = "badge rounded-pill text-bg-success pantry-chip";
      }
    };
    box.appendChild(chip);
  });

  const sel = document.getElementById("cmpIngredient");
  sel.innerHTML = ingredientsCache
    .map((i) => `<option value="${i.id}">${i.name}</option>`)
    .join("");
}

// ---------------- planner ----------------
function needsTable(needs) {
  const rows = needs
    .map(
      (n) =>
        `<tr><td>${n.name}</td><td class="text-end">${n.requiredUnits} ${n.unit}</td>` +
        `<td class="text-end muted">${n.requiredGrams} g</td></tr>`
    )
    .join("");
  return `
    <div class="card mb-3">
      <div class="card-header">Estimated needs</div>
      <div class="card-body p-0">
        <table class="table table-sm mb-0">
          <thead><tr><th>Ingredient</th><th class="text-end">Need</th><th class="text-end">Weight</th></tr></thead>
          <tbody>${rows}</tbody>
        </table>
      </div>
    </div>`;
}

function basketTable(r) {
  const rows = r.basket
    .map(
      (b) =>
        `<tr><td>${b.ingredientName}</td><td class="muted">${b.productName}</td>` +
        `<td class="muted">${b.storeName}</td><td class="text-center">${b.packagesToBuy}x</td>` +
        `<td class="text-end">${rp(b.lineTotalRupiah)}</td></tr>`
    )
    .join("");

  const budgetClass = r.withinBudget ? "ok" : "over";
  const budgetLine = r.withinBudget
    ? `Remaining: <span class="ok">${rp(r.remainingBudgetRupiah)}</span>`
    : `Over budget by <span class="over">${rp(-r.remainingBudgetRupiah)}</span>`;

  return `
    <div class="card mb-3">
      <div class="card-header">Shopping basket (cheapest that covers your needs)</div>
      <div class="card-body p-0">
        <table class="table table-sm mb-0">
          <thead><tr><th>Ingredient</th><th>Product</th><th>Store</th><th class="text-center">Qty</th><th class="text-end">Price</th></tr></thead>
          <tbody>${rows}</tbody>
          <tfoot><tr><th colspan="4">Total</th><th class="text-end ${budgetClass}">${rp(r.basketTotalRupiah)}</th></tr></tfoot>
        </table>
      </div>
      <div class="card-footer">${budgetLine}</div>
    </div>`;
}

function mealTable(meals) {
  const byDay = {};
  meals.forEach((m) => (byDay[m.day] ||= []).push(m));
  const rows = Object.keys(byDay)
    .map((d) => {
      const cells = byDay[d].map((m) => `<td>${m.name}</td>`).join("");
      return `<tr><th>Day ${d}</th>${cells}</tr>`;
    })
    .join("");
  return `
    <div class="card mb-3">
      <div class="card-header">Meal plan (from what you bought)</div>
      <div class="card-body p-0"><table class="table table-sm mb-0"><tbody>${rows}</tbody></table></div>
    </div>`;
}

function warningsBox(ws) {
  if (!ws || ws.length === 0) return "";
  const items = ws.map((w) => `<li>${w}</li>`).join("");
  return `
    <div class="card mb-3" style="border-color:#5a4a1a;">
      <div class="card-header" style="color:#f0c674;">Notes</div>
      <div class="card-body"><ul class="mb-0">${items}</ul></div>
    </div>`;
}

function consumptionBox(r, planId) {
  const options = [
    ["RanOutEarly", "Ran out early"],
    ["UsedAll", "Used all"],
    ["StillHaveSome", "Still have some"],
    ["BoughtMore", "Bought more"],
  ];
  const rows = r.basket
    .map(
      (b) => `
      <tr>
        <td>${b.ingredientName}</td>
        <td>
          <select class="form-select form-select-sm consume" data-ing="${b.ingredientId}">
            <option value="">-- how did it go? --</option>
            ${options.map(([v, l]) => `<option value="${v}">${l}</option>`).join("")}
          </select>
        </td>
      </tr>`
    )
    .join("");
  return `
    <div class="card mb-3">
      <div class="card-header">Track what happened (plan #${planId})</div>
      <div class="card-body p-0"><table class="table table-sm mb-0"><tbody>${rows}</tbody></table></div>
      <div class="card-footer"><button id="saveConsume" class="btn btn-sm btn-outline-light">Save tracking</button></div>
    </div>`;
}

async function plan() {
  const body = {
    budgetRupiah: parseInt(document.getElementById("budget").value, 10),
    days: parseInt(document.getElementById("days").value, 10),
    mealsPerDay: parseInt(document.getElementById("meals").value, 10),
    portion: parseInt(document.getElementById("portion").value, 10),
    noBeef: document.getElementById("noBeef").checked,
    pantryIngredientIds: Array.from(pantryState),
  };

  const out = document.getElementById("results");
  out.innerHTML = `<div class="muted">Planning...</div>`;

  const res = await fetch("/api/plan?userKey=" + USER, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });

  if (!res.ok) {
    const err = await res.json().catch(() => ({ error: "Request failed." }));
    out.innerHTML = `<div class="over">${err.error || "Error"}</div>`;
    return;
  }

  const { planId, result } = await res.json();
  lastPlanId = planId;
  out.innerHTML =
    warningsBox(result.warnings) +
    needsTable(result.needs) +
    basketTable(result) +
    mealTable(result.mealPlan) +
    consumptionBox(result, planId);

  document.getElementById("saveConsume").onclick = () => saveConsumption(planId);
}

async function saveConsumption(planId) {
  const selects = document.querySelectorAll(".consume");
  const calls = [];
  selects.forEach((s) => {
    if (s.value) {
      calls.push(
        fetch(`/api/plans/${planId}/consumption`, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ ingredientId: s.dataset.ing, state: s.value }),
        })
      );
    }
  });
  await Promise.all(calls);
  const btn = document.getElementById("saveConsume");
  btn.textContent = "Saved";
  btn.disabled = true;
}

// ---------------- price compare ----------------
async function loadCompare() {
  const sel = document.getElementById("cmpIngredient");
  const render = async () => {
    const res = await fetch("/api/offers?ingredientId=" + encodeURIComponent(sel.value));
    const offers = await res.json();
    const rows = offers
      .map(
        (o, idx) => `
        <tr class="${idx === 0 ? "ok" : ""}">
          <td>${o.productName}</td>
          <td class="muted">${o.storeName}</td>
          <td class="text-end">${rp(o.priceRupiah)}</td>
          <td class="text-end">${rp(o.pricePerUnit)}/unit</td>
          <td><span class="badge badge-bench">${o.priceKind}</span></td>
        </tr>`
      )
      .join("");
    document.getElementById("compareResults").innerHTML = `
      <table class="table table-sm mb-0">
        <thead><tr><th>Product</th><th>Store</th><th class="text-end">Price</th><th class="text-end">Unit price</th><th>Kind</th></tr></thead>
        <tbody>${rows}</tbody>
      </table>
      <p class="muted mt-2 mb-0">Green row = best value per unit.</p>`;
  };
  sel.onchange = render;
  render();
}

// ---------------- history + suggestions ----------------
async function loadHistory() {
  const res = await fetch("/api/plans?userKey=" + USER);
  const plans = await res.json();
  const box = document.getElementById("historyResults");
  if (plans.length === 0) {
    box.innerHTML = `<span class="muted">No plans yet. Make one in the Planner tab.</span>`;
  } else {
    const rows = plans
      .map(
        (p) =>
          `<tr><td>#${p.id}</td><td class="muted">${new Date(p.createdAtUtc).toLocaleString()}</td>` +
          `<td>${rp(p.budgetRupiah)}</td><td>${p.days}d x ${p.mealsPerDay}</td><td>${p.portion}</td></tr>`
      )
      .join("");
    box.innerHTML = `
      <table class="table table-sm mb-0">
        <thead><tr><th>Plan</th><th>When</th><th>Budget</th><th>Scope</th><th>Portion</th></tr></thead>
        <tbody>${rows}</tbody>
      </table>`;
  }

  const sres = await fetch("/api/suggestions?userKey=" + USER);
  const sugg = await sres.json();
  const sbox = document.getElementById("suggestions");
  if (sugg.length === 0) {
    sbox.innerHTML = "";
  } else {
    const items = sugg.map((s) => `<li>${s.message}</li>`).join("");
    sbox.innerHTML = `
      <div class="card mt-3" style="border-color:#1a5a2a;">
        <div class="card-header ok">Adaptive suggestions</div>
        <div class="card-body"><ul class="mb-0">${items}</ul></div>
      </div>`;
  }
}

// ---------------- boot ----------------
document.getElementById("go").addEventListener("click", plan);
loadIngredients();
