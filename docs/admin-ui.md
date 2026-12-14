# Seller and admin panel

[AMZN](../README.md) · [Open the demo](https://amzn-backend.azurewebsites.net/) · [Storefront gallery](storefront.md)

[Sign in](#sign-in) · [Dashboard](#dashboard) · [Products](#product-listings) · [Editor](#product-editor) · [Discounts](#discounts) · [Brands](#brands) · [Categories](#categories) · [Mobile](#mobile-layouts)

## Sign in

Choose **Sign in with a demo account** to try the panel without registering. This opens **My products**. The API and database have separate status indicators at the bottom of the sign-in page.

![Sign-in page with demo access and system status](images/admin-guest-dashboard.png)

## Dashboard

Select **Dashboard** to see which listings need attention. **Restock** opens the editor at the stock field. Admins also see totals for brands and categories.

![Dashboard with inventory counts and out-of-stock products](images/admin-dashboard-dark.png)

## Product listings

Search by title with **Enter** or **Search**. Category, brand, stock and sort controls update the results as soon as you change them. Each page shows up to 20 listings.

![My products sorted by price, highest first](images/admin-products.png)

<details>
<summary>No results and delete confirmation</summary>

**Clear filters** brings back the full list. Before deletion, the dialog names the product so you can check your choice.

![Search with no matches](images/admin-search-empty.png)

![Product deletion confirmation](images/admin-delete-confirmation.png)

</details>

## Product editor

Edit price and stock alongside the main photo. Drag gallery images to change their order or remove one before saving.

![iPad Mini listing with four gallery photos and a separate cover image](images/admin-product-edit.png)

<details>
<summary>Gallery changes and form validation</summary>

Removing a gallery photo updates the preview and image count before you save. The main photo stays in place.

![Gallery preview after removing one photo](images/admin-gallery-preview.png)

A negative price or stock count shows a message next to the field.

![Inline validation for price and stock](images/admin-form-validation.png)

</details>

## Discounts

Choose a product or a category from your own listings. The end date includes the whole day in UTC. Use the status filters to edit a scheduled discount or end an active one.

![Product and category discounts with dates and status filters](images/admin-discounts.png)

Select **Scheduled** and open **Edit** to check the dates and preview the new price before saving.

![Scheduled discounts and edit actions](images/admin-discounts-scheduled.png)

![Discount editor with a product and price preview](images/admin-discount-editor.png)

## Brands

Admins can search by name, sort the list and filter by **In use** or **Unused**. Select a product count to see the linked products across sellers. Renaming a brand affects every linked product. Only unused brands can be deleted.

![Brand directory with product counts and edit actions](images/admin-brands.png)

<details>
<summary>View products linked to a brand</summary>

![Products linked to Apple inside the Brands dialog](images/admin-brand-products.png)

</details>

## Categories

Click a parent category's name or photo to expand or collapse its branch. The table shows how products are grouped without opening each category.

![Category tree with photos, subcategories and product counts](images/admin-categories.png)

## Mobile layouts

On a narrow screen, swipe across the table to reach the row actions. The navigation drawer keeps store tools separate from admin controls.

<p>
  <img src="images/admin-mobile-catalog.png" width="42%" alt="Mobile inventory and filters">
  <img src="images/admin-mobile-navigation.png" width="42%" alt="Store and admin navigation on mobile">
</p>

[Back to AMZN](../README.md) · Sample data and images include products from [DummyJSON](https://dummyjson.com/docs/products).
