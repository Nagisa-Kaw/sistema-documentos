document.addEventListener("DOMContentLoaded", () => {
    const sidebar = document.getElementById("mainSidebar");
    const navToggle = document.getElementById("mobileNavToggle");
    const sidebarOverlay = document.getElementById("sidebarOverlay");

    const closeSidebar = () => {
        const wasOpen = sidebar?.classList.contains("is-open");
        sidebar?.classList.remove("is-open");
        document.body.classList.remove("sidebar-open");
        navToggle?.setAttribute("aria-expanded", "false");
        if (wasOpen && sidebar?.contains(document.activeElement)) navToggle?.focus();
    };

    const toggleSidebar = () => {
        const willOpen = !sidebar?.classList.contains("is-open");

        sidebar?.classList.toggle("is-open", willOpen);
        document.body.classList.toggle("sidebar-open", willOpen);
        navToggle?.setAttribute("aria-expanded", String(willOpen));
        if (willOpen) sidebar?.querySelector(".sidebar-link")?.focus();
    };

    navToggle?.addEventListener("click", toggleSidebar);
    sidebarOverlay?.addEventListener("click", closeSidebar);

    document.querySelectorAll(".sidebar-link").forEach((link) => {
        link.addEventListener("click", closeSidebar);
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            closeSidebar();
        }
        if (event.key === "Tab" && sidebar?.classList.contains("is-open")) {
            const links = [...sidebar.querySelectorAll("a[href], button:not(:disabled)")];
            const first = links[0], last = links[links.length - 1];
            if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
            else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
        }
    });

    window.matchMedia("(min-width: 901px)").addEventListener("change", (event) => {
        if (event.matches) {
            closeSidebar();
        }
    });

    const modalId = new URLSearchParams(window.location.search).get("openModal");
    const supportedModalIds = ["nuevoDocumentoModal", "nuevoUsuarioModal"];

    if (modalId && supportedModalIds.includes(modalId) && window.bootstrap) {
        const modalElement = document.getElementById(modalId);

        if (modalElement) {
            window.bootstrap.Modal.getOrCreateInstance(modalElement).show();

            const cleanUrl = new URL(window.location.href);
            cleanUrl.searchParams.delete("openModal");
            window.history.replaceState({}, document.title, `${cleanUrl.pathname}${cleanUrl.search}${cleanUrl.hash}`);
        }
    }
});
