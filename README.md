# AMZN

E-commerce marketplace backend

An Amazon-inspired marketplace backend built with ASP.NET Core, Entity Framework Core and SQL Server. It provides a REST API for a React storefront and a responsive MVC panel for sellers and admins.

The project was built by a team of three frontend and two backend developers using a shared Figma design. This repository contains the backend and MVC management interface. The React storefront is in a separate repository.

## Live demo

**[Explore the API in Swagger](https://amzn-backend.azurewebsites.net/swagger)** · **[Open the admin panel](https://amzn-backend.azurewebsites.net/)**

The backend is hosted on Azure App Service with Azure SQL Database and Azure Blob Storage. The live demo includes the REST API and MVC admin panel. The React storefront is not hosted at this address.

If no one has used the demo for a while, it may take longer to open. The dashboard connects to the database in the background and shows its progress under **System status**. If the database is not ready, wait a little and try again. Use test data when trying the demo.

## My role

I worked on the core backend in the original team project and continued maintaining it afterward. My main areas were the catalog, search and homepage APIs, product ratings, reviews and Q&A, and JWT authentication.

I also built the MVC product editor and integrated Azure Blob Storage for product images. Later, I improved database queries, shared validation rules and upload safeguards, and added automated tests.

## Project preview

### MVC admin panel (this repository)

The Razor MVC panel is part of the backend. Sellers can manage their own listings and discounts. Admins also manage brands and categories.

#### Management dashboard

<a href="docs/images/admin-dashboard-dark.png"><img src="docs/images/admin-dashboard-dark.png" alt="MVC dashboard with catalog counts, products that need restocking, and an Add product button" width="900"></a>

[Open full-size dashboard](docs/images/admin-dashboard-dark.png) · [See the guest dashboard and database status](docs/admin-ui.md#guest-dashboard)

<table>
  <tr>
    <th width="50%">My products</th>
    <th width="50%">Product editor</th>
  </tr>
  <tr>
    <td valign="top">
      <a href="docs/images/admin-products.png"><img src="docs/images/admin-products.png" alt="My products with a search field, category and brand filters, a stock selector, and Edit and Restock actions" width="420"></a><br>
      Search and filter your listings, then jump straight to the stock field with Restock.<br>
      <a href="docs/images/admin-products.png">Open full-size screenshot</a>
    </td>
    <td valign="top">
      <a href="docs/images/admin-product-edit.png"><img src="docs/images/admin-product-edit.png" alt="Product editor with price and stock fields, a primary image and a gallery of product photos" width="420"></a><br>
      Edit product details, pricing, stock and images.<br>
      <a href="docs/images/admin-product-edit.png">Open full-size screenshot</a>
    </td>
  </tr>
</table>

### Admin UI scenarios

<table>
  <tr>
    <th width="33%">Form validation</th>
    <th width="33%">Image previews</th>
    <th width="33%">Mobile layout</th>
  </tr>
  <tr>
    <td valign="top" align="center">
      <a href="docs/admin-ui.md#form-validation"><img src="docs/images/admin-form-validation.png" alt="Product form with inline validation messages" width="260"></a><br>
      <a href="docs/admin-ui.md#form-validation">View validation scenario</a>
    </td>
    <td valign="top" align="center">
      <a href="docs/admin-ui.md#image-previews"><img src="docs/images/admin-gallery-preview.png" alt="Product editor with an image preview before saving" width="260"></a><br>
      <a href="docs/admin-ui.md#image-previews">View gallery editing</a>
    </td>
    <td valign="top" align="center">
      <a href="docs/admin-ui.md#mobile-layouts"><img src="docs/images/admin-mobile-catalog.png" alt="Mobile My products page with its search and stock controls" width="110"></a><br>
      <a href="docs/admin-ui.md#mobile-layouts">View mobile layouts</a>
    </td>
  </tr>
  <tr>
    <td colspan="3" align="center">
      <strong><a href="docs/admin-ui.md">Browse the full admin UI gallery</a></strong>
    </td>
  </tr>
</table>

### React storefront (client application)

The React storefront was built by the frontend team and has its own repository. These screenshots show it running locally against the AMZN API with demo data.

**Homepage overview** with three main categories, four product groups, popular items and the under-$20 collection.

<p align="center">
<a href="docs/images/storefront-home.png">
  <img src="docs/images/storefront-home.png" alt="Complete React homepage overview with three main categories, four groups of four products, popular collections and products under $20" width="700">
</a>
</p>

**[Open the full-size homepage overview](docs/images/storefront-home.png)**

Click any preview to open the full-size screenshot.

<table>
  <tr>
    <th width="50%">Catalog and filters</th>
    <th width="50%">Storefront search</th>
  </tr>
  <tr>
    <td valign="top">
      <a href="docs/images/storefront-catalog.png"><img src="docs/images/storefront-catalog.png" alt="React catalog with category, brand, rating and price filters" width="420"></a><br>
      Browse products with filters and sorting.<br>
      <a href="docs/images/storefront-catalog.png">Open full-size screenshot</a>
    </td>
    <td valign="top">
      <a href="docs/images/storefront-search.png"><img src="docs/images/storefront-search.png" alt="Storefront search suggestions with matching products" width="420"></a><br>
      Product suggestions with prices, brands and categories.<br>
      <a href="docs/images/storefront-search.png">Open full-size screenshot</a>
    </td>
  </tr>
  <tr>
    <th width="50%">Product page</th>
    <th width="50%">Homepage collections</th>
  </tr>
  <tr>
    <td valign="top">
      <a href="docs/images/storefront-product.png"><img src="docs/images/storefront-product.png" alt="Xiaomi Pad 6 product page with image gallery, rating, price and stock status" width="420"></a><br>
      Product images, ratings, pricing and stock.<br>
      <a href="docs/images/storefront-product.png">Open full-size screenshot</a>
    </td>
    <td valign="top">
      <a href="docs/images/storefront-collections.png"><img src="docs/images/storefront-collections.png" alt="Homepage product collections and popular categories loaded from the backend" width="420"></a><br>
      Popular products, categories and price-based collections.<br>
      <a href="docs/images/storefront-collections.png">Open full-size screenshot</a>
    </td>
  </tr>
  <tr>
    <th width="50%">Customer reviews</th>
    <th width="50%">Product questions and answers</th>
  </tr>
  <tr>
    <td valign="top">
      <a href="docs/images/storefront-reviews.png"><img src="docs/images/storefront-reviews.png" alt="Customer reviews with author names, ratings and dates" width="420"></a><br>
      Ratings and reviews from the API.<br>
      <a href="docs/images/storefront-reviews.png">Open full-size screenshot</a>
    </td>
    <td valign="top">
      <a href="docs/images/storefront-questions.jpg"><img src="docs/images/storefront-questions.jpg" alt="Two product questions with dated answers and a Seller label" width="420"></a><br>
      Up to three answers per question, with more available on demand.<br>
      <a href="docs/images/storefront-questions.jpg">Open full-size screenshot</a>
    </td>
  </tr>
</table>

## Tech stack

- C# / .NET 9
- ASP.NET Core Web API and MVC with Razor views
- Entity Framework Core 9 and SQL Server / Azure SQL Database
- JWT Bearer authentication and BCrypt password hashing
- Azure Blob Storage
- Azure App Service
- Swagger / OpenAPI

## Features

- Product catalog with category, brand, price, and rating filters.
- Product details, image galleries, search suggestions, and homepage collections.
- Customer ratings and reviews, with options to update them.
- Product questions and answers with seller-response identification.
- User profiles, delivery addresses, and demo payment-method records.
- Shopping cart, order creation, confirmation, cancellation, and order history.
- MVC management pages for products, categories, brands, and discounts, with light and dark themes.
- Seller discounts on one product or on the seller's products in a category.

### MVC management interface

- A dashboard with catalog counts and a list of products that need restocking.
- Seller listings with title search, category, brand and stock filters, and sorting by title, price or date. Restock opens the editor at the stock field.
- Product creation and editing with category, brand, pricing and stock fields, plus client-side and server-side validation.
- Image previews and drag-and-drop gallery uploads. Existing gallery images can be reordered or removed before saving.
- Product deletion confirmation and helpful empty search states.
- Light and dark themes that remember the user's choice, with account controls in the top bar.

## Architecture and implementation

The application uses controller, service and repository layers in a single ASP.NET Core project.

[Design decisions](docs/DECISIONS.md) · [Deployment checks](docs/deployment-checks.md)

```text
Controllers/     API endpoints in Api/, MVC admin controllers in Admin/
Services/        Business logic and background processing
Repositories/    Database queries and persistence
Data/            Entities and EF Core model configuration
DTOs/            API request and response contracts
Models/          MVC form and view models
Security/        Password hashing and JWT generation
Shared/          Storage, transactions, validation, and helpers
ErrorHandling/   Error codes, API error responses and setup
Middleware/      API exception middleware
Views/           Razor management interface
Migrations/      SQL Server database migrations
```

### Authentication

The API and MVC interface use the same JWT authentication. API clients can send access tokens in the `Authorization: Bearer` header. Browser clients can also use the `amzn_access` cookie. If both are present, the header is used.

Refresh tokens are stored as hashes. When a refresh token is used, the old token is revoked and a new one is created in the same database transaction.

### Database consistency

Rating and review updates use database transactions and SQL Server locking hints (`UPDLOCK`, `ROWLOCK`). This makes updates to the same product run one at a time. Unique indexes limit each user to one rating and one review per product.

Adding delivery addresses and payment methods uses transactions and per-user locks. These protect checks for duplicates and the choice of a default address or payment method.

### Database diagram

The diagram shows the SQL Server schema before the image upload usage table was added. Click it to view it at full size.

<a href="docs/images/database-schema.png">
  <img src="docs/images/database-schema.png" alt="SQL Server database tables, columns and relationships" width="1000">
</a>

**[Open full-size database diagram](docs/images/database-schema.png)**

[Schema details and notation](docs/database-schema.md)

### Queries and background processing

Question previews show up to three answers per question. The database query handles sorting and the three-answer limit.

A seller discount has a start and end date. The store checks these dates when it reads prices. If two discounts match, it uses the higher one.

## API explorer

**[Open live Swagger UI](https://amzn-backend.azurewebsites.net/swagger)** to explore the endpoints. It supports authenticated requests through its **Authorize** dialog.

Click a preview or its **Open full size** link to read the endpoint list.

<table>
  <tr>
    <th width="33%">Products and community</th>
    <th width="33%">Authentication and management</th>
    <th width="33%">Cart and orders</th>
  </tr>
  <tr>
    <td valign="top">
      <a href="docs/images/swagger-products.png"><img src="docs/images/swagger-products.png" alt="Product catalog, reviews, questions and search endpoints" width="280"></a><br>
      <a href="docs/images/swagger-products.png">Open full size</a>
    </td>
    <td valign="top">
      <a href="docs/images/swagger-auth-management.png"><img src="docs/images/swagger-auth-management.png" alt="Authentication and catalog management endpoints" width="280"></a><br>
      <a href="docs/images/swagger-auth-management.png">Open full size</a>
    </td>
    <td valign="top">
      <a href="docs/images/swagger-cart-orders.png"><img src="docs/images/swagger-cart-orders.png" alt="Cart, categories, homepage and order endpoints" width="280"></a><br>
      <a href="docs/images/swagger-cart-orders.png">Open full size</a>
    </td>
  </tr>
</table>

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

See [deployment checks](docs/deployment-checks.md) for the manual IP and rate-limit check after publishing.

## Running locally

### Prerequisites

- .NET 9 SDK
- SQL Server, or SQL Server Express LocalDB on Windows
- Entity Framework Core CLI tools matching the project's EF Core version
- An Azure Storage account to enable image uploads (optional for browsing the application)

If the EF Core CLI is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 9.0.12
```

### 1. Configure the application

Create `appsettings-Secrets.json` in the project root:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=AMZN_DB;Trusted_Connection=True;TrustServerCertificate=True;",
    "AzureStorage": ""
  },
  "Jwt": {
    "Key": "<Base64-encoded random signing key>",
    "Issuer": "AMZN",
    "Audience": "AMZN.Client",
    "ExpiresMinutes": 30,
    "RefreshDays": 7
  }
}
```

The SQL Server connection string above uses Windows LocalDB. Replace it with your own connection string if using another SQL Server instance.

`Jwt:Key` must contain at least 32 random bytes encoded as Base64. Generate a key in PowerShell:

```powershell
$keyBytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($keyBytes)
[Convert]::ToBase64String($keyBytes)
$rng.Dispose()
```

Copy the generated value into `Jwt:Key`.

`appsettings-Secrets.json` is excluded from Git. Keep credentials and signing keys out of committed configuration files.

### 2. Restore dependencies and apply migrations

Run from the project root:

```powershell
dotnet restore
dotnet ef database update
```

### 3. Start the application

Open `AMZN.sln` in Visual Studio, select the `https` profile and run the project.

Or run it from the terminal:

```powershell
dotnet run --launch-profile https
```

If the browser warns about the local HTTPS certificate, trust the development certificate once:

```powershell
dotnet dev-certs https --trust
```

Local URLs:

- [MVC interface](https://localhost:7202/)
- [Swagger UI](https://localhost:7202/swagger)
- [OpenAPI document](https://localhost:7202/swagger/v1/swagger.json)

Swagger and the API documentation links are controlled by `Swagger:Enabled` in the application settings.

### 4. Enable image uploads

To enable uploads, set `ConnectionStrings:AzureStorage` to your Azure Storage connection string and restart the application. The `amzn-storage` container is created automatically on the first image upload if it does not already exist.

Catalog images use public blob URLs. The storage account must allow anonymous blob access. If you use an existing container, enable public read access for its blobs.

Image uploads have a shared allowance of 500 MB per UTC calendar month by default. Existing images stay available when the limit is reached. Use `ImageUploads:MonthlyLimitMiB` to change the allowance, or set `ImageUploads:Enabled` to `false` to pause new uploads.

You can leave `AzureStorage` empty to explore the API and MVC pages without image uploads. If you try to upload an image, the app shows an error message. Browsing product lists does not require a server-side connection to Blob Storage.

### 5. Explore the project

For API access, register through `POST /api/auth/register` or sign in through `POST /api/auth/login`. Copy the returned `accessToken` into the Swagger **Authorize** dialog.

For a local management demo, create an account at `/Admin/SignUp`, select the `Admin` role, and sign in through the MVC interface. Create categories and brands before adding products. Creating categories and products with images requires configured Blob Storage.

A new database starts without catalog data. Use test account and payment details when trying the demo features.

#### Products appear in the catalog but not on the storefront home page

`GET /api/home` can return **200 OK with empty lists** even when the catalog has products.
Home page collections require stock above zero, at least one rating and an average rating
**strictly above 2.5 out of 5**. An average of 2.5 does not qualify.
**Under $20** also requires a price of $20 or less after discounts.

To check this on a fresh database:

1. Add a product with stock above zero. Find its ID in `GET /api/products`.
2. In Swagger, sign in as a different user and use **Authorize** with their access token.
   Sellers cannot rate their own products.
3. Send `PUT /api/products/{productId}/rating` with `{ "rating": 4 }`.
4. Check `GET /api/home` again. A cached response may take up to 15 seconds to change.

This rule applies to the storefront, not the admin dashboard.
