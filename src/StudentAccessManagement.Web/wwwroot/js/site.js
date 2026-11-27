// StudentAccessManagement — client-side enhancements.
// Everything here is progressive: the server enforces all security rules,
// and every page keeps working without JavaScript.
(function () {
    "use strict";

    var root = document.documentElement;

    // Localized strings rendered by _Layout.cshtml.
    var i18n = {};
    try {
        var i18nElement = document.getElementById("app-i18n");
        i18n = JSON.parse((i18nElement && i18nElement.textContent) || "{}");
    } catch (e) {
        i18n = {};
    }

    function t(key) {
        return i18n[key] || "";
    }

    function storageGet(key) {
        try { return window.localStorage.getItem(key); } catch (e) { return null; }
    }

    function storageSet(key, value) {
        try { window.localStorage.setItem(key, value); } catch (e) { /* storage unavailable */ }
    }

    // ------------------------------------------------------------ Toasts
    var toastRegion = document.getElementById("toast-region");

    function dismissToast(toast) {
        if (!toast || toast.classList.contains("is-leaving")) {
            return;
        }
        toast.classList.add("is-leaving");
        window.setTimeout(function () { toast.remove(); }, 220);
    }

    function armToast(toast) {
        var delay = toast.classList.contains("toast-error") ? 10000 : 6000;
        var timer = window.setTimeout(function () { dismissToast(toast); }, delay);
        toast.addEventListener("mouseenter", function () { window.clearTimeout(timer); });
        toast.addEventListener("focusin", function () { window.clearTimeout(timer); });
    }

    function showToast(message, kind) {
        if (!toastRegion || !message) {
            return;
        }
        var toast = document.createElement("div");
        toast.className = "toast toast-" + (kind || "info");
        toast.setAttribute("role", "status");
        toast.setAttribute("data-toast", "");
        var text = document.createElement("p");
        text.className = "toast-message";
        text.textContent = message;
        toast.appendChild(text);
        toastRegion.appendChild(toast);
        armToast(toast);
    }

    document.querySelectorAll("[data-toast]").forEach(armToast);

    // ------------------------------------------------------------ Theme
    var THEME_KEY = "sam-theme";
    var darkQuery = window.matchMedia ? window.matchMedia("(prefers-color-scheme: dark)") : null;

    function getThemePreference() {
        var value = storageGet(THEME_KEY);
        return value === "light" || value === "dark" || value === "system" ? value : "system";
    }

    function applyTheme(preference) {
        var resolved = preference === "system" ? (darkQuery && darkQuery.matches ? "dark" : "light") : preference;
        root.setAttribute("data-theme", resolved);
        root.setAttribute("data-theme-pref", preference);
        document.querySelectorAll("[data-theme-choice]").forEach(function (button) {
            var active = button.getAttribute("data-theme-choice") === preference;
            button.setAttribute("aria-pressed", active ? "true" : "false");
            button.classList.toggle("is-current", active);
        });
    }

    applyTheme(getThemePreference());

    if (darkQuery) {
        var onSystemThemeChange = function () {
            if (getThemePreference() === "system") {
                applyTheme("system");
            }
        };
        if (darkQuery.addEventListener) {
            darkQuery.addEventListener("change", onSystemThemeChange);
        } else if (darkQuery.addListener) {
            darkQuery.addListener(onSystemThemeChange);
        }
    }

    // Keep several open tabs in sync.
    window.addEventListener("storage", function (event) {
        if (event.key === THEME_KEY) {
            applyTheme(getThemePreference());
        }
    });

    // ------------------------------------------------------------ Menus (<details data-menu>)
    function closeMenus(except) {
        document.querySelectorAll("details[data-menu][open]").forEach(function (menu) {
            if (menu !== except) {
                menu.removeAttribute("open");
            }
        });
    }

    document.querySelectorAll("details[data-menu]").forEach(function (menu) {
        menu.addEventListener("toggle", function () {
            if (menu.open) {
                closeMenus(menu);
            }
        });
    });

    document.addEventListener("click", function (event) {
        var themeButton = event.target.closest("[data-theme-choice]");
        if (themeButton) {
            var preference = themeButton.getAttribute("data-theme-choice");
            storageSet(THEME_KEY, preference);
            applyTheme(preference);
            closeMenus();
            var names = { light: t("themeLight"), dark: t("themeDark"), system: t("themeSystem") };
            showToast(t("themeChanged").replace("{0}", names[preference] || preference), "info");
            return;
        }

        closeMenus(event.target.closest("details[data-menu]"));
    });

    // ------------------------------------------------------------ Sidebar
    var sidebar = document.getElementById("sidebar");
    var sidebarToggle = document.querySelector("[data-sidebar-toggle]");
    var backdrop = document.querySelector(".sidebar-backdrop");
    var desktopQuery = window.matchMedia("(min-width: 1024px)");

    function updateSidebarToggle() {
        if (!sidebarToggle) {
            return;
        }
        var expanded;
        var label;
        if (desktopQuery.matches) {
            var collapsed = root.getAttribute("data-sidebar") === "collapsed";
            expanded = !collapsed;
            label = collapsed ? t("sidebarExpand") : t("sidebarCollapse");
        } else {
            expanded = document.body.classList.contains("sidebar-open");
            label = expanded ? t("sidebarClose") : t("sidebarOpen");
        }
        sidebarToggle.setAttribute("aria-expanded", expanded ? "true" : "false");
        sidebarToggle.setAttribute("aria-label", label);
        sidebarToggle.setAttribute("title", label);
    }

    function setMobileSidebar(open, restoreFocus) {
        document.body.classList.toggle("sidebar-open", open);
        if (backdrop) {
            backdrop.hidden = !open;
        }
        if (open && sidebar) {
            var firstLink = sidebar.querySelector(".nav-link");
            if (firstLink) {
                firstLink.focus();
            }
        } else if (restoreFocus && sidebarToggle) {
            sidebarToggle.focus();
        }
        updateSidebarToggle();
    }

    if (sidebarToggle) {
        sidebarToggle.addEventListener("click", function () {
            if (desktopQuery.matches) {
                var collapse = root.getAttribute("data-sidebar") !== "collapsed";
                if (collapse) {
                    root.setAttribute("data-sidebar", "collapsed");
                } else {
                    root.removeAttribute("data-sidebar");
                }
                storageSet("sam-sidebar", collapse ? "collapsed" : "expanded");
                updateSidebarToggle();
            } else {
                setMobileSidebar(!document.body.classList.contains("sidebar-open"), false);
            }
        });
    }

    document.querySelectorAll("[data-sidebar-close]").forEach(function (element) {
        element.addEventListener("click", function () { setMobileSidebar(false, true); });
    });

    var onViewportChange = function () {
        setMobileSidebar(false, false);
    };
    if (desktopQuery.addEventListener) {
        desktopQuery.addEventListener("change", onViewportChange);
    } else if (desktopQuery.addListener) {
        desktopQuery.addListener(onViewportChange);
    }
    updateSidebarToggle();

    // ------------------------------------------------------------ Escape key
    document.addEventListener("keydown", function (event) {
        if (event.key !== "Escape") {
            return;
        }
        var openMenu = document.querySelector("details[data-menu][open]");
        if (openMenu) {
            openMenu.removeAttribute("open");
            var summary = openMenu.querySelector("summary");
            if (summary) {
                summary.focus();
            }
            return;
        }
        if (document.body.classList.contains("sidebar-open")) {
            setMobileSidebar(false, true);
        }
    });

    document.addEventListener("click", function (event) {
        var close = event.target.closest("[data-toast-close]");
        if (close) {
            dismissToast(close.closest("[data-toast]"));
        }
    });

    // ------------------------------------------------------------ Confirmation dialog
    var dialog = document.getElementById("confirm-dialog");
    var pendingForm = null;

    document.addEventListener("submit", function (event) {
        var form = event.target;
        if (!(form instanceof HTMLFormElement) || !form.hasAttribute("data-confirm")) {
            return;
        }
        if (form.getAttribute("data-confirmed") === "true") {
            return;
        }

        var message = form.getAttribute("data-confirm-message") || "";
        if (!dialog || typeof dialog.showModal !== "function") {
            if (!window.confirm(message)) {
                event.preventDefault();
            }
            return;
        }

        event.preventDefault();
        pendingForm = form;
        dialog.querySelector("#confirm-dialog-message").textContent = message;
        dialog.returnValue = "";
        dialog.showModal();
        var cancelButton = dialog.querySelector("[data-dialog-cancel]");
        if (cancelButton) {
            cancelButton.focus(); // the safe choice is focused first
        }
    });

    if (dialog) {
        dialog.querySelector("[data-dialog-cancel]").addEventListener("click", function () {
            dialog.close("cancel");
        });

        dialog.querySelector("[data-dialog-confirm]").addEventListener("click", function () {
            var form = pendingForm;
            dialog.close("confirm");
            if (form) {
                form.setAttribute("data-confirmed", "true");
                var submitButton = form.querySelector("[type=submit]");
                if (submitButton) {
                    submitButton.disabled = true;
                }
                form.submit();
            }
        });

        // Clicking the dimmed backdrop cancels.
        dialog.addEventListener("click", function (event) {
            if (event.target === dialog) {
                dialog.close("cancel");
            }
        });

        dialog.addEventListener("close", function () {
            if (dialog.returnValue !== "confirm" && pendingForm) {
                var trigger = pendingForm.querySelector("[type=submit]");
                if (trigger) {
                    trigger.focus();
                }
            }
            pendingForm = null;
        });
    }

    // ------------------------------------------------------------ Password visibility
    document.addEventListener("click", function (event) {
        var button = event.target.closest("[data-password-toggle]");
        if (!button) {
            return;
        }
        var input = button.parentElement ? button.parentElement.querySelector("input") : null;
        if (!input) {
            return;
        }
        var show = input.type === "password";
        input.type = show ? "text" : "password";
        var label = show ? t("passwordHide") : t("passwordShow");
        button.setAttribute("aria-pressed", show ? "true" : "false");
        button.setAttribute("aria-label", label);
        button.setAttribute("title", label);
        button.classList.toggle("is-shown", show);
    });

    // ------------------------------------------------------------ Password requirements
    // Mirrors the Identity password policy configured in Program.cs.
    var passwordRules = {
        length: function (v) { return v.length >= 8; },
        upper: function (v) { return /\p{Lu}/u.test(v); },
        lower: function (v) { return /\p{Ll}/u.test(v); },
        digit: function (v) { return /\p{Nd}/u.test(v); },
        special: function (v) { return /[^\p{L}\p{N}]/u.test(v); }
    };

    document.querySelectorAll("[data-password-input]").forEach(function (input) {
        var container = document.getElementById(input.getAttribute("data-password-rules-target"));
        if (!container) {
            return;
        }
        var items = container.querySelectorAll("[data-rule]");
        var bar = container.querySelector("[data-strength-bar]");
        var strengthLabel = container.querySelector("[data-strength-label]");

        items.forEach(function (item) {
            var state = document.createElement("span");
            state.className = "sr-only";
            state.setAttribute("data-rule-state", "");
            item.appendChild(state);
        });

        function update() {
            var value = input.value || "";
            var met = 0;
            items.forEach(function (item) {
                var ok = passwordRules[item.getAttribute("data-rule")](value);
                if (ok) {
                    met++;
                }
                item.classList.toggle("is-met", ok);
                item.querySelector("[data-rule-state]").textContent = " — " + (ok ? t("ruleMet") : t("ruleNotMet"));
            });

            var level = value.length === 0 ? "" : met <= 2 ? "weak" : met <= 4 ? "medium" : "strong";
            container.setAttribute("data-strength", level);
            if (bar) {
                bar.style.width = (value.length === 0 ? 0 : (met / items.length) * 100) + "%";
            }
            if (strengthLabel) {
                strengthLabel.textContent = level === "weak" ? t("strengthWeak")
                    : level === "medium" ? t("strengthMedium")
                    : level === "strong" ? t("strengthStrong") : "";
            }
        }

        input.addEventListener("input", update);
        update();
    });

    // Server-side validation errors: expose them to assistive technology.
    document.querySelectorAll(".input-validation-error").forEach(function (input) {
        input.setAttribute("aria-invalid", "true");
    });

    window.StudentAccess = { toast: showToast, applyTheme: applyTheme };
})();
