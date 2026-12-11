// Small helpers used by several pages. Every helper is switched on by a data-* attribute in the HTML,
// so a page without that attribute is not affected. The pages also work without JavaScript.

document.addEventListener("DOMContentLoaded", () => {
    // <form data-once>: after the first submit the button is disabled, so a double click
    // (or an impatient tap on the kiosk) does not send the same action twice.
    document.querySelectorAll("form[data-once]").forEach(form => {
        form.addEventListener("submit", () => {
            form.querySelectorAll("button[type=submit]").forEach(button => {
                button.classList.add("is-busy");
                button.setAttribute("aria-disabled", "true");
            });
        });
    });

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

    // <div data-latest-call="B007 Гише 2">: the board highlights a call only when it is new,
    // not on every 10-second reload. The last shown call is remembered in sessionStorage.
    const latest = document.querySelector("[data-latest-call]");
    if (latest) {
        const call = latest.dataset.latestCall;
        if (sessionStorage.getItem("qe-latest-call") !== call) {
            latest.classList.add("is-new");
            sessionStorage.setItem("qe-latest-call", call);
        }
    }
});
