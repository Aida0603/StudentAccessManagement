# Testing report — StudentAccessManagement

Author: Aida · Week 5 assignment

## Environment of the recorded run

| | |
|---|---|
| Date | 2026-11-27 |
| OS | Windows 11 Pro 10.0.26200 |
| .NET SDK | 10.0.401 (`net10.0`) |
| Packages | EF Core / Identity / Mvc.Testing 10.0.15, xUnit 2.9.3, Playwright for .NET 1.65.1 (Chromium build 1255) |
| Build | `dotnet build` — 0 warnings, 0 errors |

## Summary of the recorded run

| Test project | Command | Total | Passed | Failed | Skipped | Duration |
|---|---|---:|---:|---:|---:|---|
| Integration (`tests/StudentAccessManagement.Tests`) | `dotnet test tests/StudentAccessManagement.Tests` | 123 | 123 | 0 | 0 | ~7 s |
| Browser E2E (`tests/StudentAccessManagement.E2ETests`) | `dotnet test tests/StudentAccessManagement.E2ETests` | 27 | 26 | 0 | 1 | ~6 min |
| Screenshot capture (gated) | `SAM_CAPTURE_SCREENSHOTS=1 dotnet test … --filter ScreenshotCaptureTests` | 1 | 1 | 0 | 0 | 22 s |

The one skipped E2E test is the screenshot capture, which only runs when `SAM_CAPTURE_SCREENSHOTS=1`;
it was run separately (last row) and produced the 20 files in [`screenshots/`](screenshots/).

The GitHub Actions workflow (`.github/workflows/ci.yml`) has **not been run yet**, because the repository has
not been pushed. Its result is therefore not reported here.

### How the tests are isolated

- **Integration tests** use `WebApplicationFactory<Program>` in the `Testing` environment (production-like:
  HTTPS base address, `Secure` cookies, exception handler, HSTS) with a **new temporary SQLite file per test class**
  (`%TEMP%/studentaccess-tests-<guid>.db`, deleted afterwards). The admin password is random per run.
- **Browser tests** start the real application (`dotnet StudentAccessManagement.Web.dll`, Kestrel) on a free port with
  its own temporary database and a random admin password, and drive Chromium through Playwright.
  Guest, Student and Admin always use **separate browser contexts** (separate cookies and storage).
- The development database `src/StudentAccessManagement.Web/StudentAccessManagement.db` is never used by tests.

## Required scenarios (1–35)

All results below come from the recorded run. "Test" names the xUnit test (display name prefix = scenario number).

