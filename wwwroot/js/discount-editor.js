const editor = document.querySelector('[data-discount-editor]');
if (editor) {
    const scope = editor.querySelector('[data-discount-scope]');
    const search = editor.querySelector('[data-discount-search]');
    const product = editor.querySelector('[data-discount-product-select]');
    const category = editor.querySelector('[data-discount-category-select]');
    const percent = editor.querySelector('[data-discount-percent]');
    const preview = editor.querySelector('[data-discount-preview]');
    const options = Array.from(product.options);
    const dollars = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });

    function showPreview() {
        const forCategory = scope.value === 'True';
        product.closest('[data-discount-product]').hidden = forCategory;
        category.closest('[data-discount-category]').hidden = !forCategory;
        const count = Number(category.selectedOptions[0]?.dataset.products);
        const price = Number(product.selectedOptions[0]?.dataset.price);
        const amount = percent.valueAsNumber;
        if (forCategory) {
            preview.textContent = count ? `Applies to ${count} of your products.` : '';
        } else if (Number.isFinite(price) && percent.validity.valid && Number.isFinite(amount)) {
            // Use integer cents so the preview rounds a half cent the same way as checkout.
            const finalPrice = Math.floor((Math.round(price * 100) * (100 - amount) + 50) / 100) / 100;
            preview.textContent = `Price with this discount: ${dollars.format(price)} → ${dollars.format(finalPrice)}`;
        } else {
            preview.textContent = '';
        }
    }

    search.addEventListener('input', () => {
        const selected = product.value;
        const query = search.value.trim().toLowerCase();
        product.replaceChildren(...options.filter(option =>
            !option.value || option.value === selected || option.text.toLowerCase().includes(query)));
        product.value = selected;
        showPreview();
    });
    editor.addEventListener('input', showPreview);
    editor.addEventListener('change', showPreview);

    showPreview();
}
