(() => {
    const overview = document.querySelector("[data-summary-url]");
    if (!overview?.dataset.summaryUrl) {
        return;
    }

    const message = overview.querySelector("[data-stock-message]");
    const retry = overview.querySelector("[data-summary-retry]");
    const table = overview.querySelector("[data-stock-table]");
    const items = overview.querySelector("[data-stock-items]");
    const template = overview.querySelector("[data-stock-row]");
    const restockCount = overview.querySelector("[data-restock-count]");
    const numberFormat = new Intl.NumberFormat("en-US");

    function showMetrics(summary) {
        overview.querySelector('[data-metric="productCount"]').textContent = numberFormat.format(summary.productCount);
        restockCount.hidden = summary.restockCount === 0;
        restockCount.textContent = summary.restockCount === 1
            ? "1 needs restock"
            : `${numberFormat.format(summary.restockCount)} need restock`;

        if (summary.catalog) {
            for (const key of ["brandCount", "categoryCount", "promotionCount"]) {
                const metric = overview.querySelector(`[data-metric="${key}"]`);
                if (metric) {
                    metric.textContent = numberFormat.format(summary.catalog[key]);
                }
            }
        }
    }

    function makeRow(product) {
        const row = template.content.cloneNode(true);
        row.querySelector("[data-stock-title]").textContent = product.title;
        row.querySelector("[data-stock-quantity]").textContent = numberFormat.format(product.stockQuantity);
        const badge = row.querySelector("[data-stock-badge]");
        const outOfStock = product.stockQuantity === 0;
        badge.textContent = outOfStock ? "Out of stock" : "Low stock";
        badge.classList.toggle("dashboard-stock__badge--empty", outOfStock);

        // Use the existing editor rather than adding a second way to save stock.
        const link = row.querySelector("[data-stock-edit]");
        link.href = overview.dataset.editUrl.replace("00000000-0000-0000-0000-000000000000", encodeURIComponent(product.id))
            + "#Form_StockQuantity";
        link.setAttribute("aria-label", `Restock ${product.title}`);
        return row;
    }

    async function loadSummary() {
        retry.hidden = true;
        message.textContent = "Loading products…";
        message.hidden = false;
        table.hidden = true;

        try {
            const response = await fetch(overview.dataset.summaryUrl, { cache: "no-store" });
            if (!response.ok) {
                throw new Error("Dashboard summary unavailable.");
            }

            const summary = await response.json();
            showMetrics(summary);
            if (summary.stockItems.length === 0) {
                message.textContent = summary.productCount === 0 ? "No products yet." : "No products need restock.";
                return;
            }

            items.replaceChildren(...summary.stockItems.map(makeRow));
            table.hidden = false;
            message.hidden = true;
        } catch {
            message.textContent = "Could not load the dashboard.";
            retry.hidden = false;
        }
    }

    retry.addEventListener("click", loadSummary);
    loadSummary();
})();
