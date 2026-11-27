# Architecture — StudentAccessManagement

Author: Aida · Week 5 assignment

## MVC architecture

The application is a single ASP.NET Core MVC project (`src/StudentAccessManagement.Web`) with server-rendered
Razor views. There is no SPA framework; JavaScript only enhances the pages (theme, menus, dialogs, password helpers).

| Layer | Folder | Responsibility |
|---|---|---|
| Controllers | `Controllers/` | Receive the request, check `ModelState`, call Identity/services, choose a view or redirect |
| View models | `ViewModels/` | The only types bound from forms (overposting protection) and the data the views display |
| Views | `Views/` | Razor templates; all text comes from `IStringLocalizer<SharedResource>` |
| Domain model | `Models/ApplicationUser.cs` | `IdentityUser` + `FirstName`, `LastName`, `CreatedAt`, `LastLoginAt` |
| Data | `Data/` | `AppDbContext`, migrations runner, `IdentitySeeder`, SQLite collation |
| Services | `Services/` | `StudentDirectoryService` (queries), claims factory, security headers, toasts |
| Localization | `Localization/`, `Resources/Localization/` | Cultures, `.resx` files, localized Identity errors, plurals, dates |

```mermaid
flowchart LR
    Browser -->|HTTP request| Controllers
    Controllers -->|binds| ViewModels
    Controllers -->|UserManager / SignInManager / RoleManager| Identity[ASP.NET Core Identity]
    Controllers --> Services[StudentDirectoryService]
    Identity --> Db[(AppDbContext<br/>SQLite)]
    Services --> Db
    Controllers -->|model| Views[Razor views]
    Views -->|IStringLocalizer| Resx[SharedResource.kk/ru/en.resx]
    Views -->|HTML| Browser
```

## Request lifecycle

The middleware order in `Program.cs`:

```mermaid
flowchart TD
    A[Request] --> B{Production-like?}
    B -- yes --> C[UseExceptionHandler /Error/500<br/>UseHsts]
    B -- Development --> D[Developer exception page]
    C --> E[UseStatusCodePagesWithReExecute /Error/code]
    D --> E
    E --> F[UseHttpsRedirection]
    F --> G[Security headers<br/>CSP, X-Frame-Options, nosniff, Referrer-Policy]
    G --> H[UseRequestLocalization<br/>query string → culture cookie → kk-KZ]
    H --> I[UseRouting]
    I --> J[UseAuthentication<br/>reads StudentAccess.Auth cookie → ClaimsPrincipal]
    J --> K[UseAuthorization<br/>evaluates Authorize attributes]
    K --> L[MVC endpoint<br/>antiforgery filter → action → view]
    L --> M[Response]
```

At start-up, before the first request, `InitializeDatabaseAsync()` applies pending EF Core migrations
(`Database.MigrateAsync`, never `EnsureCreated`) and runs `IdentitySeeder`.

## Identity services

Registered with `AddIdentity<ApplicationUser, IdentityRole>()` and `AddEntityFrameworkStores<AppDbContext>()`:

| Service | Used for |
|---|---|
| `UserManager<ApplicationUser>` | `CreateAsync` (hashes the password), `AddToRoleAsync`, `FindByEmailAsync`, `GetRolesAsync`, `IsInRoleAsync`, `UpdateAsync`, `ChangePasswordAsync`, `DeleteAsync` |
| `SignInManager<ApplicationUser>` | `PasswordSignInAsync` (with lockout), `SignInAsync` after registration, `RefreshSignInAsync` after profile/password changes, `SignOutAsync` |
| `RoleManager<IdentityRole>` | `RoleExistsAsync` / `CreateAsync` in the seeder |
| `LocalizedIdentityErrorDescriber` | Translates Identity error messages (password rules, duplicate e-mail, …) |
| `AppClaimsPrincipalFactory` | Adds first/last name claims to the cookie for the layout |

Options: password ≥ 8 characters with upper, lower, digit and special character; unique e-mail;
lockout after 5 failures for 15 minutes; security stamp re-validated every minute.

## Authentication flow

```mermaid
sequenceDiagram
    actor U as User
    participant A as AccountController
    participant S as SignInManager
    participant M as UserManager
    participant DB as SQLite
    U->>A: POST /Account/Login (Email, Password, ReturnUrl, token)
    A->>A: [ValidateAntiForgeryToken], ModelState.IsValid
    A->>A: Url.IsLocalUrl(ReturnUrl)? else drop it
    A->>S: PasswordSignInAsync(email, password, remember, lockoutOnFailure: true)
    S->>M: find user, verify hash, check lockout
    M->>DB: AspNetUsers
    alt success
        S-->>A: Succeeded (+ Set-Cookie StudentAccess.Auth)
        A->>M: LastLoginAt = now, UpdateAsync
        A-->>U: 302 LocalRedirect(ReturnUrl) or /Dashboard
    else locked out
        A-->>U: 200 form + lockout message
    else wrong e-mail or password
        A-->>U: 200 form + one generic message
    end
    U->>A: POST /Account/Logout (token)
    A->>S: SignOutAsync()
    A-->>U: 302 / (cookie removed)
```

## Registration flow

