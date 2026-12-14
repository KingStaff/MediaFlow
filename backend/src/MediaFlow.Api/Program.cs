using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using static Workspace;

var b = WebApplication.CreateBuilder(args);
if (
    !b.Environment.IsDevelopment()
    && !Microsoft.EntityFrameworkCore.EF.IsDesignTime
    && (
        string.IsNullOrWhiteSpace(b.Configuration["DATABASE"])
        || b.Configuration["PUBLIC_URL"]?.StartsWith("https://") != true
    )
)
    throw new InvalidOperationException(
        "Configure DATABASE and an HTTPS PUBLIC_URL before deployment."
    );
b.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning)
    .AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
b.Services.AddDbContext<Db>(o =>
    o.UseNpgsql(
        b.Configuration["DATABASE"]
            ?? "Host=localhost;Port=5433;Username=postgres;Password=mediaflow-local"
    )
);
b.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 10;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
        o.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<Db>()
    .AddDefaultTokenProviders();
b.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.HttpOnly = true;
    if (!b.Environment.IsDevelopment())
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Events.OnRedirectToLogin = c =>
    {
        c.Response.StatusCode = 401;
        return Task.CompletedTask;
    };
});
b.Services.AddAuthorization();
b.Services.AddOpenApi();
b.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("auth", c =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            key => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }
        )
    );
});
b.Services.AddScoped<Session>();
b.Services.AddSingleton<Storage>();
b.Services.AddHostedService<Worker>();
var app = b.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<Db>().Database.Migrate();
app.Use(
    async (c, next) =>
    {
        c.Response.Headers["Referrer-Policy"] = "no-referrer";
        c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (c.Request.Path.StartsWithSegments("/api"))
        {
            c.Response.Headers.CacheControl = "private, no-store";
            if (c.Request.Method != "GET" && c.Request.Headers["X-MediaFlow"] != "1")
            {
                c.Response.StatusCode = 403;
                return;
            }
        }
        try
        {
            await next();
        }
        catch (Exception e) when (!c.Response.HasStarted)
        {
            if (c.Request.Path.StartsWithSegments("/openapi"))
                app.Logger.LogWarning(e, "OpenAPI error");
            c.Response.StatusCode = e switch
            {
                UnauthorizedAccessException
                or System.Security.Cryptography.CryptographicException => 403,
                DbUpdateException => 409,
                KeyNotFoundException => 404,
                InvalidDataException
                or FormatException
                or ArgumentException
                or InvalidOperationException
                or JsonException
                or NullReferenceException
                or BadHttpRequestException
                or TimeZoneNotFoundException => 400,
                _ => 500,
            };
            if (c.Response.StatusCode == 500)
                app.Logger.LogError("Operation failed {Error}", e.GetType().Name);
            await c.Response.WriteAsJsonAsync(
                new
                {
                    error = e is InvalidDataException
                        ? e.Message
                        : c.Response.StatusCode switch
                        {
                            403 => "Access denied or link expired",
                            409 => "Record changed. Refresh and retry.",
                            404 => "Record unavailable",
                            _ => "Could not complete request. Check inputs and retry.",
                        },
                }
            );
        }
    }
);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();
if (!string.IsNullOrEmpty(b.Configuration["PLATFORM_KEY"]))
{
    var ops = app.MapGroup("/ops")
        .AddEndpointFilter(
            async (ctx, next) =>
            {
                var key = ctx.HttpContext.Request.Headers["X-Platform-Key"].ToString();
                Session.Allow(
                    System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                        System.Text.Encoding.UTF8.GetBytes(key),
                        System.Text.Encoding.UTF8.GetBytes(b.Configuration["PLATFORM_KEY"]!)
                    )
                );
                return await next(ctx);
            }
        );
    ops.MapGet("/studios", (Db db) =>
        db
            .Studios.Select(o => new
            {
                o.Name,
                o.Id,
                o.Suspended,
                o.Demo,
            })
            .ToListAsync()
    );
    ops.MapPost("/studios/{id:guid}", async (Guid id, bool suspended, Db db) =>
    {
        var o = await db.Studios.FindAsync(id) ?? throw new KeyNotFoundException();
        o.Suspended = suspended;
        o.Revision = Guid.NewGuid();
        await db.SaveChangesAsync();
    });
}
var api = app.MapGroup("/api/v1");
api.MapGet("/health", async (Db db) => new { database = await db.Database.CanConnectAsync() });
var auth = api.MapGroup("/auth").RequireRateLimiting("auth");
auth.MapPost("/register", (Login input, Session s, SignInManager<IdentityUser> sign) =>
    Accounts.Register(input, s, sign)
);
if (app.Environment.IsDevelopment())
    auth.MapPost("/demo", (Session s, SignInManager<IdentityUser> sign) =>
        Accounts.Register(
            new(
                "demo" + Guid.NewGuid().ToString("N") + "@example.com",
                Access.Token() + "a1",
                "Blaqeye Studio",
                "Kofi Mensah"
            ),
            s,
            sign,
            true
        )
    );
