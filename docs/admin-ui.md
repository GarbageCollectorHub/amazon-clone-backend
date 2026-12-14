# Admin UI gallery

[Back to the project README](../README.md)

The MVC interface supports catalog management on desktop and mobile screens. These screenshots use a local demo catalog and show both light and dark themes.

**Browse the interface:** [Guest dashboard](#guest-dashboard) · [Dashboard](#dashboard) · [Product listings](#product-listings) · [Product editor](#product-editor)

**Explore scenarios:** [Image previews](#image-previews) · [Form validation](#form-validation) · [Delete confirmation](#delete-confirmation) · [Empty search](#empty-search) · [Mobile layouts](#mobile-layouts)

Click any screenshot to open the original image at full size.

## Guest dashboard

Sign in or create an account to manage products. System status shows whether the database is ready, and Open Swagger opens the API documentation.

<a href="images/admin-guest-dashboard.png"><img src="images/admin-guest-dashboard.png" alt="Guest dashboard with sign-in and registration, product shortcuts, and the database marked Ready" width="1000"></a>

[Open full-size guest dashboard](images/admin-guest-dashboard.png)

## Dashboard

After sign-in, sellers can see their product count and what needs restocking. Admins also see counts for brands, categories and discounts.

<a href="images/admin-dashboard-dark.png"><img src="images/admin-dashboard-dark.png" alt="Signed-in admin dashboard with catalog counts, low-stock products and Restock actions" width="1000"></a>

[Open full-size dashboard](images/admin-dashboard-dark.png)

## Product listings

Sellers can search by title and filter by category, brand or stock. Filters and sorting apply when selected; title search runs when you click Search or press Enter. Each page shows up to 20 products. Restock opens the product editor at the stock field.

<a href="images/admin-products.png"><img src="images/admin-products.png" alt="Light My products page with grouped search and stock controls, categories, prices and Restock actions" width="1000"></a>

[Open full-size product listings](images/admin-products.png)

## Product editor

The editor groups product details and gallery images on the left, with pricing, stock and the primary image on the right. Save and cancel buttons are at the end of the form.

<a href="images/admin-product-edit.png"><img src="images/admin-product-edit.png" alt="Dark product editor showing product details, pricing, stock and distinct gallery images" width="1000"></a>

[Open full-size product editor](images/admin-product-edit.png)

## Brands

Admins can search brands by name, sort them and filter by **In use** or **Unused**.
Select a product count to see products from all sellers linked to the brand.
Add and edit open in a dialog. Renaming a brand changes its name for every linked product.
Only brands with no products can be deleted.

## Discounts

Open **Store → Discounts** to create a discount for one of your products or for your products
in a category. Choose a product or category from the list, then set the percent and dates.
The table filters by status. You can edit scheduled discounts and end active discounts.

## Image previews

A new image appears in the gallery before saving. Existing images can be reordered or removed from the form. The primary image has its own preview and a button to replace it.

<a href="images/admin-gallery-preview.png"><img src="images/admin-gallery-preview.png" alt="Gallery editing with two existing iPad Mini photos and one newly selected photo" width="1000"></a>

[Open full-size image preview](images/admin-gallery-preview.png)

## Form validation

The form shows errors next to the fields that need to be fixed. In this example, price and stock must be zero or more.

<a href="images/admin-form-validation.png"><img src="images/admin-form-validation.png" alt="Create product form with inline errors for a negative price and stock quantity" width="1000"></a>

[Open full-size validation example](images/admin-form-validation.png)

## Delete confirmation

The dialog shows the product name and warns that deletion is permanent. The user can cancel without changing the catalog.

<a href="images/admin-delete-confirmation.png"><img src="images/admin-delete-confirmation.png" alt="Confirmation dialog asking whether to permanently delete iPad Mini 2021 Starlight" width="1000"></a>

[Open full-size confirmation dialog](images/admin-delete-confirmation.png)

## Empty search

If no products match, Clear filters resets the search and filters. The toolbar stays visible so you can also change just one filter.

<a href="images/admin-search-empty.png"><img src="images/admin-search-empty.png" alt="No matching products with the filter toolbar and a Clear filters button" width="1000"></a>

[Open full-size empty search state](images/admin-search-empty.png)

## Mobile layouts

On mobile, search and filters wrap onto shorter rows. Swipe the product table to see prices, stock and actions. The navigation drawer groups links under Store and Admin.

<table>
  <tr>
    <th width="50%">Product catalog</th>
    <th width="50%">Navigation drawer</th>
  </tr>
  <tr>
    <td align="center" valign="top">
      <a href="images/admin-mobile-catalog.png"><img src="images/admin-mobile-catalog.png" alt="Mobile My products with the search field, stock selector and product photos" width="280"></a><br>
      <a href="images/admin-mobile-catalog.png">Open full-size mobile catalog</a>
    </td>
    <td align="center" valign="top">
      <a href="images/admin-mobile-navigation.png"><img src="images/admin-mobile-navigation.png" alt="Mobile navigation drawer with Store and Admin groups and My products selected" width="280"></a><br>
      <a href="images/admin-mobile-navigation.png">Open full-size navigation drawer</a>
    </td>
  </tr>
</table>

---

[Back to the project README](../README.md) · [Back to gallery navigation](#admin-ui-gallery)

Sample product data and images: [DummyJSON](https://dummyjson.com/docs/products).
