document.addEventListener("DOMContentLoaded", () => {
    const sidebar = document.getElementById("mainSidebar");
    const navToggle = document.getElementById("mobileNavToggle");
    const sidebarOverlay = document.getElementById("sidebarOverlay");

    const closeSidebar = () => {
        sidebar?.classList.remove("is-open");
        document.body.classList.remove("sidebar-open");
        navToggle?.setAttribute("aria-expanded", "false");
    };

    const toggleSidebar = () => {
        const willOpen = !sidebar?.classList.contains("is-open");

        sidebar?.classList.toggle("is-open", willOpen);
        document.body.classList.toggle("sidebar-open", willOpen);
        navToggle?.setAttribute("aria-expanded", String(willOpen));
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
