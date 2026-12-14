using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

class Db(DbContextOptions<Db> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Studio> Studios => Set<Studio>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Access> Links => Set<Access>();
    public DbSet<Mail> Queue => Set<Mail>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Studio>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<Member>().HasKey(x => new { x.OrganizationId, x.UserId });
        b.Entity<Member>().HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Member>().HasOne<Studio>().WithMany().HasForeignKey(x => x.OrganizationId);
        b.Entity<Access>().HasOne<Studio>().WithMany().HasForeignKey(x => x.OrganizationId);
        b.Entity<Mail>().HasIndex(x => new { x.State, x.Next });
    }
}

class Studio
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Slug { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "";
    public string Currency { get; set; } = "GHS";
    public string Zone { get; set; } = "Africa/Accra";
    public bool Demo { get; set; }
    public bool Suspended { get; set; }

    [ConcurrencyCheck]
    public Guid Revision { get; set; } = Guid.NewGuid();
    public string Data { get; set; } = "{}";

    public Workspace Read() => JsonSerializer.Deserialize<Workspace>(Data)!;

    public void Write(Workspace w)
    {
        Data = JsonSerializer.Serialize(w);
        Revision = Guid.NewGuid();
    }
}

class Member
{
    public Guid OrganizationId { get; set; }
    public string UserId { get; set; } = "";
    public string Role { get; set; } = "Owner";
    public bool Manager => Role is "Owner" or "Admin";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

class Access
{
    [Key]
    public string Hash { get; set; } = "";
    public Guid OrganizationId { get; set; }
    public string Kind { get; set; } = "";
    public Guid Target { get; set; }
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public DateTime Expires { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool Revoked { get; set; }

    public static string Token() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string Digest(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}

class Mail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string Email { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Payload { get; set; } = "";
    public string State { get; set; } = "Queued";
    public DateTime Next { get; set; } = DateTime.UtcNow;
    public int Attempts { get; set; }
}

record Client(
    string Name,
    string Email,
    string Phone = "",
    string Type = "Individual",
    string Notes = "",
    bool Archived = false
);

record Event(
    string Name,
    Guid ClientId,
    DateTime Date,
    string Location,
    string Notes = "",
    string Status = "New",
    int Minutes = 120,
    int Cover = -1
);

record Package(string Name, string Type, decimal Price, string Notes = "", bool Active = true);

record Line(string Name, int Quantity, decimal Price);

record Quote(
    Guid EnquiryId,
    List<Line> Items,
    decimal Discount,
    DateOnly Expiry,
    string Currency = "",
    string Status = "Draft"
)
{
    public decimal Total => Items.Sum(i => i.Price * i.Quantity) - Discount;
}

record Payment(decimal Amount, string Method, string Reference, DateOnly Date, bool Refund = false);

record Output(string Name, int Quantity, DateOnly Due, bool Done = false);

record Project(Event Event, decimal Amount, DateOnly Due, string Currency, Guid? EnquiryId = null)
{
    public Dictionary<string, string> Team { get; init; } = [];
    public Dictionary<Guid, Output> Outputs { get; init; } = [];
    public List<Payment> Payments { get; init; } = [];
    public decimal Paid => Payments.Sum(p => p.Refund ? -p.Amount : p.Amount);
    public decimal Balance => Amount - Paid;
    public string Reason { get; init; } = "";
}

record Asset(
    Guid ProjectId,
    string Name,
    long Size,
    string Uploader,
    DateTime Created,
    string State = "Uploading",
    string Mime = "",
    string Checksum = ""
);

record Gallery(
    Guid ProjectId,
    string Name,
    List<Guid> Assets,
    DateOnly Expiry,
    bool Download,
    bool Published = false
);

record Activity(DateTime At, string Actor, string Action);

class Workspace
{
    public Dictionary<Guid, Client> Clients { get; set; } = [];
    public Dictionary<Guid, Event> Enquiries { get; set; } = [];
    public Dictionary<Guid, Package> Packages { get; set; } = [];
    public Dictionary<Guid, Quote> Quotes { get; set; } = [];
    public Dictionary<Guid, Project> Projects { get; set; } = [];
    public Dictionary<Guid, Asset> Media { get; set; } = [];
    public Dictionary<Guid, Gallery> Galleries { get; set; } = [];
    public List<Activity> History { get; set; } = [];
    public const long Limit = 2_000_000_000;
    public static string[] Stages =
    [
        "Draft",
        "Confirmed",
        "Scheduled",
        "In progress",
        "Editing",
        "Review",
        "Delivered",
        "Completed",
    ];

    public static void Require(bool ok, string message = "Invalid request")
    {
        if (!ok)
            throw new InvalidDataException(message);
    }

    public static bool Money(decimal n) => n >= 0 && n <= 100000000 && decimal.Round(n, 2) == n;

    public static bool Email(string? s) =>
        System.Net.Mail.MailAddress.TryCreate(s, out var a) && a.Address == s;

    public static bool Valid(Event e) =>
        !string.IsNullOrWhiteSpace(e.Name)
        && e.Date.Kind == DateTimeKind.Utc
        && e.Date.Year is > 1900 and < 2200
        && e.Minutes is > 0 and <= 1440;

    public void Check(Event e) =>
        Require(Valid(e) && !Clients[e.ClientId].Archived, "Check event details and active client");

    public Guid ConvertQuote(Guid id)
    {
        var q = Quotes[id];
        var e = Enquiries[q.EnquiryId];
        Require(q.Status == "Accepted", "Accept the quote first");
        foreach (var p in Projects)
            if (p.Value.EnquiryId == q.EnquiryId)
                return p.Key;
        Require(e.Status == "Quoted");
        var key = Guid.NewGuid();
        Projects[key] = new(
            e with
            {
                Status = "Confirmed",
            },
            q.Total,
            DateOnly.FromDateTime(e.Date.AddDays(14)),
            q.Currency,
            q.EnquiryId
        );
        Enquiries[q.EnquiryId] = e with { Status = "Converted" };
        return key;
    }

    public void Demo(string user)
    {
        string[] names =
        [
            "Ama & Kofi Wedding",
            "Accra Tech Summit",
            "Adjoa’s Portraits",
            "Nana & Kojo Engagement",
            "Esi’s Garden Party",
            "Live at Osu",
            "Skyline Campaign",
            "Nia Brand Shoot",
        ];
        string[] clients =
        [
            "Ama Mensah",
            "Vertex Africa",
            "Adjoa Owusu",
            "Nana Asante",
            "Esi Boateng",
            "Pulse Records",
            "Atlas Group",
            "Nia Beauty",
        ];
        string[] locations =
        [
            "Labadi Beach Hotel",
            "Kempinski Hotel",
            "Blaqeye Studio",
            "Aburi Gardens",
            "East Legon",
            "Osu",
            "Airport City",
            "Cantonments",
        ];
        int[] days = [-3, 1, -1, 3, 5, 8, -12, 11];
        string[] phases =
        [
            "Editing",
            "Scheduled",
            "In progress",
            "Confirmed",
            "Scheduled",
            "Confirmed",
            "Review",
            "Confirmed",
        ];
        for (int i = 0; i < 8; i++)
        {
            var c = Guid.NewGuid();
            Clients[c] = new(
                clients[i],
                $"client{i}@example.com",
                "024 000 000" + i,
                i is 1 or > 4 ? "Corporate" : "Individual"
            );
            var e = new Event(
                names[i],
                c,
                DateTime.UtcNow.Date.AddDays(days[i]).AddHours(9 + i),
                locations[i],
                "",
                phases[i],
                120,
                i
            );
            var p = new Project(
                e,
                3000 + 500 * i,
                DateOnly.FromDateTime(e.Date.AddDays(16)),
                "GHS"
            );
            p.Team[user] = "Lead";
            p.Outputs[Guid.NewGuid()] = new("Edited photos", 50, p.Due);
            p.Payments.Add(
                new(2000, "Mobile money", "Demo", DateOnly.FromDateTime(DateTime.UtcNow))
            );
            Projects[Guid.NewGuid()] = p;
        }
        foreach (
            var (name, service) in new[]
            {
                ("Abena Osei", "Traditional wedding"),
                ("Kwame Addo", "Corporate event"),
                ("Akua Tetteh", "Portrait session"),
                ("Daniel Asare", "Engagement"),
            }
        )
        {
            var c = Guid.NewGuid();
            Clients[c] = new(name, "demo@example.com");
            Enquiries[Guid.NewGuid()] = new(
                service,
                c,
                DateTime.UtcNow.Date.AddDays(20 + Clients.Count),
                "Accra"
            );
        }
        Packages[Guid.NewGuid()] = new(
            "Classic wedding",
            "Wedding",
            5500,
            "Photography and highlight film"
        );
    }
}
