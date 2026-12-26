# 🍱 FoodRescue — Pakistan's Local Surplus Food Marketplace

> Turning "about to be thrown away" into "someone's affordable meal."

**FoodRescue** is a role-based ASP.NET Core MVC web app that connects local food businesses (shopkeepers) with budget-conscious customers in real time. Shopkeepers list surplus food at **40%–70% off** before it goes to waste; customers browse, filter, and reserve it in **Rs**; admins keep the whole marketplace honest from a hidden moderation portal.

---

## 🎯 The Problem

Every single day, local bakeries, cafes, and restaurants in Pakistan throw away fresh food that simply didn't sell before closing time — not because it's bad, but because it's reached the end of its *listed* shelf life. At the same time, students and budget-conscious families are actively looking for cheap, good-quality meals nearby.

The gap wasn't a lack of surplus food or a lack of demand — it was the **missing bridge** between the two. There was no simple, localized platform that offered:

- Transparent pricing in **Pakistani Rupees (Rs)**, not generic/foreign currency formats
- A trustworthy way to **reserve** food without someone else grabbing it first
- A safe way to confirm **pickup belongs to the right person**
- Moderation to stop fake, expired, or misleading listings from piling up

**FoodRescue** was built to close that gap.

---

## 💡 Our Solution

A unified, role-based platform with three dashboards running on a shared database:

| Role | What they can do |
|---|---|
| 🛍️ **Customer** | Browse discounted local listings with live **Rs** pricing & discount badges, filter by category/dietary tags, search, reserve items, view/cancel reservations, and report suspicious listings |
| 🏪 **Shopkeeper** | Create/edit/delete listings with images, set original vs. discounted price, quantity, and pickup deadline, track incoming reservations, and confirm pickup via OTP |
| 🛡️ **Admin** | Platform analytics (growth charts, category breakdown), search/filter users by role, suspend/reactivate accounts, review and resolve reported listings, remove invalid listings — all from a hidden, separately authenticated portal route |

---

## 🧩 Problems This Project Actually Solves

Beyond just "listing food cheaper," the backend is built to close real-world gaps that a surplus-food marketplace runs into once people actually start using it:

- **Double-booking / overselling limited stock** → Database-level triggers (and an equivalent application-layer safety net for SQLite) atomically check and decrement `AvailableQuantity` on every reservation, auto-flip a listing to `SoldOut`, and reject a reservation outright if stock or the pickup window has already run out — no race conditions, no two customers walking away with the same last samosa.
- **"I never got my order" / wrong person picking up** → Every reservation is locked to a **unique 4-digit pickup OTP**, which the shopkeeper verifies in person before handing the food over — so pickups can't be faked or hijacked by someone else.
- **Fake, mispriced, or abusive listings slipping through** → A DB-level trigger rejects any listing where the discounted price isn't strictly lower than the original price (or the pickup deadline is already in the past), while customers can flag a live listing with a reason, which lands directly in the Admin's **pending reports** queue for review, approval, or removal.
- **Stale listings nobody cleans up** → An automated **expiry service** periodically sweeps the database, marking past-deadline listings `Expired` and pending reservations `Expired`, and restores any unclaimed stock automatically — so the storefront never shows food that's no longer actually available.
- **Fake sign-ups / email spoofing** → Every new account must verify a **6-digit, cryptographically generated email OTP** (sent via Gmail SMTP) before it can be used, with previous unused codes auto-invalidated so there's never more than one valid code per user at a time.
- **Admin flying blind** → A dashboard surfaces total users, active shops, total meals rescued, and pending-reports count at a glance, plus a monthly "meals rescued" growth chart and a category-distribution breakdown — so platform health is visible, not guessed at.
- **No separation between public users and platform moderators** → The Admin portal lives on its own hidden route with its own login, completely separate from the customer/shopkeeper sign-in flow.

---

## ✨ Key Features

