# Run AMZN locally

[Back to AMZN](../README.md)

## Prerequisites

- .NET 9 SDK
- SQL Server, or SQL Server Express LocalDB on Windows
- Entity Framework Core CLI tools matching the project's EF Core version
- An Azure Storage account to enable image uploads (optional for browsing the application)

If the EF Core CLI is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 9.0.12
```

## 1. Configure the application

Copy [the example](../appsettings-Secrets.example.json) in the project root.
Skip this step if you already have a local file:

```powershell
Copy-Item appsettings-Secrets.example.json appsettings-Secrets.json
```

Edit only `appsettings-Secrets.json`. The example uses Windows LocalDB. Replace the connection string if using another SQL Server instance.

`Jwt:Key` must contain at least 32 random bytes encoded as Base64. Generate a key in PowerShell:

```powershell
$keyBytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($keyBytes)
[Convert]::ToBase64String($keyBytes)
$rng.Dispose()
```

Copy the generated value into `Jwt:Key`.

`appsettings-Secrets.json` is excluded from Git and Publish. Never put real credentials in the example.

### Optional demo sign-in

The demo button signs in as the single account identified by `DemoAccount.UserId` in
[DemoAccount.cs](../Security/DemoAccount.cs). It has admin access in the public demo.
No password or environment variables are needed for this button.
A fresh database has no matching account. Use normal registration instead.
Never use the shared demo database or one-click access for real customer data.

## 2. Restore dependencies and apply migrations

Run from the project root:

```powershell
dotnet restore AMZN.sln
dotnet ef database update
```

## 3. Start the application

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

## 4. Enable image uploads

To enable uploads, set `ConnectionStrings:AzureStorage` to your Azure Storage connection string and restart the application. The `amzn-storage` container is created automatically on the first image upload if it does not already exist.

Catalog images use public blob URLs. The storage account must allow anonymous blob access. If you use an existing container, enable public read access for its blobs.

Image uploads have a shared allowance of 500 MB per UTC calendar month by default. Existing images stay available when the limit is reached. Use `ImageUploads:MonthlyLimitMiB` to change the allowance, or set `ImageUploads:Enabled` to `false` to pause new uploads.

You can leave `AzureStorage` empty to explore the API and MVC pages without image uploads. If you try to upload an image, the app shows an error message. Browsing product lists does not require a server-side connection to Blob Storage.

## 5. Explore the project

For API access, register through `POST /api/auth/register` or sign in through `POST /api/auth/login`. Copy the returned `accessToken` into the Swagger **Authorize** dialog.

For a local management demo, create an account at `/Admin/SignUp`, select the `Admin` role, and sign in through the MVC interface. Create categories and brands before adding products. Creating categories and products with images requires configured Blob Storage.

A new database starts without catalog data. Use test account and payment details when trying the demo features.

### Products appear in the catalog but not on the storefront home page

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