| ID | Scenario | Role | Expected result | Actual result | Status | Evidence |
|---|---|---|---|---|---|---|
| 1 | Guest can access Home | Guest | 200, landing page | 200, Kazakh headline rendered | Passed | `AuthorizationTests` 01 · [01](screenshots/01-home-light.png) |
| 2 | Guest cannot access Students Directory | Guest | Redirect to Login | 302 → `/Account/Login?ReturnUrl=%2FStudents` | Passed | `AuthorizationTests` 02/03 · [06](screenshots/06-guest-login-redirect.png) |
| 3 | Guest cannot access Admin Dashboard | Guest | Redirect to Login | 302 → `/Account/Login?ReturnUrl=%2FAdmin` (also `/Admin/Roles`, `/Dashboard`, `/Profile`…) | Passed | `AuthorizationTests` 02/03 (7 URLs) |
| 4 | Valid registration succeeds | Guest | Account created, signed in, dashboard | 302 → `/Dashboard`; DB row with names, `PasswordHash` ≠ password, `LastLoginAt` set; welcome toast | Passed | `RegistrationTests` 04 · [04](screenshots/04-register-success.png) |
| 5 | Empty registration fails | Guest | Form re-shown with errors, no user | 200; 5 localized "required" messages; user count unchanged | Passed | `RegistrationTests` 05 |
| 6 | Invalid email fails | Guest | E-mail error, no user | 200; `Validation.Email` message; user count unchanged | Passed | `RegistrationTests` 06 |
| 7 | Duplicate email fails | Guest | E-mail error, single account | 200; "already registered" message; exactly 1 row for that e-mail (case-insensitive) | Passed | `RegistrationTests` 07 · [03](screenshots/03-register-validation.png) |
| 8 | Weak password fails | Guest | Identity password errors, no user | 200; upper-case, digit and special-character rules all reported; no user | Passed | `RegistrationTests` 08, 08b · [03](screenshots/03-register-validation.png) |
| 9 | Mismatched passwords fail | Guest | Compare error, no user | 200; "passwords do not match"; no user | Passed | `RegistrationTests` 09 |
| 10 | New user receives the Student role | Guest | Roles = [Student] | `GetRolesAsync` = `["Student"]` | Passed | `RegistrationTests` 10 |
| 11 | Forged `Role=Admin` does not elevate | Guest | Still Student, no Admin access | Roles = `["Student"]`; `/Admin` → 302 AccessDenied | Passed | `RegistrationTests` 11 · HTTP evidence below |
| 12 | Valid login succeeds | Student | Signed in, secure cookie | 302 → `/Dashboard`; `StudentAccess.Auth` cookie has `HttpOnly`, `Secure`, `SameSite=Lax`; `LastLoginAt` updated | Passed | `LoginLogoutTests` 12 · [05](screenshots/05-login.png), [07](screenshots/07-student-dashboard.png) |
| 13 | Invalid login fails | Guest | Generic message, no cookie | 200; identical message for wrong password and unknown e-mail; no auth cookie | Passed | `LoginLogoutTests` 13 |
| 14 | Account lockout works | Student | Locked after 5 failures | `LockoutEnd` ≈ now + 15 min; the correct password is then refused (not signed in). The 6th attempt for a locked account and for an unknown e-mail return the **same** message, so lockout does not reveal which accounts exist | Passed | `LoginLogoutTests` 14, 14b |
| 15 | Student can access Students Directory | Student | 200, table | 200; own row present | Passed | `AuthorizationTests` 15 · [08](screenshots/08-student-directory-no-delete.png) |
| 16 | Student does not see Delete buttons | Student | No delete controls | 0 `[data-testid=delete-student]`, 0 delete forms on directory and details (HTTP **and** browser) | Passed | `AuthorizationTests` 16, E2E `StudentFlow` · [08](screenshots/08-student-directory-no-delete.png) |
| 17 | Student cannot delete via direct POST | Student | Rejected by authorization, target unchanged | POST with **valid** token → 302 `/Account/AccessDenied…` → 403; target still in DB; same token accepted by `/Profile/Edit` (so authorization, not antiforgery, refused it) | Passed | `AuthorizationTests` 17 · HTTP evidence below |
| 18 | Student cannot access Admin Dashboard | Student | 403 | `/Admin`, `/Admin/Index`, `/Admin/Roles` → 302 AccessDenied → 403 with localized role explanation | Passed | `AuthorizationTests` 18 · [09](screenshots/09-student-access-denied.png) |
| 19 | Admin can access Students Directory | Admin | 200 with Delete | 200; Delete forms present | Passed | `AuthorizationTests` 19 · [11](screenshots/11-admin-students-with-delete.png) |
| 20 | Admin can delete a Student | Admin | Account removed | 302 → `/Students`; `FindByIdAsync` = null; success toast | Passed | `AuthorizationTests` 20, E2E `AdminDeleteFlow` · [12](screenshots/12-admin-delete-confirmation.png), [13](screenshots/13-admin-delete-success.png) |
| 21 | Admin cannot delete another Admin | Admin | Refused, target unchanged | 302 with error toast "only Student accounts"; second admin still exists | Passed | `AuthorizationTests` 21 |
| 22 | Admin cannot delete themselves | Admin | Refused | 302 with error toast; admin still exists and can open `/Admin` | Passed | `AuthorizationTests` 22 · HTTP evidence below |
| 23 | POST without antiforgery token rejected | Admin / Student | 400 | Delete without token → 400 (target kept); Logout without token → 400 (still signed in); Login without token → 400 | Passed | `AuthorizationTests` 23, `LoginLogoutTests` 23, 23b |
| 24 | Logout POST succeeds | Student | Signed out | 302 → `/`; `/Dashboard` → 302 Login | Passed | `LoginLogoutTests` 24, E2E `StudentFlow` |
| 25 | Logout GET does not sign out | Student | Refused, still signed in | `GET /Account/Logout` → **404** (no GET endpoint exists); no cookie change; `/Dashboard` still 200 | Passed | `LoginLogoutTests` 25 |
| 26 | External ReturnUrl is rejected | Guest | Redirect to local page | `https://evil.example/steal`, `//evil.example/steal`, `/\evil.example`, `javascript:alert(1)` → 302 `/Dashboard`; the login form never renders an external URL; a local ReturnUrl is honoured | Passed | `LoginLogoutTests` 26, 26b, 26c |
| 27 | Repeated role seeding creates no duplicates | — | 2 roles, 1 admin | After two extra runs: roles = `Admin, Student`; one admin | Passed | `DatabaseAndSeedingTests` 27 |
| 28 | Profile overposting cannot modify roles | Student | Only names change | Extra fields (`Email`, `Role`, `Roles`, `EmailConfirmed`, `LockoutEnabled`, `PasswordHash`, `Id`, `CreatedAt`…) ignored; roles still `Student` | Passed | `ProfileTests` 28 |
| 29 | Password change with valid current password | Student | Success, new password works | 302 → `/Profile`, still signed in; new password logs in; old one fails | Passed | `ProfileTests` 29 |
| 30 | Incorrect current password rejected | Student | Error, password unchanged | 200 with "current password is incorrect"; old password still works | Passed | `ProfileTests` 30 |
| 31 | Search works | Student / Admin | Matching rows only | Name search; case-insensitive Kazakh search (`айгерім`, `ӘБЕНОВ`); empty state; e-mail search only for Admin; SQL text treated as plain text | Passed | `DirectoryTests` 31–31e |
| 32 | Sorting works | Student | Ordered rows | Name asc/desc, date asc/desc; names follow the **Kazakh alphabet** (Ахметов, Әбенов, Беккали, …, Қасымов, Мұратова …) | Passed | `DirectoryTests` 32–32c |
| 33 | Pagination works | Student | 10 per page | 24 students → 10 / 10 / 4 rows, no overlap; `page=999` clamped to 3; "Page 3 of 3", "Страница 2 из 3", "Бет 2 / 3" | Passed | `DirectoryTests` 33, 33b · [17](screenshots/17-kazakh-localization.png)–[19](screenshots/19-english-localization.png) |
| 34 | Localization switching works | All | Same page, new language, persisted | HTTP: cookie `.AspNetCore.Culture` (HttpOnly) set, redirect to the same local URL. Browser: menu switch kk → ru → en keeps `/Account/Login?ReturnUrl=%2FStudents`, `<html lang>` and title change, persists after reload | Passed | `LocalizationTests` 34, E2E 34 |
| 35 | Theme switching persists after reload | All | Theme kept | Dark chosen in the menu → `data-theme="dark"`, `localStorage['sam-theme']="dark"`, body background `rgb(16, 26, 22)`; still dark after reload and on another page | Passed | E2E 35 · [16](screenshots/16-dark-mode.png) |

