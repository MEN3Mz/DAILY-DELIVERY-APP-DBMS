# Daily

Daily is a local delivery marketplace for restaurants and pharmacies. Customers shop within their delivery zone, partners manage their businesses and catalogs, riders fulfill deliveries, and administrators oversee the marketplace. We built it as Team 136 for **CSEN501 Databases I, Winter 2026**.

## From database design to web app

1. **Milestone 1 — Conceptual and relational design.** We designed an Enhanced Entity–Relationship Diagram (EERD) and mapped it to a relational schema. The model connects user roles, business types, delivery zones, and the order lifecycle. It captures why a single checkout can create several suborders, each with its own delivery.
2. **Milestone 2 — SQL Server implementation.** The SQL implementation defines tables, primary and foreign keys, and constraints. Stored procedures, functions, and views handle business rules such as zone eligibility, cart quantities, voucher discounts, rider assignment, and order status.
3. **Milestone 3 — Web application.** We built role-specific workflows with ASP.NET Core MVC, Razor, CSS, and JavaScript. The app uses `Microsoft.Data.SqlClient` to call the course-supplied Milestone 3 database solution. Team 136 added four read helpers for saved businesses, discrepancy reports by zone, delivery performance by date, and daily low-rating counts by zone.

## What each role can do

| Role | Main workflows |
| --- | --- |
| Customer | Search businesses by name or product category, save favorites, manage addresses and cards, check out a multi-business cart, track deliveries, cancel or reorder, and leave feedback. |
| Partner | Register a restaurant or pharmacy, update business details, manage products and discounts, and view sales and ratings. |
| Rider | Set availability, mark assigned deliveries as picked up or delivered, and review delivery history, earnings, and ratings. |
| Super Admin and Zone Admin | Manage business approvals, vouchers, and blacklists, and review revenue, delivery performance, and order discrepancies. Super Admins also manage zones and administrator assignments. |

## Database artifacts

| File | Purpose |
| --- | --- |
| [Enhanced Entity–Relationship Diagram](docs/database/EERD.pdf) | Team 136's original conceptual model. |
| [Relational schema](docs/database/Relational-Schema.docx) | The team's Milestone 1 schema, including primary and foreign key mappings. |
| [Team 136 Milestone 2 SQL](docs/database/Milestone-2-Team-136.sql) | The team's historical SQL implementation. Student IDs were removed from the attribution comments for this repository. |
| [Milestone 3 database setup](MS3_Database_Solution.sql) | The course SQL solution with the Team 136 helpers appended. Use this script to run Daily. |
| [Team 136 SQL helpers](Team_136.sql) | The same four helpers as a standalone script for an existing database installed from the original course solution. |

## Run locally

You need the .NET 9 SDK and access to SQL Server.

1. On a fresh SQL Server instance, run [the Milestone 3 database setup](MS3_Database_Solution.sql), then the course-provided `seed_data.sql` against `LocalDeliveryMarketplace_Team_00`. For an existing database created from the original course script, apply [the standalone helpers](Team_136.sql) in that database.
2. In PowerShell at the repository root, set the connection string and start the app. Replace `.\SQLEXPRESS` with your SQL Server instance and update the database name if you changed it. The example uses Windows authentication for local development.

   ```powershell
   $env:ConnectionStrings__Marketplace = 'Server=.\SQLEXPRESS;Database=LocalDeliveryMarketplace_Team_00;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
   dotnet run --project Frontend/Frontend.csproj -- --urls http://localhost:5188
   ```

3. Open [Daily](http://localhost:5188) for customer, partner, or rider access. Use [admin sign-in](http://localhost:5188/admin/login) with the course seed accounts.

## Team work and AI assistance

Our team designed and refined the EERD ourselves. We worked through the entity relationships, cardinalities, and role specializations together. Team 136 was **one of 20 teams to earn full marks on the EERD milestone**.

We used AI to help translate our EERD into SQL. For the frontend, we used AI to help scaffold and refine Razor views, forms, and layouts, connect screens to SQL Server procedures and views, and debug the resulting workflows.
