(function () {
    const password = document.getElementById("auth-password");
    const toggle = document.querySelector(".auth-password__toggle");
    if (password && toggle) {
        function setPasswordVisible(visible) {
            password.type = visible ? "text" : "password";
            toggle.setAttribute("aria-pressed", String(visible));
        }
        toggle.hidden = false;
        toggle.addEventListener("click", () => setPasswordVisible(password.type === "password"));
        document.getElementById("authModal").addEventListener("hide.bs.modal", () => setPasswordVisible(false));
    }

    const sidebarSignIn = document.getElementById("sidebar-sign-in");
    sidebarSignIn?.addEventListener("click", function () {
        const sidebar = document.getElementById("adminSidebar");
        const modal = document.getElementById("authModal");
        const drawer = bootstrap.Offcanvas.getInstance(sidebar);
        const signIn = bootstrap.Modal.getOrCreateInstance(modal);

        if (drawer && sidebar.classList.contains("show")) {
            // Close the mobile menu before opening sign-in so the two dialogs don't compete for focus.
            sidebar.addEventListener("hidden.bs.offcanvas", () => signIn.show(), { once: true });
            drawer.hide();
            modal.addEventListener("hidden.bs.modal", () => document.querySelector(".menu-button")?.focus(), { once: true });
        } else {
            signIn.show();
            modal.addEventListener("hidden.bs.modal", () => sidebarSignIn.focus(), { once: true });
        }
    });

    const placeholder = document.body.dataset.imagePlaceholder;
    function usePlaceholder(image) {
        if (image.hasAttribute("data-hide-on-image-error")) {
            image.hidden = true;
            return;
        }
        if (!placeholder || image.dataset.fallbackApplied === "true") return;
        image.dataset.fallbackApplied = "true";
        image.src = placeholder;
    }
    document.addEventListener("error", function (event) {
        if (event.target instanceof HTMLImageElement) usePlaceholder(event.target);
    }, true);
    document.querySelectorAll("img").forEach(function (image) {
        if (image.complete && image.naturalWidth === 0) usePlaceholder(image);
    });

    document.querySelectorAll(".js-primary-image-input").forEach(function (input) {
        const maxFileBytes = Number(input.dataset.maxFileBytes);
        const panel = input.closest(".primary-image-panel");
        const preview = panel.querySelector(".js-primary-image-preview");
        const fileName = panel.querySelector(".js-primary-image-name");
        const originalSource = preview.src;
        const originalAlt = preview.alt;
        let previewUrl;
        function resetPreview() {
            if (previewUrl) URL.revokeObjectURL(previewUrl);
            previewUrl = null;
            delete preview.dataset.fallbackApplied;
            preview.src = originalSource;
            preview.alt = originalAlt;
        }
        input.addEventListener("change", function () {
            const file = input.files[0];
            if (!file) {
                resetPreview();
                fileName.textContent = "";
                return;
            }
            const valid = /\.(jpe?g|png|webp)$/i.test(file.name)
                && (!file.type || ["image/jpeg", "image/png", "image/webp"].includes(file.type.toLowerCase()))
                && file.size > 0 && file.size <= maxFileBytes;
            if (!valid) {
                fileName.textContent = `Choose a JPG, PNG or WebP image up to ${maxFileBytes / (1024 * 1024)} MiB.`;
                fileName.classList.add("text-danger");
                input.value = "";
                resetPreview();
                return;
            }
            input.setCustomValidity("");
            fileName.classList.remove("text-danger");
            if (previewUrl) URL.revokeObjectURL(previewUrl);
            previewUrl = URL.createObjectURL(file);
            delete preview.dataset.fallbackApplied;
            preview.src = previewUrl;
            preview.alt = "Selected primary image preview";
            fileName.textContent = file.name;
        });
        window.addEventListener("pagehide", function () { if (previewUrl) URL.revokeObjectURL(previewUrl); });
    });
})();