## Additional verification

| Area | Tests | Result |
|---|---|---|
| Migrations | All 8 required tables exist; `InitialCreate` applied; no pending migrations | Passed |
| Seeding without configuration | Roles created, **no** admin invented, warning logged | Passed |
| Seeding safety | Existing Student with the admin e-mail is **not** promoted; weak seed password → no admin | Passed |
| Security headers | CSP without `unsafe-inline`, `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy`; HSTS outside Development | Passed |
| Cookies | Auth cookie `HttpOnly; Secure; SameSite=Lax`; antiforgery cookie `HttpOnly; Secure; SameSite=Strict` | Passed |
| Error pages | 500 page hides exception text/type (test endpoint throws a secret message); 404 localized | Passed |
| Logging | Passwords, wrong passwords, password hashes, antiforgery tokens and the admin password never appear in the captured log | Passed |
| XSS | `<script>` in a name is HTML-encoded | Passed |
| Privacy | Students never receive other students' e-mail addresses; admins are not listed as students | Passed |
| Client-side validation messages | `data-val-*` attributes (shown by jQuery Validation) are part of the localization audit and checked per language | Passed |
| Resource files | kk/ru/en have identical key sets (324 keys), no empty values, matching `{0}` placeholders; kk/ru values are not copies of English | Passed |
| Key usage | Every key referenced in views and C# (incl. all Identity error codes) exists | Passed |
| Localization audit (HTTP) | Every main page as Guest/Student/Admin incl. validation errors, toasts, 400/403/404/405/500 pages, in **kk, ru, en**: no raw keys; no English UI text in kk/ru (text, titles, placeholders, aria-labels, tooltips, JS strings); no Cyrillic UI text in en | Passed (9 test cases) |
| Plurals and dates | Russian one/few/many (1, 2, 4, 5, 11, 12, 21, 22, 111, 0); English; localized month names | Passed |

