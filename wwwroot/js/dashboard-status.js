(() => {
    const panel = document.querySelector("[data-status-url]");
    if (!panel?.dataset.statusUrl) {
        return;
    }

    const database = panel.querySelector("[data-database-state]");
    const retry = panel.querySelector("[data-status-retry]");

    function showState(state, label) {
        database.dataset.state = state;
        database.textContent = label;
        retry.hidden = state !== "unavailable";
    }

    async function checkDatabase() {
        showState("connecting", "Connecting…");

        try {
            const response = await fetch(panel.dataset.statusUrl, { cache: "no-store" });
            if (response.status === 204) {
                showState("ready", "Ready");
                return;
            }
        } catch {
            // A network failure should offer the same retry as an unavailable database.
        }

        showState("unavailable", "Can't connect");
    }

    retry.addEventListener("click", checkDatabase);
    // Start the connection after the page loads so visitors don't wait twice.
    checkDatabase();
})();
