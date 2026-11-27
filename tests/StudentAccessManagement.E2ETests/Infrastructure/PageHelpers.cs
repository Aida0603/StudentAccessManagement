using System.Text.Json;
using Microsoft.Playwright;

namespace StudentAccessManagement.E2ETests.Infrastructure;

public static class PageHelpers
{
    public static async Task LoginAsync(this IPage page, string email, string password)
    {
        await page.GotoAsync("/Account/Login");
        await page.FillAsync("#Email", email);
        await page.FillAsync("#Password", password);
        await page.ClickAsync("[data-testid=login-form] button[type=submit]");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        if (page.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Login failed for {email}");
        }
    }

    /// <summary>
    /// Collects browser console errors, uncaught exceptions and failed requests.
    /// Status pages that are expected to return 403/404 can be allowed by path.
    /// </summary>
    public static List<string> TrackProblems(this IPage page, params string[] allowedErrorPaths)
    {
        var problems = new List<string>();
        bool Allowed(string url) => allowedErrorPaths.Any(p => url.Contains(p, StringComparison.OrdinalIgnoreCase));

        page.Console += (_, message) =>
        {
            if (message.Type is "error" or "warning" && !(message.Text.Contains("Failed to load resource") && Allowed(message.Location ?? page.Url)))
            {
                problems.Add($"console {message.Type}: {message.Text} ({page.Url})");
            }
        };
        page.PageError += (_, error) => problems.Add($"page error: {error} ({page.Url})");
        page.Response += (_, response) =>
        {
            if (response.Status >= 400 && !Allowed(response.Url))
            {
                problems.Add($"HTTP {response.Status}: {response.Url}");
            }
        };
        page.RequestFailed += (_, request) => problems.Add($"request failed: {request.Url} {request.Failure}");
        return problems;
    }

    /// <summary>Pixels by which the page is wider than the viewport (0 = no horizontal scrolling).</summary>
    public static Task<int> HorizontalOverflowAsync(this IPage page) =>
        page.EvaluateAsync<int>("() => Math.max(0, document.documentElement.scrollWidth - document.documentElement.clientWidth)");

    public static async Task<string> OverflowCulpritsAsync(this IPage page) =>
        await page.EvaluateAsync<string>("""
            () => [...document.querySelectorAll('body *')]
                .filter(e => e.getBoundingClientRect().right > document.documentElement.clientWidth + 1 && getComputedStyle(e).position !== 'fixed')
                .slice(0, 6).map(e => e.tagName.toLowerCase() + '.' + [...e.classList].join('.') + ' → ' + Math.round(e.getBoundingClientRect().right)).join('; ')
            """);

    /// <summary>
    /// Measures the real rendered contrast of every visible text element (WCAG 2.x formula).
    /// Backgrounds are composed through transparent ancestors. Returns failures only.
    /// </summary>
    public static async Task<List<ContrastIssue>> ContrastIssuesAsync(this IPage page, string scope = "body")
    {
        var json = await page.EvaluateAsync<string>(ContrastScript, scope);
        return JsonSerializer.Deserialize<List<ContrastIssue>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    public const string ContrastScript = """
        (scope) => {
          const parse = (value) => {
            if (!value || value === 'transparent') return { r: 0, g: 0, b: 0, a: 0 };
            let m = value.match(/^rgba?\(([^)]+)\)/);
            if (m) {
              const p = m[1].split(/[\s,\/]+/).filter(Boolean).map(parseFloat);
              return { r: p[0], g: p[1], b: p[2], a: p.length > 3 ? p[3] : 1 };
            }
            m = value.match(/^color\(srgb ([^)]+)\)/);
            if (m) {
              const p = m[1].split(/[\s\/]+/).filter(Boolean).map(parseFloat);
              return { r: p[0] * 255, g: p[1] * 255, b: p[2] * 255, a: p.length > 3 ? p[3] : 1 };
            }
            return null;
          };
          const over = (top, bottom) => {
            const a = top.a + bottom.a * (1 - top.a);
            if (a === 0) return { r: 0, g: 0, b: 0, a: 0 };
            return {
              r: (top.r * top.a + bottom.r * bottom.a * (1 - top.a)) / a,
              g: (top.g * top.a + bottom.g * bottom.a * (1 - top.a)) / a,
              b: (top.b * top.a + bottom.b * bottom.a * (1 - top.a)) / a, a
            };
          };
          const background = (element) => {
            const layers = [];
            for (let e = element; e; e = e.parentElement) {
              const c = parse(getComputedStyle(e).backgroundColor);
              if (c && c.a > 0) { layers.push(c); if (c.a >= 1) break; }
            }
            let result = parse(getComputedStyle(document.body).backgroundColor) || { r: 255, g: 255, b: 255, a: 1 };
            for (let i = layers.length - 1; i >= 0; i--) result = over(layers[i], result);
            return result;
          };
          const lum = (c) => {
            const f = (v) => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); };
            return 0.2126 * f(c.r) + 0.7152 * f(c.g) + 0.0722 * f(c.b);
          };
          const ratio = (a, b) => { const [x, y] = [lum(a), lum(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05); };
          const visible = (e) => {
            const s = getComputedStyle(e), r = e.getBoundingClientRect();
            if (r.width < 2 || r.height < 2 || s.visibility === 'hidden' || s.display === 'none') return false;
            for (let p = e; p; p = p.parentElement) if (parseFloat(getComputedStyle(p).opacity) === 0) return false;
            return true;
          };
          const describe = (e) => e.tagName.toLowerCase() + (e.className && typeof e.className === 'string' ? '.' + e.className.trim().split(/\s+/).join('.') : '');
          const issues = [];
          const root = document.querySelector(scope) || document.body;
          const candidates = [...root.querySelectorAll('*')].filter(e =>
            !e.closest('svg, script, style, .sr-only, .state-code') &&
            !e.closest(':disabled, [aria-disabled="true"], .is-disabled') &&
            ([...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim().length > 0) || e.matches('input:not([type=hidden]):not([type=checkbox]), select, textarea')));
          for (const e of candidates) {
            if (!visible(e)) continue;
            const s = getComputedStyle(e);
            const bg = background(e);
            const check = (fgValue, label) => {
              const fg0 = parse(fgValue); if (!fg0) return;
              const fg = over(fg0, bg);
              const size = parseFloat(s.fontSize), bold = parseInt(s.fontWeight, 10) >= 700;
              const required = (size >= 24 || (size >= 18.66 && bold)) ? 3 : 4.5;
              const value = ratio(fg, bg);
              if (value + 0.005 < required) {
                const text = (e.matches('input, select, textarea') ? (e.value || e.placeholder) : e.textContent).trim().slice(0, 60);
                issues.push({ element: describe(e) + label, text, ratio: Math.round(value * 100) / 100, required,
                  foreground: fgValue, background: `rgb(${Math.round(bg.r)}, ${Math.round(bg.g)}, ${Math.round(bg.b)})` });
              }
            };
            check(s.color, '');
            if (e.matches('input, textarea') && e.placeholder && !e.value) check(getComputedStyle(e, '::placeholder').color, '::placeholder');
          }
          return JSON.stringify(issues);
        }
        """;
}

public record ContrastIssue(string Element, string Text, double Ratio, double Required, string Foreground, string Background)
{
    public override string ToString() => $"{Element} \"{Text}\" {Ratio}:1 < {Required}:1 (fg {Foreground}, bg {Background})";
}
