(() => {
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
})();