- **Unified Warm UI Theme** — a consistent `#f2edd3` background across every screen (Home, Auth, OTP, Customer, Shopkeeper, Admin) for a clean, cohesive look.
- **Localized Pricing & Badges** — full **Rs** pricing with live discount badges and an auto-calculated discount percentage per listing.
- **Role-Based Auth + Email OTP** — registration/login with role selection (Customer/Shopkeeper), 6-digit email verification, and a hidden Admin portal route.
- **Pickup-Confirmation OTP** — a separate 4-digit code per reservation, verified by the shopkeeper at handover.
- **Search, Category & Dietary Filters** — customers can narrow listings by keyword, category (Bakery, Meals, Fast Food, Desserts, Groceries), and dietary tags (Vegetarian, Halal, Nut-Free, Gluten-Free, Dairy-Free).
- **Community Reporting & Moderation** — customers flag problematic listings; admins approve/remove them from a dedicated queue.
- **Automated Expiry Handling** — a background service keeps listing and reservation statuses honest without manual intervention.
- **Modern Navbar** — a compact circular avatar + dropdown instead of a raw email address cluttering the header.
- **Real-Time Multi-Device Sync** — a shared `FoodRescue.db` database lets Admin, Shopkeeper, and Customer roles interact simultaneously from separate devices.

---

## 🛠️ Tech Stack

- **Backend:** ASP.NET Core MVC (C#, .NET)
- **Frontend:** Razor Views (`.cshtml`), HTML5, CSS3, Vanilla JavaScript
- **Database:** SQLite (`FoodRescue.db`) via Entity Framework Core, with SQL Server trigger definitions (`SQL/triggers.sql`) for production-grade stock/price integrity
- **Email:** Gmail SMTP for OTP delivery
- **Tools:** VS Code, .NET CLI, Git & GitHub, VS Code Port Forwarding

---

## 📁 Key Project Structure

```text
Food_Rescue/
├── SQL/
│   └── triggers.sql             # Stock + price-integrity triggers (SQL Server)
├── Controllers/
│   ├── AdminController.cs       # Hidden admin portal routes & moderation
│   ├── AccountController.cs     # Registration, login & OTP verification
│   ├── CustomerController.cs    # Browsing, reservations & reporting
│   ├── ShopkeeperController.cs  # Listing management & pickup OTP checks
│   └── HomeController.cs        # Public feed & customer browsing
├── Services/
│   ├── ExpiryService.cs         # Auto-expires stale listings/reservations
│   ├── GmailOtpService.cs       # Generates & verifies email OTPs
│   └── LocalFoodImageService.cs # Handles listing image uploads
├── Models/                      # FoodListing, Reservation, ListingReport, ApplicationUser, etc.
├── Data/
│   ├── ApplicationDbContext.cs
│   └── DbInitializer.cs
├── Views/
│   ├── Shared/_Layout.cshtml    # Global layout, marquee ticker & avatar dropdown
│   ├── Home/Index.cshtml        # Customer food feed & cards
│   ├── Shopkeeper/Index.cshtml  # Shopkeeper dashboard
│   └── Admin/Index.cshtml       # Admin dashboard
├── wwwroot/
│   ├── css/site.css             # Unified #f2edd3 theme & custom styling
│   ├── js/site.js               # OTP box logic, role toggle & UI interactions
│   └── uploads/foods/           # Uploaded food images
└── FoodRescue.db                # Local SQLite database
```

---

## 🚀 Getting Started

```bash
git clone <https://github.com/hifzawaheed87/Food_Rescue>
cd Food_Rescue
dotnet restore
dotnet run
```

Configure your Gmail SMTP sender in `appsettings.Development.json` under the `SmtpSettings` section to enable OTP emails.

---

## 🗺️ Roadmap Ideas

- SMS-based OTP as a fallback to email
- In-app notifications when a nearby favorite shop adds a new listing
- Shopkeeper analytics (best-selling items, waste-reduction stats over time)