### Browser tests (Playwright, Chromium)

| Test | What is checked | Result |
|---|---|---|
| Main pages audit × 8 | Viewports **1920×1080, 1366×768, 768×1024, 390×844** × **Light/Dark** × **kk/ru/en** × Guest/Student/Admin pages (14 URLs): no horizontal overflow, no console errors/warnings, no failed requests, no raw resource keys, theme applied | Passed (8/8) |
| Contrast × 2 | Rendered colours of every visible text element measured with the WCAG formula in **Light** and **Dark**: guest, student and admin pages, validation errors, hover states of 13 component types, open language/theme/user menus and hovered items, the delete dialog (incl. hovered danger button), success/info/error toasts; since the re-audit also the hover state of **every** visible link/button/menu trigger and the **keyboard-focus** state of the first 30 tab stops (visible outline + readable text). AA thresholds 4.5:1 (3:1 large text) | Passed (0 issues in both themes) |
| Links and buttons × 3 | Guest, Student and Admin crawl their main pages: every `a[href]` returns 200; every dropdown opens and closes; switching to each of the 3 languages returns to the **same** URL (also on error pages); theme buttons apply; every password toggle shows/hides; the sidebar collapses/expands; toast close buttons work | Passed (3/3) |
| Client-side validation | Russian page: empty submit shows 5 localized messages **without** sending a POST; invalid e-mail and mismatched confirmation messages; `aria-invalid` set | Passed |
| Mobile guest login | At 390 px the top bar has an icon Login button with a localized accessible name | Passed |
| Audit self-tests | The contrast audit flags an injected `#dddddd` paragraph; the overflow audit flags a 900 px element at 390 px width | Passed |
| 34 Language switch in UI | See scenario 34 | Passed |
| 35 Theme persistence | See scenario 35 | Passed |
| System theme | `prefers-color-scheme` emulated dark → light → dark switches live while preference is "System" | Passed |
| No flash | `theme-init.js` is a blocking script placed before `site.css`; theme already applied at the first `readystatechange` | Passed |
| JS localization | Russian password toggle label, strength labels ("Слабый"/"Надёжный") and theme toast ("Тема изменена: Тёмная") | Passed |
| Student flow | Register in the browser → dashboard with Student badge and toast → directory without Delete → `/Admin` returns 403 → logout via user menu | Passed |
| Admin delete flow | Dialog shows the name; **Cancel** keeps the row; **Confirm** deletes, shows the toast, returns to the same filtered list with "no results" | Passed |
| Keyboard | First Tab focuses the skip link; Escape closes menus; focus outline visible on the next 6 tab stops | Passed |
| Mobile sidebar | Off-canvas at 390 px, opens with the menu button (`aria-expanded=true`), closes with Escape | Passed |

## HTTP and database evidence of the authorization rules

