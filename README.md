# StudentAccessManagement

**Author:** Aida
**Course work:** Week 5 Assignment — «ASP.NET Core Identity жүйесі арқылы тіркелу, кіру және рөлдік рұқсаттарды іске асыру»
(Registration, sign-in and role-based permissions with ASP.NET Core Identity)

An ASP.NET Core MVC student portal where people register, sign in and get
permissions from their role: **Students** browse the student directory, and only an
**Admin** can delete student accounts. Every rule is enforced on the server.
The interface is available in Kazakh (default), Russian and English, with Light, Dark and System themes.

![Home page](docs/screenshots/01-home-light.png)

---

## Contents

- [Project description](#project-description)
- [Learning objectives](#learning-objectives)
- [Features](#features)
- [Technology stack](#technology-stack)
- [Architecture](#architecture)
- [Database structure](#database-structure)
- [Authentication](#authentication)
- [Authorization](#authorization)
- [Roles and permissions](#roles-and-permissions)
- [Installation](#installation)
- [Running tests](#running-tests)
- [Screenshots](#screenshots)
- [Security features](#security-features)
- [Conclusion](#conclusion)

## Project description

StudentAccessManagement demonstrates the complete ASP.NET Core Identity workflow:

1. A visitor **registers**. The form is validated on the server (`ModelState`), the password is hashed by Identity, and the server — never the form — assigns the **Student** role.
2. The user **signs in** with `SignInManager` (with lockout after five failed attempts) and **signs out** with a POST request protected by an antiforgery token.
3. **Students** can open the dashboard, the student directory, student details and their own profile.
4. An **Admin** (created from User Secrets / environment variables, never hard-coded) additionally sees statistics, the Roles and Permissions page, and can **delete Student accounts**. A Student cannot delete anyone — not even by sending a hand-made POST request.

## Learning objectives

- Integrate ASP.NET Core Identity with EF Core and SQLite (`IdentityUser`, `IdentityDbContext`, migrations).
- Use `UserManager`, `SignInManager` and `RoleManager` correctly.
- Seed roles idempotently at start-up and configure the first administrator securely.
- Protect actions with `[Authorize]`, `[Authorize(Roles = "Admin")]` and `[ValidateAntiForgeryToken]`.
- Understand why hiding a button is **not** authorization, and prove it with tests.
- Validate input with Data Annotations and `ModelState`; avoid overposting with view models.

## Features

| Area | What is implemented |
|---|---|
| Registration | First/last name, e-mail, password + confirmation, live password-rule checklist, password visibility toggle, server-side validation, duplicate e-mail check, Student role assigned in one DB transaction |
| Login / Logout | Remember me, generic error message (no account enumeration), lockout after 5 failures, safe `ReturnUrl`, POST-only logout |
| Student dashboard | Greeting, name, role, registration date, last sign-in, number of students, permissions, shortcuts |
| Admin dashboard | Total users, students, administrators, registrations in the last 7 days, locked accounts, 14-day registration chart (SVG, from real rows, with empty state), recent students |
| Student directory | Initials avatars, search (case-insensitive also for Kazakh/Russian letters), sorting by name/date (Kazakh alphabetical order), pagination, details page; e-mail and sign-in data visible to Admin only |
| Deletion | Admin only, confirmation dialog, server-side role check of the target, cannot delete Admins or yourself |
| Profile | View own data, edit first/last name, change password (current password required) |
| Roles and Permissions | Role cards with live user counts and a permission matrix |
| Error pages | Localized 403, 404, 405, 400 and 500 pages without technical details |
| UI | Custom "Emerald & Sage" design, collapsible sidebar, custom SVG icons, toasts, dialogs, responsive tables, keyboard support, reduced-motion support |
| Localization | Kazakh (default), Russian, English — all UI text, validation and Identity errors, JavaScript messages, plurals and dates |
| Themes | Light, Dark, System; stored in `localStorage`; follows OS changes; no flash on load |

## Technology stack

| | |
|---|---|
| Framework | .NET 10 (SDK 10.0.401), ASP.NET Core MVC, C# |
| Identity & data | ASP.NET Core Identity, Entity Framework Core 10.0.15, SQLite |
| UI | Razor views, hand-written CSS (design tokens), vanilla JavaScript, jQuery Validation (unobtrusive client-side validation only) |
| Localization | ASP.NET Core Localization with `.resx` resources (kk-KZ, ru-RU, en-US) |
| Tests | xUnit 2.9, `WebApplicationFactory` (Microsoft.AspNetCore.Mvc.Testing 10.0.15), AngleSharp, Playwright for .NET 1.65.1 |
| Tooling | local `dotnet-ef` 10.0.15 tool manifest, GitHub Actions |

## Architecture

```text
StudentAccessManagement/
├── .config/dotnet-tools.json        local dotnet-ef tool
├── .github/workflows/ci.yml         build + tests
├── StudentAccessManagement.sln
├── src/StudentAccessManagement.Web/
│   ├── Controllers/                 Home, Account, Dashboard, Students, Profile, Admin, Settings
│   ├── Data/                        AppDbContext, IdentitySeeder, migrations runner, SQLite collation
│   ├── Models/                      ApplicationUser (IdentityUser + FirstName, LastName, CreatedAt, LastLoginAt)
│   ├── ViewModels/                  Account, Students, Dashboard, Profile, Admin (no entity is bound from forms)
│   ├── Services/                    StudentDirectoryService, security headers, claims factory, toasts
│   ├── Localization/                SharedResource, localized Identity errors, plurals, date formatting
│   ├── Resources/Localization/      SharedResource.kk-KZ.resx / ru-RU.resx / en-US.resx
│   ├── Migrations/                  InitialCreate (committed)
│   ├── Views/                       Razor views and partials
│   └── wwwroot/                     css/site.css, js/site.js, js/theme-init.js, icons/sprite.svg
├── tests/StudentAccessManagement.Tests/     xUnit + WebApplicationFactory (HTTP + database)
├── tests/StudentAccessManagement.E2ETests/  Playwright browser tests + screenshot capture
└── docs/                            architecture.md, testing.md, reflection.md, screenshots/
```

Diagrams of the request lifecycle, authentication, authorization and registration flows are in
[docs/architecture.md](docs/architecture.md).

## Database structure

`AppDbContext : IdentityDbContext<ApplicationUser>` creates the standard Identity schema with the
`InitialCreate` migration:

| Table | Purpose |
|---|---|
| `AspNetUsers` | Accounts. Extra columns: `FirstName`, `LastName`, `CreatedAt`, `LastLoginAt`, `NormalizedFullName` (upper-case name used for Unicode-aware search) |
| `AspNetRoles` | `Admin`, `Student` |
| `AspNetUserRoles` | Which user has which role |
| `AspNetUserClaims`, `AspNetRoleClaims` | Claims (part of Identity, not used by custom code) |
| `AspNetUserLogins`, `AspNetUserTokens` | External logins and tokens (part of Identity) |
| `__EFMigrationsHistory` | Applied migrations |

The SQLite file (`src/StudentAccessManagement.Web/StudentAccessManagement.db`) is created locally and is **never committed** (`*.db` in `.gitignore`).

## Authentication

- `UserManager.CreateAsync(user, password)` stores a PBKDF2 password hash (Identity V3 format); plain-text passwords are never stored or logged.
- `SignInManager.PasswordSignInAsync(..., lockoutOnFailure: true)` signs users in; five wrong passwords lock the account for 15 minutes.
- Wrong e-mail, wrong password and a locked account all produce the **same** message, so the login form never reveals which e-mail addresses are registered.
- The authentication cookie `StudentAccess.Auth` is `HttpOnly`, `SameSite=Lax`, and `Secure` outside Development; sliding expiration of 8 hours.
- `LoginPath = /Account/Login`, `AccessDeniedPath = /Account/AccessDenied`.
- `ReturnUrl` is accepted only when `Url.IsLocalUrl` is true (open-redirect protection).
- Logout is `[HttpPost] [Authorize] [ValidateAntiForgeryToken]` and calls `SignInManager.SignOutAsync()`.

## Authorization

| Where | Rule |
|---|---|
| `StudentsController` | `[Authorize]` — every signed-in user (Student **and** Admin) can open the directory and details |
| `StudentsController.Delete` | `[HttpPost] [Authorize(Roles = RoleNames.Admin)] [ValidateAntiForgeryToken]` (`RoleNames.Admin == "Admin"`) plus a server-side check that the target is a Student, not an Admin and not the current user |
| `AdminController` | `[Authorize(Roles = RoleNames.Admin)]` on the whole controller |
| `DashboardController`, `ProfileController` | `[Authorize]` |
| Global | `AutoValidateAntiforgeryTokenAttribute` for every unsafe HTTP method |

The views hide Delete buttons from Students, but that is only cosmetic — the tests send direct POST
requests with a valid antiforgery token and confirm the server refuses them.

## Roles and permissions

| Resource | Guest | Student | Admin |
|---|:---:|:---:|:---:|
| Home | ✓ | ✓ | ✓ |
| Register / Login | ✓ | — | — |
| Dashboard | — | ✓ | ✓ |
| Students Directory / Details | — | ✓ | ✓ |
| Own Profile / Change Password | — | ✓ | ✓ |
| Delete Student | — | — | ✓ |
| Admin Dashboard / Roles and Permissions | — | — | ✓ |
| Logout | — | ✓ | ✓ |

The technical role names stay `Admin` and `Student`; their labels are translated
(Әкімші / Администратор / Administrator, Студент / Студент / Student).
There is intentionally no UI for assigning roles: registration always gives `Student`,
and the first `Admin` comes from secure configuration.

## Installation

### Prerequisites

- .NET 10 SDK (tested with 10.0.401): `dotnet --list-sdks`
- Git
- For the browser tests only: PowerShell (`pwsh`) is optional — the test fixture installs Chromium itself.

### 1. Restore and build

```bash
git clone <your-repository-url> StudentAccessManagement
cd StudentAccessManagement
dotnet restore
dotnet tool restore          # installs the local dotnet-ef 10.0.15
dotnet build
```

### 2. Secret configuration

`appsettings.json` contains **no secrets**. The connection string is a local SQLite file name only.

### 3. Admin configuration

The seeder reads four keys. If `SeedAdmin:Email` or `SeedAdmin:Password` is missing, the roles are still
created, a warning is logged, and **no default admin is invented**. An existing Student account with the same
e-mail is **not** promoted to Admin.

**Option A — User Secrets (recommended for development).** Values are stored in your user profile, outside the repository:

```bash
dotnet user-secrets set "SeedAdmin:Email" "admin@example.com" --project src/StudentAccessManagement.Web
dotnet user-secrets set "SeedAdmin:Password" "<Choose-A-Strong-Password-1!>" --project src/StudentAccessManagement.Web
dotnet user-secrets set "SeedAdmin:FirstName" "Dana" --project src/StudentAccessManagement.Web
dotnet user-secrets set "SeedAdmin:LastName" "Nurlanova" --project src/StudentAccessManagement.Web
dotnet user-secrets list --project src/StudentAccessManagement.Web
```

**Option B — environment variables** (any environment, e.g. a server):

```powershell
# PowerShell
$env:SeedAdmin__Email = "admin@example.com"
$env:SeedAdmin__Password = "<Choose-A-Strong-Password-1!>"
$env:SeedAdmin__FirstName = "Dana"
$env:SeedAdmin__LastName = "Nurlanova"
```

```bash
# bash
export SeedAdmin__Email="admin@example.com"
export SeedAdmin__Password="<Choose-A-Strong-Password-1!>"
export SeedAdmin__FirstName="Dana"
export SeedAdmin__LastName="Nurlanova"
```

The password must satisfy the policy: at least 8 characters with an upper-case letter, a lower-case letter, a digit and a special character.
The admin is created once, on the first start after configuration; changing the secret later does not change an existing account's password.

### 4. Database migrations

The `InitialCreate` migration is already in `src/StudentAccessManagement.Web/Migrations` — **do not run
`migrations add InitialCreate` again**. Apply it with:

```bash
dotnet ef database update --project src/StudentAccessManagement.Web --startup-project src/StudentAccessManagement.Web
```

The application also applies pending migrations automatically at start-up (`Database:ApplyMigrationsOnStartup`, default `true`).
`EnsureCreated` is never used. A future schema change would be added as a *new* migration, e.g.
`dotnet ef migrations add AddSomething --project src/StudentAccessManagement.Web --startup-project src/StudentAccessManagement.Web`.

### 5. Running the application

```bash
dotnet run --project src/StudentAccessManagement.Web --launch-profile http
# → http://localhost:5083

dotnet run --project src/StudentAccessManagement.Web --launch-profile https
# → https://localhost:7260 (requires a trusted dev certificate: dotnet dev-certs https --trust)
```

### Demonstration procedure

**Student**
1. Open `/Account/Register`, create an account (e.g. *Aigerim Seitkali*, `aigerim@example.com`).
2. You are signed in and land on the Student dashboard with the **Student** badge.
3. Open **Student directory** — names, role and registration date are listed; there are **no Delete buttons**.
4. Type `/Admin` in the address bar — the **403 Access denied** page explains that the Student role is not allowed.
5. Sign out from the user menu (top right).

**Admin**
1. Configure the admin (step 3) and start the app.
2. Sign in with the configured e-mail and password — you land on the **Admin dashboard** (statistics + chart).
3. Open **Student management** — e-mail, last sign-in, status and **Delete** buttons are visible.
4. Click **Delete** → a confirmation dialog appears → confirm → a success toast appears and the student is gone.
5. Open **Roles and permissions** to see the role counts and the permission matrix.

**Language and theme:** the globe button switches Қазақша / Русский / English (stored in a cookie, you stay on the same page);
the sun/moon button switches Light / Dark / System (stored in `localStorage`).

## Running tests

```bash
dotnet test                                         # both test projects
dotnet test tests/StudentAccessManagement.Tests     # 123 integration tests (~7 s)
dotnet test tests/StudentAccessManagement.E2ETests  # 26 browser tests + 1 gated screenshot test (~6 min)
```

- Integration tests host the app in memory with `WebApplicationFactory`, in the production-like `Testing`
  environment (HTTPS, Secure cookies, exception handler) and a **new temporary SQLite file per test class**.
- Browser tests start the real app (Kestrel) on a free port with its own temporary database and drive Chromium with Playwright.
  Chromium is installed automatically on first run (`playwright install chromium`).
- No test touches your development database.

Regenerate the documentation screenshots (writes `docs/screenshots/*.png`):

```powershell
$env:SAM_CAPTURE_SCREENSHOTS = "1"
dotnet test tests/StudentAccessManagement.E2ETests --filter "FullyQualifiedName~ScreenshotCaptureTests"
Remove-Item Env:SAM_CAPTURE_SCREENSHOTS
```

The full test matrix with actual results and HTTP/database evidence is in [docs/testing.md](docs/testing.md).

## Screenshots

All screenshots were captured from the running application by `ScreenshotCaptureTests` with fictional users.
Each one is taken only after assertions confirm the scenario really happened.

| # | Screenshot | Shows |
|---|---|---|
| 01 | [Home (light)](docs/screenshots/01-home-light.png) | Public landing page |
| 02 | [Register](docs/screenshots/02-register.png) | Filled form, masked password, live password rules |
| 03 | [Register validation](docs/screenshots/03-register-validation.png) | Server-side errors: duplicate e-mail + Identity password rules |
| 04 | [Register success](docs/screenshots/04-register-success.png) | Signed in after registration, Student badge, welcome toast |
| 05 | [Login](docs/screenshots/05-login.png) | Login form |
| 06 | [Guest redirect](docs/screenshots/06-guest-login-redirect.png) | Guest opening `/Students` is sent to Login with `ReturnUrl` |
| 07 | [Student dashboard](docs/screenshots/07-student-dashboard.png) | Real user data, permissions, shortcuts |
| 08 | [Student directory](docs/screenshots/08-student-directory-no-delete.png) | Directory as Student — no Delete controls |
| 09 | [Student access denied](docs/screenshots/09-student-access-denied.png) | Student opening `/Admin` → 403 |
| 10 | [Admin dashboard](docs/screenshots/10-admin-dashboard.png) | Statistics and registration chart |
| 11 | [Admin students](docs/screenshots/11-admin-students-with-delete.png) | Management view with Delete buttons |
| 12 | [Delete confirmation](docs/screenshots/12-admin-delete-confirmation.png) | Confirmation dialog |
| 13 | [Delete success](docs/screenshots/13-admin-delete-success.png) | Success toast; the deleted student no longer appears |
| 14 | [Roles and permissions](docs/screenshots/14-roles-permissions.png) | Role counts and permission matrix |
| 15 | [Profile](docs/screenshots/15-profile.png) | Own profile and edit form |
| 16 | [Dark mode](docs/screenshots/16-dark-mode.png) | Admin dashboard in the dark theme |
| 17 | [Kazakh](docs/screenshots/17-kazakh-localization.png) | Directory in Kazakh |
| 18 | [Russian](docs/screenshots/18-russian-localization.png) | Directory in Russian |
| 19 | [English](docs/screenshots/19-english-localization.png) | Directory in English |
| 20 | [Mobile](docs/screenshots/20-mobile.png) | 390×844 layout with stacked rows |

<p>
  <img src="docs/screenshots/08-student-directory-no-delete.png" alt="Student directory without Delete" width="49%">
  <img src="docs/screenshots/11-admin-students-with-delete.png" alt="Admin directory with Delete" width="49%">
</p>
<p>
  <img src="docs/screenshots/09-student-access-denied.png" alt="403 for a Student" width="49%">
  <img src="docs/screenshots/12-admin-delete-confirmation.png" alt="Delete confirmation" width="49%">
</p>

## Security features

- Identity password hashing (PBKDF2); strong password policy; unique e-mail; lockout after 5 failures without revealing which accounts exist.
- Server-side authorization with `[Authorize]` / `[Authorize(Roles = "Admin")]`; target role re-checked before deletion.
- CSRF protection: `[ValidateAntiForgeryToken]` on every POST action plus a global `AutoValidateAntiforgeryTokenAttribute`; antiforgery cookie `HttpOnly`, `SameSite=Strict`.
- Auth cookie `HttpOnly`, `SameSite=Lax`, `Secure` outside Development; security stamp re-validated every minute.
- Open-redirect protection with `Url.IsLocalUrl` / `LocalRedirect` (login, language switch, delete return URL).
- Overposting protection: dedicated view models; `ApplicationUser` is never bound from a form; the role is never read from the request.
- HTTPS redirection; HSTS outside Development; `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy` and a strict `Content-Security-Policy` (no inline scripts or styles).
- Razor HTML encoding; LINQ queries only (parameterized SQL).
- Production error page without stack traces (verified with a test that throws an exception).
- Secrets only in User Secrets / environment variables; `.gitignore` excludes `*.db`, `secrets.json`, `.env`, certificates.
- Logging with `ILogger` records user ids and Identity error *codes* — never passwords, hashes, tokens or cookies (verified by a test that scans the log).
- Privacy: Students see only names, role and registration date of other students; e-mail and sign-in data are visible to Admin only.

## Conclusion

The main lesson of this project is that **authorization must happen on the server**. Hiding the Delete
button is only a convenience; the integration tests send a real POST request from a Student with a valid
antiforgery token and confirm the response is a redirect to Access Denied (403) while the target account is
still in the database.

A real problem met during development: when a weak password was submitted, only **one** of the three violated
Identity rules was shown. `ModelState` contained all three errors for the `Password` key, but the validation tag
helper displays only the first error of a field, and a duplicate e-mail also stopped the check early. The fix was to
validate the e-mail and the password together and combine all Identity password messages into one localized field
message. The full description (in Kazakh) is in [docs/reflection.md](docs/reflection.md).

---


Designed & Developed by Aida
