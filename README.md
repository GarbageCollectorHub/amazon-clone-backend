# AMZN · Marketplace backend

**ASP.NET Core 9 · EF Core · SQL Server · Azure**

One backend for a React storefront and a Razor MVC panel. Sellers manage listings and discounts. Admins manage the shared catalog.

**[Try the demo](https://amzn-backend.azurewebsites.net/)** · **[Open Swagger](https://amzn-backend.azurewebsites.net/swagger)** · [Run locally](docs/local-setup.md) · [Tests](#tests)

![AMZN dashboard, demo sign-in, seller discounts, mobile inventory and React storefront](docs/images/marketplace.png)

Choose **Sign in with a demo account** to open **My products**. No registration needed. After a break, Azure SQL may take about 30 seconds to start. Use test data only.

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Demo sign-in</strong><br>
      <a href="docs/images/admin-guest-dashboard.png"><img src="docs/images/admin-guest-dashboard.png" width="450" alt="Demo sign-in"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Inventory dashboard</strong><br>
      <a href="docs/images/admin-dashboard-dark.png"><img src="docs/images/admin-dashboard-dark.png" width="450" alt="Inventory dashboard"></a>
    </td>
  </tr>
</table>

## Seller and admin tools

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Products and stock</strong><br>
      <a href="docs/images/admin-products.png"><img src="docs/images/admin-products.png" width="450" alt="Products and stock"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Seller discounts</strong><br>
      <a href="docs/images/admin-discounts.png"><img src="docs/images/admin-discounts.png" width="450" alt="Seller discounts"></a>
    </td>
  </tr>
</table>

**Listings and pricing.** Sellers can reorder gallery photos, update stock and preview a discounted price before saving. A category discount only affects that seller’s products.

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Product editor and gallery</strong><br>
      <a href="docs/images/admin-product-edit.png"><img src="docs/images/admin-product-edit.png" width="450" alt="Product editor and gallery"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Discount dates and price preview</strong><br>
      <a href="docs/images/admin-discount-editor.png"><img src="docs/images/admin-discount-editor.png" width="450" alt="Discount dates and price preview"></a>
    </td>
  </tr>
</table>

**Create product · Form validation**

The form flags negative stock and rejects images over 5 MB. The other fields and gallery previews stay in place.

![Create product with inline errors for stock quantity and an oversized primary image](docs/images/admin-create-validation.png)

**Shared catalog.** Admins can expand category branches and select a brand’s product count to see which listings use it. Only unused brands can be deleted.

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Category tree</strong><br>
      <a href="docs/images/admin-categories.png"><img src="docs/images/admin-categories.png" width="450" alt="Category tree"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Confirm product removal</strong><br>
      <a href="docs/images/admin-delete-confirmation.png"><img src="docs/images/admin-delete-confirmation.png" width="450" alt="Confirmation dialog for deleting a Rolex Cellini Moonphase listing"></a>
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Brand management</strong><br>
      <a href="docs/images/admin-brands.png"><img src="docs/images/admin-brands.png" width="450" alt="Brand management"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Products linked to a brand</strong><br>
      <a href="docs/images/admin-brand-products.png"><img src="docs/images/admin-brand-products.png" width="450" alt="Products linked to a brand"></a>
    </td>
  </tr>
</table>

**On mobile**, sellers can search and filter listings or switch sections from the navigation drawer.

<p align="center">
  <a href="docs/images/admin-mobile-catalog.png"><img src="docs/images/admin-mobile-catalog.png" width="205" alt="Mobile inventory filters"></a>
  <a href="docs/images/admin-mobile-navigation.png"><img src="docs/images/admin-mobile-navigation.png" width="205" alt="Store and admin navigation"></a>
</p>

[More admin screens: scheduled discounts, image previews, form validation and empty results](docs/admin-ui.md)

## React storefront

The frontend team built this client in a separate repository. These screenshots show it running locally with data from the AMZN API. The Azure demo hosts the API and MVC panel only.

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Home page</strong><br>
      <a href="docs/images/storefront-home.png"><img src="docs/images/storefront-home.png" width="450" alt="Storefront home page with category groups and popular items"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Search suggestions</strong><br>
      <a href="docs/images/storefront-search.png"><img src="docs/images/storefront-search.png" width="450" alt="Search results while typing"></a><br><br>
      <strong>Catalog and filters</strong><br>
      <a href="docs/images/storefront-catalog.png"><img src="docs/images/storefront-catalog.png" width="450" alt="Products filtered by price, rating, category and brand"></a>
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Product details</strong><br>
      <a href="docs/images/storefront-product.png"><img src="docs/images/storefront-product.png" width="450" alt="Product details"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Home page collections</strong><br>
      <a href="docs/images/storefront-collections.png"><img src="docs/images/storefront-collections.png" width="450" alt="Home page collections"></a>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top"><strong>Customer reviews</strong><br>
      <a href="docs/images/storefront-reviews.png"><img src="docs/images/storefront-reviews.png" width="450" alt="Customer reviews"></a>
    </td>
    <td width="50%" align="center" valign="top"><strong>Questions and seller replies</strong><br>
      <a href="docs/images/storefront-questions.jpg"><img src="docs/images/storefront-questions.jpg" width="450" alt="Questions and seller replies"></a>
    </td>
  </tr>
</table>

[View the storefront gallery](docs/storefront.md)

## REST API

<table>
  <tr>
    <td width="33%" align="center" valign="top"><strong>Catalog and Q&A</strong><br>
      <a href="docs/images/swagger-products.png"><img src="docs/images/swagger-products.png" width="290" alt="Catalog and Q&A"></a>
    </td>
    <td width="33%" align="center" valign="top"><strong>Auth and management</strong><br>
      <a href="docs/images/swagger-auth-management.png"><img src="docs/images/swagger-auth-management.png" width="290" alt="Auth and management"></a>
    </td>
    <td width="33%" align="center" valign="top"><strong>Cart and orders</strong><br>
      <a href="docs/images/swagger-cart-orders.png"><img src="docs/images/swagger-cart-orders.png" width="290" alt="Cart and orders"></a>
    </td>
  </tr>
</table>

Try these read-only requests without an account:

- [`GET /api/products`](https://amzn-backend.azurewebsites.net/api/products) — browse the catalog. Use a returned ID with `GET /api/products/{id}` for details.
- [`GET /api/home`](https://amzn-backend.azurewebsites.net/api/home) — see the storefront collections. Only products in stock with an average rating **above 2.5** qualify. [Why a new home page can be empty](docs/local-setup.md#products-appear-in-the-catalog-but-not-on-the-storefront-home-page).

The API also handles search suggestions, ratings, reviews, questions and answers, accounts, delivery addresses, carts and order history. Payment methods are demo records. **Do not enter real card details.**

## Database

**21 tables · 30 foreign keys.** The diagram shows how listings, discounts, customer activity and orders connect. It shows all 129 columns in the EF Core snapshot.

[![SQL Server relationship diagram for the AMZN marketplace](docs/images/database-schema.png)](docs/images/database-schema.png)

[Schema notes and editable model](docs/database-schema.md) · [EF Core snapshot](Migrations/DataContextModelSnapshot.cs)

## How it works

The API and MVC panel run in one ASP.NET Core application. [API controllers](Controllers/Api) return JSON. [Admin controllers](Controllers/Admin) render Razor views. Both use [services](Services) for business rules and [repositories](Repositories) for data access.

**Example: two discounts on one product.** A $100 item has a 10% product discount and a 15% category discount. The buyer pays **$85**, not $75. If the price changes before confirmation, the API returns `order.price_changed` and the buyer must review the new total. A confirmed order keeps its unit prices.

| Area | Implementation | Code |
| --- | --- | --- |
| Prices | SQL applies the highest active discount for the seller before filtering, sorting and paging. | [Price query](Repositories/Products/Queries/ProductPriceQuery.cs) · [Checkout tests](tests/AMZN.Tests/Integration/Orders/CheckoutTests.cs) |
| Authentication | The API accepts bearer tokens. MVC uses HttpOnly cookies and antiforgery tokens. Refresh tokens are stored as hashes and rotated in a transaction. | [Auth service](Services/Auth/AuthService.cs) |
| Ratings and reviews | SQL Server locks serialize updates to the same product. Unique indexes limit each buyer to one rating and one review per product. | [Data model](Data/DataContext.cs) |
| Product photos | Images go to Azure Blob Storage. After a cover change, the old file stays if an order or another listing still uses it. | [Product service](Services/Admin/AdminProductService.cs) |

[Design decisions](docs/DECISIONS.md) · [Deployment checks](docs/deployment-checks.md)

## Running locally

Start with the [.NET 9 SDK, SQL Server and local settings](docs/local-setup.md). The setup guide covers the signing key, migrations, optional Blob Storage and the first product rating. **The tests below can run before you set up the app.**

## Tests

Run the tests from the project root:

```powershell
dotnet test AMZN.sln
```

Tests in `tests/AMZN.Tests` are grouped by feature:

- `Unit` checks individual rules and services without a running server or database.
- `Integration` checks how parts of the app work together, including HTTP requests and SQL queries.
- `Infrastructure` contains shared tools for test servers, temporary databases and sample data.

To run only unit tests, use `dotnet test AMZN.sln --filter "FullyQualifiedName~AMZN.Tests.Unit."`.

Some HTTP tests start a local server to check the total request size. The default test run needs no SQL Server, Azure or secret settings.

### Run the full suite with LocalDB

The default run skips tests marked with `[LocalDbFact]`.
To include them, install SQL Server Express LocalDB on Windows and use
[`tests/localdb.runsettings`](tests/localdb.runsettings).

In Visual Studio:

1. Go to **Test → Configure Run Settings → Select Solution Wide runsettings File**.
2. Select `tests/localdb.runsettings` once. Visual Studio saves this choice locally.
3. Open **Test Explorer** and click **Run All**. To return to the default run, clear the file selection in the same menu.

From the command line:

```powershell
dotnet test AMZN.sln --settings tests/localdb.runsettings
```

Each SQL test creates its own temporary database on `(localdb)\MSSQLLocalDB` and removes it after the test.
The settings file sets `AMZN_TEST_LOCALDB=1` for the test run. You do not need to set it yourself,
create a database, or change the application connection string.
If you use the file without a working LocalDB instance, the SQL tests fail instead of being skipped.
