

document.addEventListener("DOMContentLoaded", function () {
    const filtersForm = document.querySelector(".products-filters");
    filtersForm?.addEventListener("change", function (event) {
        // Search text is submitted explicitly, so typing never reloads the page.
        if (event.target.matches("select, input[name='stock']")) {
            filtersForm.requestSubmit();
        }
    });

    const modalElement = document.getElementById("deleteConfirmModal");
    if (!modalElement) {
        return;
    }

    const deleteForm = document.getElementById("deleteConfirmForm");
    const deleteNameElement = modalElement.querySelector(".js-delete-entity-name");
    const modalTitleElement = document.getElementById("deleteConfirmModalLabel");
    const confirmMessage = modalElement.querySelector(".js-delete-confirm-message");
    const blockMessage = modalElement.querySelector(".js-delete-block-reason");
    const dismissButton = modalElement.querySelector(".js-delete-dismiss");

    modalElement.addEventListener("show.bs.modal", function (event) {
        const triggerButton = event.relatedTarget;
        if (!triggerButton || !deleteForm || !deleteNameElement || !modalTitleElement ||
            !confirmMessage || !blockMessage || !dismissButton) {
            return;
        }

        const deleteUrl = triggerButton.getAttribute("data-delete-url");
        const entityName = triggerButton.getAttribute("data-entity-name");
        const entityLabel = triggerButton.getAttribute("data-entity-label");

        const safeEntityLabel = entityLabel && entityLabel.trim() !== ""
            ? entityLabel.trim().toLowerCase()
            : "item";

        const reason = triggerButton.getAttribute("data-delete-block-reason");
        deleteForm.hidden = Boolean(reason);
        confirmMessage.hidden = Boolean(reason);
        blockMessage.hidden = !reason;
        blockMessage.textContent = reason || "";
        dismissButton.textContent = reason ? "Close" : "Cancel";
        if (!reason) deleteForm.action = deleteUrl || "";
        deleteNameElement.textContent = entityName || `this ${safeEntityLabel}`;
        modalTitleElement.textContent = reason ? `Can't delete ${safeEntityLabel}` : `Delete ${safeEntityLabel}`;
    });

    modalElement.addEventListener("hidden.bs.modal", function () {
        if (deleteForm) {
            deleteForm.removeAttribute("action");
        }

        if (deleteNameElement) {
            deleteNameElement.textContent = "this item";
        }

        if (modalTitleElement) {
            modalTitleElement.textContent = "Delete item";
        }
    });
});
