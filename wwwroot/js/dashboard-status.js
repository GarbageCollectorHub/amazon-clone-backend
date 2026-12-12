(() => {
    const panel = document.querySelector("[data-status-url]");
    if (!panel?.dataset.statusUrl) {
        return;
    }

    const database = panel.querySelector("[data-database-state]");
    const retry = panel.querySelector("[data-status-retry]");
    const databaseHelp = panel.querySelector("[data-database-help]");
    const helpButton = databaseHelp.querySelector("button");
    const demoForm = document.getElementById("demo-login-form");
    const demoButton = demoForm.querySelector('button[type="submit"]');
    const demoLabel = demoButton.querySelector(".auth-submit__label");
    const signInLabel = demoLabel.textContent;

    demoForm.addEventListener("submit", event => {
        if (demoButton.disabled) {
            event.preventDefault();
            return;
        }

        demoButton.disabled = true;
        demoButton.classList.add("is-loading");
        demoLabel.textContent = "Signing in…";
    });
    window.addEventListener("pageshow", () => {
        demoButton.disabled = false;
        demoButton.classList.remove("is-loading");
        demoLabel.textContent = signInLabel;
    });

    function resetTooltipDismissal() {
        databaseHelp.removeAttribute("data-dismissed");
    }

    databaseHelp.addEventListener("pointerenter", resetTooltipDismissal);
    helpButton.addEventListener("focus", resetTooltipDismissal);
    helpButton.addEventListener("click", (event) => {
        if (event.pointerType === "touch" || event.pointerType === "pen") {
            databaseHelp.toggleAttribute("data-touch-open");
        }
    });
    document.addEventListener("pointerdown", (event) => {
        if (!databaseHelp.contains(event.target)) {
            databaseHelp.removeAttribute("data-touch-open");
        }
    });
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            databaseHelp.setAttribute("data-dismissed", "");
            databaseHelp.removeAttribute("data-touch-open");
        }
    });

    function showState(state, label, retryAfterSeconds = 0) {
        database.dataset.state = state;
        database.textContent = label;
        retry.hidden = state !== "unavailable" || retryAfterSeconds > 0;

        if (state === "unavailable" && retryAfterSeconds > 0) {
            // The timer only shows the button. The next check starts on click.
            window.setTimeout(() => {
                retry.hidden = false;
            }, retryAfterSeconds * 1000);
        }
    }

    async function checkDatabase() {
        showState("connecting", "Connecting…");

        let retryAfterSeconds = 0;
        try {
            const response = await fetch(panel.dataset.statusUrl, { cache: "no-store" });
            if (response.status === 204) {
                showState("ready", "Online");
                return;
            }
            if (response.status === 503) {
                const delay = Number(response.headers.get("Retry-After"));
                if (Number.isSafeInteger(delay) && delay > 0) {
                    retryAfterSeconds = delay;
                }
            }
        } catch {
            // A network failure should offer the same retry as an unavailable database.
        }

        showState("unavailable", "Can't connect", retryAfterSeconds);
    }

    retry.addEventListener("click", checkDatabase);
    // Start the connection after the page loads so visitors don't wait twice.
    checkDatabase();
})();
