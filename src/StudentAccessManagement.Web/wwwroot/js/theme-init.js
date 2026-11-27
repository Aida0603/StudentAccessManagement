// Runs synchronously in <head> before the page is painted, so the saved theme
// is applied immediately and there is no light/dark "flash" on load.
(function () {
    var preference = "system";
    try {
        var stored = window.localStorage.getItem("sam-theme");
        if (stored === "light" || stored === "dark" || stored === "system") {
            preference = stored;
        }
    } catch (e) {
        // localStorage can be unavailable (private mode); fall back to "system".
    }

    var prefersDark = window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
    var resolved = preference === "system" ? (prefersDark ? "dark" : "light") : preference;

    var root = document.documentElement;
    root.setAttribute("data-theme", resolved);
    root.setAttribute("data-theme-pref", preference);

    try {
        if (window.localStorage.getItem("sam-sidebar") === "collapsed") {
            root.setAttribute("data-sidebar", "collapsed");
        }
    } catch (e) { /* ignore */ }
})();
