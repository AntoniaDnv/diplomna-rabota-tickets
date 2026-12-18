// Live updates for the kiosk, the board, the workplace and the overview.
//
// The server (Hubs/QueueHub.cs) says only "QueueChanged". The page then loads its own address again
// in the background and replaces the parts marked with data-live="name". So the HTML is always made
// in one place (Razor), and a form the employee is filling in is not touched.
//
// The messages are the JSON format of the SignalR protocol: every message ends with the character 0x1E,
// the first one is the handshake, type 1 is a call, type 6 is a ping.
(() => {
    const root = document.querySelector("[data-live-root]");
    if (!root) return;

    const separator = "\u001e";
    const fallbackSeconds = 30; // if the connection is lost, the page still refreshes
    let timer;

    function scheduleRefresh(milliseconds) {
        clearTimeout(timer);
        timer = setTimeout(refresh, milliseconds);
    }

    async function refresh() {
        try {
            // An action was just sent: the browser is already opening the new page.
            if (document.querySelector("form[data-sent]")) return;

            const response = await fetch(window.location.href, { cache: "no-store" });
            if (response.redirected) {
                // Logged out, or the employee was released from the counter.
                window.location.reload();
                return;
            }
            if (!response.ok) return;

            const fresh = new DOMParser().parseFromString(await response.text(), "text/html");
            const freshRoot = fresh.querySelector("[data-live-root]");
            if (!freshRoot) return;

            // data-live-state: the buttons depend on it, so when it changes the whole page is opened again.
            if (freshRoot.dataset.liveState !== root.dataset.liveState) {
                window.location.reload();
                return;
            }

            root.querySelectorAll("[data-live]").forEach(part => {
                const freshPart = freshRoot.querySelector(`[data-live="${part.dataset.live}"]`);
                if (freshPart && freshPart.innerHTML !== part.innerHTML) {
                    part.innerHTML = freshPart.innerHTML;
                }
            });
            highlightNewCall();
        } catch {
            // No network: the next refresh tries again.
        } finally {
            scheduleRefresh(fallbackSeconds * 1000);
        }
    }

    function connect() {
        const protocol = window.location.protocol === "https:" ? "wss" : "ws";
        const socket = new WebSocket(`${protocol}://${window.location.host}/hubs/queue`);
        const send = message => socket.send(JSON.stringify(message) + separator);
        let isReady = false;

        socket.onopen = () => send({ protocol: "json", version: 1 });

        socket.onmessage = event => {
            for (const text of event.data.split(separator).filter(Boolean)) {
                const message = JSON.parse(text);
                if (!isReady) {
                    // The answer to the handshake. Kiosk and board join with their secret token, staff with the login.
                    isReady = true;
                    const token = root.dataset.liveToken;
                    send({ type: 1, target: token ? "JoinPublic" : "JoinStaff", arguments: token ? [token] : [] });
                } else if (message.type === 6) {
                    send({ type: 6 });
                } else if (message.type === 1 && message.target === "QueueChanged") {
                    // A short pause joins several quick changes into one refresh.
                    scheduleRefresh(150);
                }
            }
        };

        socket.onclose = () => setTimeout(connect, 5000);
    }

    connect();
    scheduleRefresh(fallbackSeconds * 1000);
})();