auth.MapPost("/login", async (Login input, SignInManager<IdentityUser> sign) =>
{
    var r = await sign.PasswordSignInAsync(input.Email, input.Password, true, true);
    Require(r.Succeeded, "Login failed. Check credentials or try again later.");
});
auth.MapPost("/logout", async (SignInManager<IdentityUser> sign) => await sign.SignOutAsync());
auth.MapPost("/forgot-password", async (Login input, Session s) =>
{
    var u = await s.Users.FindByEmailAsync(input.Email);
    if (u != null)
    {
        var t = await s.Users.GeneratePasswordResetTokenAsync(u);
        s.Notify(
            Guid.Empty,
            input.Email,
            "Reset your password",
            "/reset-password/"
                + Uri.EscapeDataString(t)
                + "?email="
                + Uri.EscapeDataString(input.Email)
        );
        await s.Db.SaveChangesAsync();
    }
});
auth.MapPost("/reset-password", async (Login input, Session s) =>
{
    var u = await s.Users.FindByEmailAsync(input.Email) ?? throw new UnauthorizedAccessException();
    Accounts.Check(await s.Users.ResetPasswordAsync(u, input.Token, input.Password));
});
api.MapGet("/auth/me", async (HttpContext c, Session s) =>
{
    var id = s.Users.GetUserId(c.User);
    if (id == null)
        return Results.Unauthorized();
    return Results.Ok(
        await (
            from m in s.Db.Members
            join o in s.Db.Studios on m.OrganizationId equals o.Id
            where m.UserId == id && m.Role != "Inactive" && !o.Suspended
            select new
            {
                o.Id,
                o.Name,
                m.Role,
            }
        ).ToListAsync()
    );
});
api.MapPost("/enquiry/{slug}", async (string slug, Lead lead, Db db) =>
    {
        var o = await db.Studios.SingleAsync(x => x.Slug == slug && !x.Suspended);
        var w = o.Read();
        var id = Guid.NewGuid();
        Require(
            Email(lead.Client.Email)
                && !string.IsNullOrWhiteSpace(lead.Client.Name)
                && Valid(lead.Event)
        );
        w.Clients[id] = lead.Client with { Archived = false, Notes = "" };
        w.Enquiries[Guid.NewGuid()] = lead.Event with { ClientId = id, Status = "New", Cover = -1 };
        o.Write(w);
        await db.SaveChangesAsync();
    })
    .RequireRateLimiting("auth");
api.MapGet("/enquiry/{slug}", async (string slug, Db db) =>
    new
    {
        name = await db
            .Studios.Where(x => x.Slug == slug && !x.Suspended)
            .Select(x => x.Name)
            .SingleAsync(),
    }
);
api.MapPost("/access/{action}", Operations.Public).RequireRateLimiting("auth");
var studio = api.MapGroup("")
    .RequireAuthorization()
    .AddEndpointFilter(
        async (ctx, next) =>
        {
            var s = ctx.HttpContext.RequestServices.GetRequiredService<Session>();
            await s.Load(ctx.HttpContext);
            return await next(ctx);
        }
    );