Recorded on 2026-11-27 against the running application (Development, Kestrel, scratch SQLite database),
with a plain HTTP client that does **not** follow redirects. "DB" lines are read directly from SQLite
(`AspNetUsers` joined with `AspNetUserRoles`/`AspNetRoles`) before and after each request.
The admin password was masked.

```text
== Registration with forged Role=Admin field
POST /Account/Register -> 302 Location=/Dashboard
DB: ('b26e862e-89cb-4626-8f57-d7069d84d34e', 'evidence.student@example.com', 'Student')
Target in DB: ('8cde10f2-2007-44d7-9c0d-18b3fec20ed7', 'evidence.target@example.com', 'Student')

== Student opens Admin dashboard
GET /Admin -> 302 Location=/Account/AccessDenied?ReturnUrl=%2FAdmin
GET /Account/AccessDenied?ReturnUrl=%2FAdmin -> 403

== Student sends a direct POST delete WITH a valid antiforgery token
POST /Students/Delete/8cde10f2-2007-44d7-9c0d-18b3fec20ed7 -> 302 Location=/Account/AccessDenied?ReturnUrl=%2FStudents%2FDelete%2F8cde10f2-2007-44d7-9c0d-18b3fec20ed7
GET /Account/AccessDenied?ReturnUrl=%2FStudents%2FDelete%2F8cde10f2-2007-44d7-9c0d-18b3fec20ed7 -> 403
Target after attempt: ('8cde10f2-2007-44d7-9c0d-18b3fec20ed7', 'evidence.target@example.com', 'Student')

== Admin delete WITHOUT antiforgery token
Admin login -> 302 Location=/Dashboard
POST /Students/Delete/8cde10f2-2007-44d7-9c0d-18b3fec20ed7 (no token) -> 400
Target after attempt: ('8cde10f2-2007-44d7-9c0d-18b3fec20ed7', 'evidence.target@example.com', 'Student')

== Admin deletes the Student WITH token
POST /Students/Delete/8cde10f2-2007-44d7-9c0d-18b3fec20ed7 -> 302 Location=/Students
Target after deletion: None

== Admin tries to delete their own account
POST /Students/Delete/<admin id> -> 302 Location=/Students
Admin after attempt: ('admin@studentaccess.local', 'Admin')

== Logout via GET, then POST
GET /Account/Logout -> 404; GET /Dashboard afterwards -> 200 (still signed in)
POST /Account/Logout -> 302 Location=/; GET /Dashboard afterwards -> 302 Location=/Account/Login?ReturnUrl=%2FDashboard

== Open redirect attempt
POST /Account/Login ReturnUrl=https://evil.example/ -> 302 Location=/Dashboard
```

**Student deletion attempt:** the request carried a genuine antiforgery token, yet the role check
(`[Authorize(Roles = "Admin")]`) refused it with a redirect to the Access Denied page (403). The target row was
unchanged afterwards. **Admin deletion:** the authorized request returned 302 to the directory and the target row
no longer exists (`None`).

Application log lines written during the same run (`ILogger`, no secrets):

```text
info: IdentitySeeder            Role Admin created
info: IdentitySeeder            Role Student created
info: IdentitySeeder            Seed administrator account created (85f522bb-…)
info: AccountController         New student account registered (b26e862e-…)
info: AccountController         New student account registered (8cde10f2-…)
info: AccountController         User 85f522bb-… signed in
info: StudentsController        Admin 85f522bb-… deleted student 8cde10f2-…
warn: StudentsController        Admin 85f522bb-… tried to delete their own account via the student endpoint
info: AccountController         Registration rejected: Email, Password
info: AccountController         Registration rejected by model validation: Email, LastName, Password, FirstName, ConfirmPassword
```

## Defects found by the tests and fixed