```mermaid
flowchart TD
    A[POST /Account/Register<br/>RegisterViewModel — no Role field] --> B{Antiforgery token valid?}
    B -- no --> X[400 Bad Request]
    B -- yes --> C{Already signed in?}
    C -- yes --> D[302 /Dashboard]
    C -- no --> E{ModelState.IsValid?<br/>Required, StringLength, EmailAddress, Compare}
    E -- no --> V[200 form with localized errors]
    E -- yes --> F[Check duplicate e-mail<br/>+ run Identity password validators]
    F -- errors --> V
    F -- ok --> G[BEGIN TRANSACTION]
    G --> H[UserManager.CreateAsync → password hash]
    H -- failed --> R[ROLLBACK → form with errors]
    H -- ok --> I[UserManager.AddToRoleAsync user, Student]
    I -- failed --> R
    I -- ok --> J[COMMIT]
    J --> K[SignInManager.SignInAsync<br/>LastLoginAt = now]
    K --> L[302 /Dashboard + welcome toast]
```

## Authorization flow

```mermaid
flowchart TD
    A[Request to an action] --> B{Has Authorize attribute?}
    B -- no --> OK[Run action]
    B -- yes --> C{Authenticated?}
    C -- no --> L[302 /Account/Login?ReturnUrl=…]
    C -- yes --> D{Roles required?}
    D -- no --> OK
    D -- yes --> E{User in role Admin?}
    E -- no --> F[302 /Account/AccessDenied → 403 page]
    E -- yes --> G{POST? antiforgery token valid?}
    G -- no --> X[400 Bad Request]
    G -- yes --> OK
    OK --> H{Delete action?}
    H -- yes --> I{Target exists, is Student,<br/>not Admin, not self?}
    I -- no --> T[302 back + error toast, nothing deleted]
    I -- yes --> J[UserManager.DeleteAsync → 302 back + success toast]
```

Authorization filters run before the antiforgery filter, so a Student's delete request is refused by the role check
even when it carries a valid token (see the HTTP evidence in [testing.md](testing.md)).

## Database relationships

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : has
    AspNetRoles ||--o{ AspNetUserRoles : grants
    AspNetUsers ||--o{ AspNetUserClaims : has
    AspNetRoles ||--o{ AspNetRoleClaims : has
    AspNetUsers ||--o{ AspNetUserLogins : has
    AspNetUsers ||--o{ AspNetUserTokens : has

    AspNetUsers {
        string Id PK
        string UserName
        string NormalizedUserName
        string Email
        string NormalizedEmail
        string PasswordHash
        string SecurityStamp
        string FirstName
        string LastName
        string NormalizedFullName
        datetime CreatedAt
        datetime LastLoginAt
        datetimeoffset LockoutEnd
        int AccessFailedCount
    }
    AspNetRoles {
        string Id PK
        string Name "Admin or Student"
        string NormalizedName
    }
    AspNetUserRoles {
        string UserId PK, FK
        string RoleId PK, FK
    }
```

Deleting a user cascades to `AspNetUserRoles`, claims, logins and tokens (configured by `IdentityDbContext`).

## Role-based access control

| Controller / action | Attribute | Guest | Student | Admin |
|---|---|:---:|:---:|:---:|
| `Home.Index`, error pages | `[AllowAnonymous]` | ✓ | ✓ | ✓ |
| `Account.Register`, `Account.Login` | `[AllowAnonymous]`; signed-in users are redirected | ✓ | → Dashboard | → Dashboard |
| `Account.Logout` | `[HttpPost, Authorize, ValidateAntiForgeryToken]` | — | ✓ | ✓ |
| `Dashboard.Index` | `[Authorize]` (Admin is redirected to `Admin.Index`) | — | ✓ | ✓ |
| `Students.Index`, `Students.Details` | `[Authorize]` on the controller | — | ✓ | ✓ |
| `Students.Delete` | `[HttpPost, Authorize(Roles = RoleNames.Admin), ValidateAntiForgeryToken]` + target check | — | — | ✓ |
| `Profile.*` | `[Authorize]`; binds only `EditProfileViewModel` / `ChangePasswordViewModel` | — | ✓ | ✓ |
| `Admin.Index`, `Admin.Roles` | `[Authorize(Roles = RoleNames.Admin)]` on the controller | — | — | ✓ |
| `Settings.SetLanguage` | `[HttpPost, AllowAnonymous, ValidateAntiForgeryToken]`, local return URL only | ✓ | ✓ | ✓ |

Roles are assigned only by the server: registration always adds `Student`; the first `Admin` is created by
`IdentitySeeder` from `SeedAdmin:*` configuration (User Secrets or environment variables). There is no endpoint
that changes roles.

## Localization and theming

- `RequestLocalizationOptions`: supported cultures `kk-KZ` (default), `ru-RU`, `en-US`; providers: query string, then
  the `.AspNetCore.Culture` cookie (the browser's `Accept-Language` is deliberately ignored so Kazakh stays the default).
- One `SharedResource` with three `.resx` files (325 keys). There is no neutral `.resx`, so a missing translation would
  appear as its key — the tests look for that.
- Data Annotations, model-binding messages and Identity errors use the same resources.
- Plural forms use `{key}.One/.Few/.Many`, chosen per language (`LocalizerExtensions.Plural`).
- Dates are formatted with the current culture (`DateDisplay`).
- Themes are CSS custom properties on `:root` / `:root[data-theme="dark"]`; every background token has an `on-*` text token.
  `theme-init.js` runs before the stylesheet to avoid a flash; `site.js` handles the menu, `localStorage` and
  `prefers-color-scheme` changes.
