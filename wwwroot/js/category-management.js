const categoryTree = document.querySelector("[data-category-tree]");

if (categoryTree) {
    const rows = [...categoryTree.rows];
    const rowsById = new Map(rows.map(row => [row.dataset.categoryId, row]));
    const childIdsByParent = new Map();
    for (const row of rows) {
        const parentId = row.dataset.parentId;
        if (!parentId) continue;

        if (!childIdsByParent.has(parentId)) {
            childIdsByParent.set(parentId, []);
        }
        childIdsByParent.get(parentId).push(row.id);
    }

    for (const row of rows) {
        const toggle = row.querySelector("[data-category-toggle]");
        const childIds = childIdsByParent.get(row.dataset.categoryId);
        if (!toggle || !childIds) continue;

        toggle.disabled = false;
        toggle.setAttribute("aria-controls", childIds.join(" "));

        toggle.addEventListener("click", function () {
            const expanded = toggle.getAttribute("aria-expanded") === "true";
            toggle.setAttribute("aria-expanded", String(!expanded));

            // Сервер отдаёт родителей перед потомками. Одного прохода хватает, чтобы скрыть всю ветку,
            // а при раскрытии сохранить предыдущее состояние вложенных переключателей.
            for (const child of rows) {
                const parent = rowsById.get(child.dataset.parentId);
                child.hidden = Boolean(parent && (parent.hidden ||
                    parent.querySelector("[data-category-toggle]")?.getAttribute("aria-expanded") === "false"));
            }
        });
    }
}