| # | Found by | Problem | Fix |
|---|---|---|---|
| 1 | `LocalizationTests` 34 | Browser tab titles were always "StudentAccess": views stored a `LocalizedString` in `ViewData["Title"]`, the layout read it with `as string` → `null` | Layout uses `ViewData["Title"]?.ToString()` |
| 2 | `RegistrationTests` 08 | Only the first of three violated password rules was shown (the validation tag helper renders one error per field) | All Identity password messages are combined into one field message |
| 3 | Screenshot run (03) | A duplicate e-mail returned early, hiding the password errors | E-mail and password policy are validated together before `CreateAsync` |
| 4 | `LoginLogoutTests` 26c | The hidden `ReturnUrl` field re-rendered the raw external URL from `ModelState` (the POST still rejected it) | `ModelState` entry is cleared when the URL is not local |
| 5 | Visual audit | 13 px horizontal page overflow on the admin table: an absolutely positioned `sr-only` span escaped the scroll container | `.table-wrap { position: relative }`, tighter columns |
| 6 | Visual inspection / `DirectoryTests` 32c | SQLite sorted by code point, so "Қасымов" came after "Төлеуова" | Culture-aware SQLite collation registered by `SqliteCollationInterceptor` |
| 7 | Visual inspection | Mobile close button visible on desktop (CSS order); 403 icon covered the "0"; Kazakh sidebar labels truncated | CSS specificity fix, icon moved, sidebar widened to 288 px |

## Independent re-audit (second review)

The project was reviewed again without relying on the first report:

- **Fresh clone** of the committed repository: `dotnet restore`, `dotnet tool restore`, `dotnet build` (0 warnings), the README's
  `dotnet ef database update …` (all 8 tables + history created), `dotnet run --project … --launch-profile http` (pages and static files 200),
  integration tests 118/118 at that commit.
- **Mutation checks** (security code deliberately broken in the clone, then restored) — each change made tests fail:

  | Mutation | Tests that failed |
  |---|---|
  | Remove `[Authorize(Roles = Admin)]` from `Delete` | 17 (Student direct POST) |
  | Remove the server-side target-role check | 21 (Admin deletes Admin) |
  | Remove `[Authorize]` from `StudentsController` | 02/03 (2 cases) |
  | Assign `Admin` instead of `Student` at registration | 04, 10, 11, XSS test |
  | `lockoutOnFailure: false` | 14 |
  | Drop the `IsLocalUrl` check on login | 26 (4 cases) |

- New defects found and fixed in this review:

  | # | Found by | Problem | Fix |
  |---|---|---|---|
  | 8 | Code review + HTTP probe | Account enumeration: after 6 attempts an existing e-mail said "account locked", an unknown one said "invalid" | One generic message for wrong credentials and lockout (lockout still logged); test 14b |
  | 9 | HTTP probe | `GET /Profile/Edit` returned 404, reachable by switching language after a failed profile save | GET `Edit` redirects to `/Profile`; regression test |
  | 10 | Strengthened localization audit | `data-val-required` of "Remember me" had the framework's English text (implicit `[Required]` on `bool`) | Explicit localized `[Required]`; `data-val-*` now audited |
  | 11 | Link/button crawler | Switching language on a 404 page went to `/Error/404` instead of the requested URL | Language menu uses `IStatusCodeReExecuteFeature.OriginalPath` |
  | 12 | Visual check at 390 px | Guests on phones had no Login button in the top bar | Icon Login button with accessible name on small screens |
  | 13 | Screenshot review | Short paths in `<code>` wrapped mid-word ("/St" + "udents") | `overflow-wrap: anywhere` instead of `word-break: break-all` |

## Known limitations

- `GET /Account/Logout` answers **404** (there is simply no GET endpoint) rather than 405. The requirement — a GET never signs the user out — is met and tested.
- With the Kazakh collation, Cyrillic names are listed before Latin names (ICU's Kazakh script order).
- The registration chart shows only real rows; in a fresh database all registrations fall on the same day, so a single bar is drawn.
- The CI workflow is untested until the repository is pushed to GitHub (no Linux run was possible locally, so font-dependent layout on Linux is unverified).
- The explicit `[ValidateAntiForgeryToken]` attributes are backed by a global `AutoValidateAntiforgeryTokenAttribute`, so removing one attribute alone is not detected by a test (intentional defence in depth).
