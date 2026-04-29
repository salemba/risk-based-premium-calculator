# Risk-Based Premium Calculator

A deliberately "legacy-style" insurance quote application — built to demonstrate common anti-patterns.

## Structure

```
risk-based-premium-calculator/
├── backend/   — ASP.NET Core 3.1 Web API
└── frontend/  — React 17 (class components, Recharts 1.8.5)
```

---

## Backend — intentional anti-patterns

| Anti-pattern | Location |
|---|---|
| `double` / `float` for currency | `PremiumCalculationService.cs` — all price fields |
| Magic numbers everywhere | Base premium `450.00`, IPT rate `0.12`, admin fee `9.99`, all multipliers |
| Nested if/else tower (age bands) | `PremiumCalculationService.cs:31-68` |
| `switch` on free-text string (location) | `PremiumCalculationService.cs:74-100` |
| Second nested if/else (tier logic) | `PremiumCalculationService.cs:118-143` |
| Floating-point loop accumulation | `monthlyBreakdown` array construction |

### Run

```bash
cd backend
dotnet run
# API:     http://localhost:5000/api/premium/calculate
# Swagger: http://localhost:5000/swagger
```

---

## Frontend — intentional anti-patterns

| Anti-pattern | Location |
|---|---|
| Class components throughout | `App.js`, `QuoteForm.js`, `QuoteDashboard.js` |
| Data fetch in `componentDidMount` | `QuoteForm.js` and `QuoteDashboard.js` |
| Old Recharts 1.8.5 (pre-hooks API) | `package.json`, `QuoteDashboard.js` |
| Fixed pixel widths — not responsive | `App.css`, inline `styles` in components |
| Inline style objects instead of CSS | `QuoteForm.js`, `QuoteDashboard.js` |

### Run

```bash
cd frontend
npm install
npm start
# UI: http://localhost:3000
```

---

## API

### POST /api/premium/calculate

**Request**
```json
{
  "age": 28,
  "location": "Manchester",
  "vehiclePowerBhp": 180
}
```

**Response**
```json
{
  "monthlyPremium": 142.38,
  "annualPremium": 1708.59,
  "insuranceTier": "Premium",
  "riskBand": "High",
  "baseAmount": 450.00,
  "ageLoading": 157.50,
  "locationLoading": 289.13,
  "powerLoading": 440.44,
  "tierAdjustment": -66.75,
  "taxAmount": 161.33,
  "monthlyBreakdown": [152.37, 142.38, ...]
}
```

### GET /api/premium/locations

Returns city codes and their risk multipliers.
