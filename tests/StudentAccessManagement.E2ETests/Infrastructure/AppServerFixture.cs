using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace StudentAccessManagement.E2ETests.Infrastructure;

[CollectionDefinition(Name)]
public class AppCollection : ICollectionFixture<AppServerFixture>
{
    public const string Name = "Running application";
}

/// <summary>
/// Starts the real application (Kestrel) with a temporary SQLite database and a
/// random administrator password, installs/launches Chromium, and stops everything afterwards.
/// </summary>
public sealed partial class AppServerFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@e2e.local";
    public const string StudentPassword = "Student#2026";

    private readonly StringBuilder _serverOutput = new();
    private Process? _server;
    private string _databasePath = string.Empty;

    public string AdminPassword { get; } = $"Aa1!{Guid.NewGuid():N}";
    public string BaseUrl { get; private set; } = string.Empty;
    public IPlaywright Playwright { get; private set; } = default!;
    public IBrowser Browser { get; private set; } = default!;

    public static string RepositoryRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StudentAccessManagement.sln")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
        }
    }

    public string ServerOutput
    {
        get { lock (_serverOutput) { return _serverOutput.ToString(); } }
    }

    public async Task InitializeAsync()
    {
        var exitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Playwright browser installation failed with exit code {exitCode}");
        }

        await StartServerAsync();
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    private async Task StartServerAsync()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var webProject = Path.Combine(RepositoryRoot, "src", "StudentAccessManagement.Web");
        var dll = Path.Combine(webProject, "bin", configuration, "net10.0", "StudentAccessManagement.Web.dll");
        if (!File.Exists(dll))
        {
            throw new FileNotFoundException("Build the web project before running the E2E tests.", dll);
        }

        var port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";
        _databasePath = Path.Combine(Path.GetTempPath(), $"studentaccess-e2e-{Guid.NewGuid():N}.db");

        var start = new ProcessStartInfo("dotnet", $"\"{dll}\"")
        {
            WorkingDirectory = webProject, // content root: Views, wwwroot, appsettings.json
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = BaseUrl;
        start.Environment["ConnectionStrings__DefaultConnection"] = $"Data Source={_databasePath}";
        start.Environment["SeedAdmin__Email"] = AdminEmail;
        start.Environment["SeedAdmin__Password"] = AdminPassword;
        start.Environment["SeedAdmin__FirstName"] = "Dana";
        start.Environment["SeedAdmin__LastName"] = "Nurlanova";
        start.Environment["Logging__LogLevel__Default"] = "Warning";

        _server = Process.Start(start) ?? throw new InvalidOperationException("Could not start the application");
        _server.OutputDataReceived += (_, e) => { lock (_serverOutput) { _serverOutput.AppendLine(e.Data); } };
        _server.ErrorDataReceived += (_, e) => { lock (_serverOutput) { _serverOutput.AppendLine(e.Data); } };
        _server.BeginOutputReadLine();
        _server.BeginErrorReadLine();

        using var http = new HttpClient();
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            if (_server.HasExited)
            {
                throw new InvalidOperationException($"The application exited early:\n{ServerOutput}");
            }

            try
            {
                if ((await http.GetAsync(BaseUrl)).StatusCode == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // not listening yet
            }

            await Task.Delay(300);
        }

        throw new TimeoutException($"The application did not start in time:\n{ServerOutput}");
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>New isolated browser context (separate cookies/localStorage = separate user session).</summary>
    public async Task<IBrowserContext> NewContextAsync(string theme = "light", string culture = "kk-KZ", int width = 1366, int height = 768)
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height },
            BaseURL = BaseUrl,
            ColorScheme = ColorScheme.Light,
            Locale = "en-US" // the browser language must not influence the app (Kazakh is the default)
        });
        await context.AddInitScriptAsync($"try {{ if (!localStorage.getItem('sam-theme')) localStorage.setItem('sam-theme', '{theme}'); }} catch (e) {{ }}");
        await context.AddCookiesAsync([new Microsoft.Playwright.Cookie { Name = ".AspNetCore.Culture", Value = $"c={culture}|uic={culture}", Url = BaseUrl }]);
        return context;
    }

    // ------------------------------------------------------------ HTTP helpers (fast test data)

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    /// <summary>Registers a student through the real registration form (HTTP), returns the e-mail.</summary>
    public async Task<string> RegisterStudentAsync(string firstName, string lastName, string? email = null)
    {
        email ??= $"{Guid.NewGuid():N}@example.com";
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        var form = await http.GetStringAsync("/Account/Register");
        var token = WebUtility.HtmlDecode(TokenRegex().Match(form).Groups[1].Value);
        var response = await http.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FirstName"] = firstName,
            ["LastName"] = lastName,
            ["Email"] = email,
            ["Password"] = StudentPassword,
            ["ConfirmPassword"] = StudentPassword,
            ["__RequestVerificationToken"] = token
        }));
        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Registration of {email} failed: {(int)response.StatusCode}");
        }

        return email;
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        Playwright?.Dispose();

        if (_server is { HasExited: false })
        {
            _server.Kill(entireProcessTree: true);
            await _server.WaitForExitAsync();
        }

        _server?.Dispose();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { File.Delete(_databasePath + suffix); } catch (IOException) { }
        }
    }
}