studio.MapGet("/organizations/current", async (Session s) =>
{
    var o = s.Org;
    var w = s.W;
    var m = s.Me;
    if (!m.Manager)
    {
        w.Projects = w
            .Projects.Where(p => p.Value.Team.ContainsKey(m.UserId))
            .ToDictionary(p => p.Key, p => p.Value with { Amount = 0, Payments = [] });
        w.Media = w.Media.Where(a => w.Projects.ContainsKey(a.Value.ProjectId)).ToDictionary();
        w.Clients = [];
        w.Quotes = [];
        w.Enquiries = [];
        w.Packages = [];
        w.Galleries = [];
        w.History = [];
    }
    var members = await s
        .Db.Members.Where(x => x.OrganizationId == o.Id && (m.Manager || x.UserId == m.UserId))
        .ToListAsync();
    var mail = await s
        .Db.Queue.Where(x => x.OrganizationId == o.Id && m.Manager)
        .OrderByDescending(x => x.Next)
        .Take(50)
        .Select(x => new
        {
            x.Id,
            x.Email,
            x.State,
            x.Subject,
        })
        .ToListAsync();
    return new
    {
        o.Id,
        o.Name,
        o.Slug,
        o.Currency,
        o.Zone,
        o.Demo,
        o.Revision,
        limit = Limit,
        m,
        w,
        members,
        mail,
    };
});
foreach (
    var kind in new[]
    {
        "profile",
        "delete-gallery",
        "clients",
        "enquiries",
        "service-packages",
        "quotations",
        "send",
        "withdraw",
        "convert",
        "projects",
        "status",
        "assign",
        "deliverables",
        "payments",
        "galleries",
        "publish",
        "revoke",
        "settings",
        "invite",
        "members",
        "retry",
    }
)
    studio.MapPost("/" + kind, (ActionInput input, Session s) => Operations.Change(kind, input, s));
studio.MapGet("/records/{kind}", (string kind, Session s, int page = 1, int size = 25) =>
{
    Session.Allow(s.Me.Manager);
    Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100);
    var w = s.W;
    object Page<T>(Dictionary<Guid, T> records) =>
        new
        {
            page,
            size,
            total = records.Count,
            items = records.Reverse().Skip((page - 1) * size).Take(size).ToDictionary(),
        };
    return kind switch
    {
        "clients" => Page(w.Clients),
        "enquiries" => Page(w.Enquiries),
        "projects" => Page(w.Projects),
        "quotations" => Page(w.Quotes),
        "service-packages" => Page(w.Packages),
        "galleries" => Page(w.Galleries),
        "media" => Page(w.Media),
        _ => throw new KeyNotFoundException(),
    };
});
studio.MapPost("/media/upload-sessions", Uploads.Start);
studio.MapPost("/media/{id:guid}/{action}", Uploads.Process).DisableAntiforgery();
studio.MapGet("/media/{id:guid}", Uploads.Read);
api.MapGet("/shared/{id:guid}", Uploads.Shared);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");
app.Run();

record Login(
    string Email,
    string Password = "",
    string Studio = "",
    string Name = "",
    string Token = ""
);

record Lead(Client Client, Event Event);

static class Accounts
{
    public static void Check(IdentityResult r) =>
        Require(r.Succeeded, string.Join(" ", r.Errors.Select(e => e.Description)));

    public static Task Register(Login input, Session s, SignInManager<IdentityUser> sign) =>
        Register(input, s, sign, false);

