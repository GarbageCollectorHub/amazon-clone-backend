$(function () {
    document.querySelectorAll(".credential-editor").forEach(modal => {
        const form = modal.querySelector("form");
        modal.addEventListener("shown.bs.modal", () => {
            const field = form.querySelector(".input-validation-error") || form.querySelector(".form-control");
            field.focus();
        });
        modal.addEventListener("hidden.bs.modal", () => {
            // Bootstrap скрывает окно, но оставляет введённый пароль в поле.
            form.querySelectorAll(".form-control").forEach(field => field.value = "");
            $(form).validate().resetForm();
            form.querySelectorAll("[data-valmsg-for]").forEach(span => span.replaceChildren());
        });
        if (modal.dataset.open === "True") bootstrap.Modal.getOrCreateInstance(modal).show();
    });

    const editor = document.getElementById("profileEditor");
    const form = editor.querySelector("form");
    const input = form.querySelector("input[type=tel]");
    const savedPhone = document.getElementById("profilePhone");
    const savedNumber = savedPhone.dataset.number || "";
    const reopen = editor.dataset.open === "True";
    const enteredNumber = input.value;

    editor.addEventListener("hidden.bs.modal", () => {
        // После отклонённого POST reset() вернул бы ошибочные значения, а не данные профиля.
        form.querySelectorAll("[data-saved]").forEach(field => field.value = field.dataset.saved);
        input.value = savedNumber;
        $(form).validate().resetForm();
        form.querySelectorAll("[data-valmsg-for]").forEach(span => span.replaceChildren());
    });

    if (window.intlTelInput) {
        const phone = intlTelInput(input, {
            initialCountry: "ua",
            countryOrder: ["ua", "pl", "de", "gb", "us"],
            separateDialCode: true,
            useFullscreenPopup: false,
            i18n: { searchPlaceholder: "Search country or code" },
            validationNumberTypes: null
        });

        function resetPhone(number) {
            if (!number) phone.setCountry("ua");
            phone.setNumber(number);
        }

        // Карточка показывает сохранённый номер, даже если сервер вернул форму с ошибкой.
        resetPhone(savedNumber);
        const country = phone.getSelectedCountryData();
        if (savedNumber && country.iso2) {
            const flag = document.createElement("span");
            flag.className = "iti__flag iti__" + country.iso2;
            flag.setAttribute("aria-hidden", "true");
            savedPhone.textContent = phone.getNumber(intlTelInput.utils.numberFormat.INTERNATIONAL) || savedNumber;
            savedPhone.prepend(flag);
        }
        if (reopen) resetPhone(enteredNumber);

        editor.addEventListener("hidden.bs.modal", () => resetPhone(savedNumber));

        // Лимит и шаблон DTO относятся к полному номеру, а не к тексту с пробелами в поле.
        input.removeAttribute("maxlength");
        $.validator.addMethod("profilePhone", () => !input.value.trim() || phone.isValidNumber(),
            "Enter a valid phone number.");
        $(input).rules("add", { profilePhone: true });
        input.addEventListener("countrychange", () => {
            if (input.value.trim()) $(input).valid();
        });

        // В поле виден местный номер. В форму отправляем номер с кодом страны без пробелов.
        form.addEventListener("formdata", event => {
            event.formData.set(input.name, input.value.trim() ? phone.getNumber() : "");
        });
    }

    editor.addEventListener("shown.bs.modal", () => {
        const target = form.querySelector(".input-validation-error") || form.querySelector("input.form-control");
        target.focus();
    });
    if (reopen) bootstrap.Modal.getOrCreateInstance(editor).show();
});
