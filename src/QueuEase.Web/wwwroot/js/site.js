// Small helpers used by several pages. Every helper is switched on by a data-* attribute in the HTML,
// so a page without that attribute is not affected. The pages also work without JavaScript.

document.addEventListener("DOMContentLoaded", () => {
    // <button data-password-toggle="Password">: shows or hides the password in the field with that id.
    document.querySelectorAll("[data-password-toggle]").forEach(button => {
        const input = document.getElementById(button.dataset.passwordToggle);
        button.hidden = false;
        button.addEventListener("click", () => {
            const show = input.type === "password";
            input.type = show ? "text" : "password";
            button.textContent = show ? "Скрий" : "Покажи";
            button.setAttribute("aria-pressed", String(show));
        });
    });

    // <button data-copy="text">: copies the text.
    document.querySelectorAll("[data-copy]").forEach(button => {
        button.addEventListener("click", async () => {
            await navigator.clipboard.writeText(button.dataset.copy);
            button.textContent = "Копирано";
        });
    });

    // <span data-clock>: the current time (and date with data-clock="date"), updated every second.
    const clocks = document.querySelectorAll("[data-clock]");
    if (clocks.length > 0) {
        const tick = () => {
            const now = new Date();
            clocks.forEach(clock => {
                clock.textContent = clock.dataset.clock === "date"
                    ? now.toLocaleDateString("bg-BG", { weekday: "long", day: "numeric", month: "long" })
                    : now.toLocaleTimeString("bg-BG", { hour: "2-digit", minute: "2-digit" });
            });
        };
        tick();
        setInterval(tick, 1000);
    }

    // <a data-countdown="20">: counts down in the element's [data-countdown-value] and then opens the link.
    // The page also has a <meta refresh> as a fallback, so the kiosk returns even if this script fails.
    document.querySelectorAll("[data-countdown]").forEach(link => {
        let seconds = Number(link.dataset.countdown);
        const value = link.querySelector("[data-countdown-value]");
        const timer = setInterval(() => {
            seconds -= 1;
            if (value) value.textContent = seconds;
            if (seconds <= 0) {
                clearInterval(timer);
                window.location.href = link.href;
            }
        }, 1000);
    });

    // <div data-auto-print>: prints the ticket as soon as it is shown (a setting of the location).
    if (document.querySelector("[data-auto-print]")) {
        window.print();
    }

    highlightNewCall();
});

// <div data-latest-call="B007 Гише 2">: the board highlights a call only when it is new,
// not on every reload. The last shown call is remembered in sessionStorage.
function highlightNewCall() {
    const latest = document.querySelector("[data-latest-call]");
    if (!latest) return;

    const call = latest.dataset.latestCall;
    if (sessionStorage.getItem("qe-latest-call") !== call) {
        latest.classList.add("is-new");
        sessionStorage.setItem("qe-latest-call", call);
    }
}

// One listener for all forms, also for those that live updates add later.
document.addEventListener("submit", event => {
    const form = event.target;

    // The browser or jquery-validation stopped the form (a field is not valid).
    if (event.defaultPrevented) return;

    // <form data-confirm="Question?">: asks first and continues only after "Да".
    if (form.dataset.confirm && !form.dataset.confirmed) {
        event.preventDefault();
        askToConfirm(form);
        return;
    }

    // <form data-once>: a double click (or an impatient tap on the kiosk) does not send the action twice.
    if ("once" in form.dataset) {
        if (form.dataset.sent) {
            event.preventDefault();
            return;
        }

        form.dataset.sent = "true";
        form.querySelectorAll("button[type=submit]").forEach(button => {
            button.classList.add("is-busy");
            button.setAttribute("aria-disabled", "true");
        });
    }
});

// "Back" can show the page exactly as it was left, with busy buttons: start clean.
window.addEventListener("pageshow", event => {
    if (event.persisted) window.location.reload();
});

// The browser's own <dialog>: it keeps the focus inside and closes with Esc.
function askToConfirm(form) {
    const dialog = document.createElement("dialog");
    dialog.className = "qe-dialog";
    dialog.setAttribute("aria-labelledby", "qe-dialog-text");
    dialog.innerHTML = `
        <form method="dialog">
            <p id="qe-dialog-text"></p>
            <button value="no" class="btn btn-outline-primary" autofocus>Не</button>
            <button value="yes" class="btn btn-primary">Да</button>
        </form>`;
    // textContent, not innerHTML: the question can contain a name typed by a user.
    dialog.querySelector("p").textContent = form.dataset.confirm;

    dialog.addEventListener("close", () => {
        dialog.remove();
        if (dialog.returnValue === "yes") {
            form.dataset.confirmed = "true";
            form.requestSubmit();
        }
    });

    document.body.append(dialog);
    dialog.showModal();
}