    public static async Task Register(
        Login input,
        Session s,
        SignInManager<IdentityUser> sign,
        bool demo
    )
    {
        Require(Email(input.Email) && !string.IsNullOrWhiteSpace(input.Name));
        using var tx = await s.Db.Database.BeginTransactionAsync();
        var u = new IdentityUser(input.Email) { Email = input.Email };
        Check(await s.Users.CreateAsync(u, input.Password));
        if (input.Token != "")
            await s.Join(input.Token, u, input.Name);
        else
        {
            Require(!string.IsNullOrWhiteSpace(input.Studio));
            var o = new Studio { Name = input.Studio, Demo = demo };
            var w = new Workspace();
            if (demo)
                w.Demo(u.Id);
            o.Write(w);
            s.Db.Studios.Add(o);
            s.Db.Members.Add(
                new()
                {
                    OrganizationId = o.Id,
                    UserId = u.Id,
                    Email = input.Email,
                    Name = input.Name,
                }
            );
        }
        await s.Db.SaveChangesAsync();
        await tx.CommitAsync();
        await sign.SignInAsync(u, true);
    }
}

class Session(
    Db db,
    UserManager<IdentityUser> users,
    IDataProtectionProvider keys,
    IConfiguration config
)
{
    public Db Db => db;
    public UserManager<IdentityUser> Users => users;
    public Studio Org = null!;
    public Member Me = null!;
    public Workspace W = null!;
    public IDataProtector Protector => keys.CreateProtector("mediaflow.jobs");

    public async Task Load(HttpContext c)
    {
        var org = Guid.Parse(
            (
                c.Request.Method == "GET" && c.Request.Query.ContainsKey("studio")
                    ? c.Request.Query["studio"]
                    : c.Request.Headers["X-Studio"]
            ).ToString()
        );
        Me = await db.Members.FindAsync(org, users.GetUserId(c.User))
            ?? throw new UnauthorizedAccessException();
        Org = (await db.Studios.FindAsync(org))!;
        Allow(Me.Role != "Inactive" && !Org.Suspended);
        W = Org.Read();
        if (
            c.Request.Headers.TryGetValue("If-Match", out var rev)
            && rev.ToString() != Org.Revision.ToString()
        )
            throw new DbUpdateConcurrencyException();
    }

    public static void Allow(bool ok)
    {
        if (!ok)
            throw new UnauthorizedAccessException();
    }

    public Project Assigned(Guid id)
    {
        var p = W.Projects[id];
        Allow(Me.Manager || p.Team.ContainsKey(Me.UserId));
        return p;
    }

    public async Task Save(string action)
    {
        W.History.Insert(0, new(DateTime.UtcNow, Me?.Name ?? "Recipient", action));
        Org.Write(W);
        await db.SaveChangesAsync();
    }

    public void Notify(Guid org, string email, string title, string path)
    {
        db.Queue.Add(
            new()
            {
                OrganizationId = org,
                Email = email,
                Subject = title,
                Payload = Protector.Protect(
                    (config["PUBLIC_URL"] ?? "http://localhost:5173") + path
                ),
            }
        );
    }

    public string Share(string kind, Guid target, string email, DateTime expires, string role = "")
    {
        Require(Email(email), "Enter a valid email");
        var token = Access.Token();
        db.Links.Add(
            new()
            {
                Hash = Access.Digest(token),
                OrganizationId = Org.Id,
                Kind = kind,
                Target = target,
                Email = email,
                Expires = expires,
                Role = role,
            }
        );
        var path = "/" + kind + "/" + token;
        Notify(Org.Id, email, "MediaFlow " + kind, path);
        return path;
    }

    public async Task<Access> Open(string token)
    {
        var a = await db.Links.FindAsync(Access.Digest(token))
            ?? throw new UnauthorizedAccessException();
        Allow(!a.Revoked && a.Expires > DateTime.UtcNow);
        Org = (await db.Studios.FindAsync(a.OrganizationId))!;
        Allow(!Org.Suspended);
        W = Org.Read();
        return a;
    }

    public async Task Join(string token, IdentityUser u, string name)
    {
        var a = await Open(token);
        Allow(a.Kind == "invite" && u.NormalizedEmail == users.NormalizeEmail(a.Email));
        a.Revoked = true;
        db.Members.Add(
            new()
            {
                OrganizationId = Org.Id,
                UserId = u.Id,
                Email = a.Email,
                Role = a.Role,
                Name = name,
            }
        );
        Org.Write(W);
    }
}
