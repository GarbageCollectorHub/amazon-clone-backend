document.addEventListener("DOMContentLoaded", () => {
    const editor = document.getElementById("brandEditor");
    const form = editor.querySelector("form");
    const name = document.getElementById("brandName");

    editor.addEventListener("show.bs.modal", event => {
        const trigger = event.relatedTarget;
        // При ошибке сервер уже вернул введённое имя и адрес формы.
        if (!trigger) return;

        const editing = trigger.hasAttribute("data-name");
        form.action = trigger.dataset.url;
        name.value = trigger.dataset.name ?? "";
        document.getElementById("brandHeading").textContent = editing ? "Edit brand" : "Add brand";
        form.querySelector("[type=submit]").textContent = editing ? "Save changes" : "Add brand";
        document.getElementById("brandError").replaceChildren();
    });
    editor.addEventListener("shown.bs.modal", () => name.focus());
    if (editor.dataset.open === "True") {
        bootstrap.Modal.getOrCreateInstance(editor).show();
    }

    const products = document.getElementById("brandProducts");
    const body = products.querySelector(".modal-body");
    let url;
    let request;

    async function load(page) {
        // Ответ предыдущего бренда не должен заменить список в новом окне.
        request?.abort();
        request = new AbortController();
        const { signal } = request;
        url.searchParams.set("page", page);
        body.textContent = "Loading products…";
        try {
            const response = await fetch(url, { signal });
            if (!response.ok || response.redirected) throw new Error();
            const template = document.createElement("template");
            template.innerHTML = await response.text();
            const list = template.content.querySelector(".brand-products");
            if (!list) throw new Error();
            if (signal.aborted) return;
            body.replaceChildren(list);
            body.scrollTop = 0;
        } catch {
            if (signal.aborted) return;
            body.textContent = "Could not load products. ";
            const retry = document.createElement("button");
            retry.className = "action-button action-button--secondary";
            retry.dataset.page = page;
            retry.textContent = "Try again";
            body.append(retry);
        }
    }

    products.addEventListener("show.bs.modal", event => {
        const trigger = event.relatedTarget;
        url = new URL(trigger.dataset.url, document.baseURI);
        document.getElementById("productsHeading").textContent = trigger.dataset.name + " products";
        load(1);
    });
    products.addEventListener("hide.bs.modal", () => request?.abort());
    body.addEventListener("click", event => {
        const button = event.target.closest("[data-page]");
        if (button) load(button.dataset.page);
    });
});
