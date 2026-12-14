using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static Session;
using static Workspace;

class ActionInput
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public JsonElement Data { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Status { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Currency { get; set; } = "";
    public string Zone { get; set; } = "";
    public string Password { get; set; } = "";
    public string Token { get; set; } = "";

    public T As<T>() =>
        Data.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new InvalidDataException();
}

static class Operations
{
    public static async Task<object> Public(
        string action,
        ActionInput input,
        HttpContext c,
        Session s
    )
    {
        var a = await s.Open(input.Token);
        var w = s.W;
        var id = a.Target;
        var studio = s.Org.Name;
        if (a.Kind == "invite")
        {
            if (action == "join")
            {
                var u = await s.Users.GetUserAsync(c.User)
                    ?? throw new UnauthorizedAccessException();
                await s.Join(input.Token, u, input.Name);
                await s.Db.SaveChangesAsync();
            }
            return new { studio, a.Email };
        }
        if (a.Kind == "quote")
        {
            var q = w.Quotes[id];
            var e = w.Enquiries[q.EnquiryId];
            Allow(q.Expiry >= DateOnly.FromDateTime(DateTime.UtcNow));
            if (action is "accept" or "reject")
            {
                Require(q.Status == "Sent" && e.Status == "Quoted");
                q = w.Quotes[id] = q with { Status = action == "accept" ? "Accepted" : "Rejected" };
                if (action == "reject")
                    w.Enquiries[q.EnquiryId] = e with { Status = "Contacted" };
                await s.Save("Quote " + q.Status);
            }
            return new
            {
                studio,
                quote = q,
                e.Name,
                e.Date,
            };
        }
        Allow(a.Kind == "portal");
        var g = w.Galleries[id];
        Allow(g.Published);
        if (a.PasswordHash != "")
        {
            if (input.Password == "")
                return new { studio, locked = true };
            Allow(
                new PasswordHasher<Access>().VerifyHashedPassword(a, a.PasswordHash, input.Password)
                    != PasswordVerificationResult.Failed
            );
        }
        c.Response.Cookies.Append(
            "mf_" + id,
            s.Protector.Protect(a.Hash),
            new()
            {
                HttpOnly = true,
                Secure = c.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromHours(2),
                Path = "/api/v1/shared",
            }
        );
        return new
        {
            studio,
            g.Name,
            g.Download,
            gallery = id,
            assets = g.Assets.Select(key => new
            {
                id = key,
                w.Media[key].Name,
                w.Media[key].Mime,
            }),
        };
    }

    public static async Task<object> Change(string kind, ActionInput input, Session s)
    {
        var w = s.W;
        var o = s.Org;
        var db = s.Db;
        var id = input.Id == default ? Guid.NewGuid() : input.Id;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        string? link = null;
        if (kind is not ("deliverables" or "profile"))
            Allow(s.Me.Manager);
        if (kind is "settings" or "invite" or "members")
            Allow(s.Me.Role == "Owner");
        if (kind is "members" or "invite")
            Require(
                new[] { "Inactive", "Admin", "Photographer", "Videographer", "Editor" }.Contains(
                    input.Role
                )
            );
        switch (kind)
        {
            case "profile":
                Require(!string.IsNullOrWhiteSpace(input.Name));
                s.Me.Name = input.Name.Trim();
                break;
            case "delete-gallery":
                Require(!w.Galleries[id].Published, "Revoke links first");
                w.Galleries.Remove(id);
                break;
            case "settings":
                Require(
                    input.Name.Trim() != ""
                        && new[] { "GHS", "USD", "EUR", "GBP", "NGN", "KES" }.Contains(
                            input.Currency
                        )
                );
                Require(
                    o.Currency == input.Currency || w.Projects.Count + w.Quotes.Count == 0,
                    "Currency locked after first quote or project"
                );
                TimeZoneInfo.FindSystemTimeZoneById(input.Zone);
                o.Name = input.Name;
                o.Currency = input.Currency;
                o.Zone = input.Zone;
                break;
            case "invite":
                Require(input.Role != "Inactive");
                link = s.Share(
                    "invite",
                    default,
                    input.Email,
                    DateTime.UtcNow.AddDays(7),
                    input.Role
                );
                break;
            case "members":
                var member = await db.Members.FindAsync(o.Id, input.UserId)
                    ?? throw new KeyNotFoundException();
                Allow(!member.Role.Equals("Owner"));
                member.Role = input.Role;
                break;
            case "retry":
                var mail = await db.Queue.FindAsync(id) ?? throw new KeyNotFoundException();
                Allow(mail.OrganizationId == o.Id && mail.State != "Sent");
                mail.State = "Queued";
                mail.Next = DateTime.UtcNow;
                mail.Attempts = 0;
                break;
            case "clients":
                var client = input.As<Client>();
                Require(Email(client.Email) && !string.IsNullOrWhiteSpace(client.Name));
                if (input.Id != default)
                    Require(w.Clients.ContainsKey(id));
                w.Clients[id] = client;
                break;
            case "enquiries":
                var e = input.As<Event>();
                w.Check(e);
                if (input.Id == default)
                    Require(e.Status == "New");
                else
                    Require(
                        w.Enquiries[id].Status is "New" or "Contacted" or "Rejected"
                            && e.Status is "New" or "Contacted" or "Rejected"
                    );
                w.Enquiries[id] = e;
                break;
            case "service-packages":
                var pack = input.As<Package>();
                Require(pack.Name != "" && Money(pack.Price));
                if (input.Id != default)
                    Require(w.Packages.ContainsKey(id));
                w.Packages[id] = pack;
                break;
            case "quotations":
                var q = input.As<Quote>();
                Require(
                    w.Enquiries[q.EnquiryId].Status is "New" or "Contacted"
                        && q.Items.Count > 0
                        && q.Items.All(i =>
                            i.Name.Trim() != "" && Money(i.Price) && i.Quantity is > 0 and <= 10000
                        )
                        && Money(q.Discount)
                        && Money(q.Total)
                        && q.Expiry >= today,
                    "Check quote items, discount and expiry"
                );
                id = Guid.NewGuid();
                w.Quotes[id] = q with { Currency = o.Currency, Status = "Draft" };
                break;
            case "send":
                var quote = w.Quotes[id];
                var lead = w.Enquiries[quote.EnquiryId];
                Require(
                    quote.Status == "Draft"
                        && quote.Expiry >= today
                        && lead.Status is "New" or "Contacted"
                );
                w.Quotes[id] = quote with { Status = "Sent" };
                w.Enquiries[quote.EnquiryId] = lead with { Status = "Quoted" };
                link = s.Share("quote", id, w.Clients[lead.ClientId].Email, End(quote.Expiry));
                break;
            case "withdraw":
                var old = w.Quotes[id];
                Require(old.Status == "Sent");
                w.Quotes[id] = old with { Status = "Withdrawn" };
                w.Enquiries[old.EnquiryId] = w.Enquiries[old.EnquiryId] with
                {
                    Status = "Contacted",
                };
                await Revoke(s, id);
                break;
            case "convert":
                id = w.ConvertQuote(id);
                break;
            case "projects":
                var p = input.As<Project>();
                w.Check(p.Event);
                Require(
                    Money(p.Amount) && p.Due >= DateOnly.FromDateTime(p.Event.Date),
                    "Check amount and delivery date"
                );
                if (input.Id == default)
                    w.Projects[id] = new(
                        p.Event with
                        {
                            Status = "Draft",
                            Cover = -1,
                        },
                        p.Amount,
                        p.Due,
                        o.Currency
                    );
                else
                {
                    var original = w.Projects[id];
                    Require(original.Event.Status is not ("Completed" or "Cancelled"));
                    Require(
                        original.Amount == p.Amount && original.Event.ClientId == p.Event.ClientId,
                        "Client and agreed amount are locked"
                    );
                    w.Projects[id] = original with
                    {
                        Event = p.Event with
                        {
                            Status = original.Event.Status,
                            Cover = original.Event.Cover,
                        },
                        Due = p.Due,
                    };
                }
                break;
            case "status":
                var project = w.Projects[id];
                var status = project.Event.Status;
                Require(
                    status is not ("Cancelled" or "Completed")
                        && (
                            input.Status == "Cancelled" && !string.IsNullOrWhiteSpace(input.Reason)
                            || Array.IndexOf(Stages, input.Status)
                                == Array.IndexOf(Stages, status) + 1
                        )
                );
                if (input.Status == "Completed")
                    Require(
                        project.Balance == 0 && project.Outputs.Values.All(d => d.Done),
                        "Settle balance and finish deliverables first"
                    );
                w.Projects[id] = project with
                {
                    Event = project.Event with { Status = input.Status },
                    Reason = input.Reason,
                };
                break;
            case "assign":
                var assignee = await db.Members.FindAsync(o.Id, input.UserId)
                    ?? throw new KeyNotFoundException();
                if (input.Role == "")
                    w.Projects[id].Team.Remove(input.UserId);
                else
                {
                    Require(assignee.Role != "Inactive");
                    w.Projects[id].Team[input.UserId] = input.Role;
                }
                break;
            case "deliverables":
                var work = s.Assigned(input.ProjectId);
                var output = input.As<Output>();
                Require(
                    output.Quantity > 0
                        && output.Name.Trim() != ""
                        && work.Event.Status is not ("Completed" or "Cancelled")
                );
                if (!s.Me.Manager)
                    Require(work.Outputs[id] with { Done = output.Done } == output);
                work.Outputs[id] = output;
                break;
            case "payments":
                var payment = input.As<Payment>();
                var job = w.Projects[id];
                Require(
                    payment.Amount > 0
                        && Money(payment.Amount)
                        && payment.Amount <= (payment.Refund ? job.Paid : job.Balance)
                        && job.Event.Status != "Completed"
                        && payment.Method.Trim() != ""
                        && payment.Reference.Trim() != ""
                        && payment.Date <= today
                        && !job.Payments.Any(x => x.Reference == payment.Reference),
                    "Check date, unique reference and available balance"
                );
                job.Payments.Add(payment);
                break;
            case "galleries":
                var g = input.As<Gallery>();
                Require(
                    g.Name.Trim() != ""
                        && g.Expiry >= today
                        && g.Assets.Count > 0
                        && g.Assets.All(k =>
                            w.Media[k].ProjectId == g.ProjectId && w.Media[k].State == "Ready"
                        )
                );
                id = Guid.NewGuid();
                w.Galleries[id] = g with { Published = false };
                break;
            case "publish":
                var gallery = w.Galleries[id];
                Require(gallery.Expiry >= today, "Gallery expired");
                w.Galleries[id] = gallery with { Published = true };
                link = s.Share("portal", id, input.Email, End(gallery.Expiry));
                if (input.Password != "")
                {
                    Require(input.Password.Length >= 8, "Use at least 8 characters");
                    var access = db.Links.Local.Single(x =>
                        x.Hash == Access.Digest(link.Split('/').Last())
                    );
                    access.PasswordHash = new PasswordHasher<Access>().HashPassword(
                        access,
                        input.Password
                    );
                }
                break;
            case "revoke":
                w.Galleries[id] = w.Galleries[id] with { Published = false };
                await Revoke(s, id);
                break;
            default:
                throw new KeyNotFoundException();
        }
        await s.Save(
            kind == "members"
                ? "Member " + input.UserId + " changed to " + input.Role
                : kind + " " + id
        );
        return new { id, link };
    }

    static DateTime End(DateOnly d) => d.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    static async Task Revoke(Session s, Guid id)
    {
        foreach (
            var a in await s
                .Db.Links.Where(a => a.OrganizationId == s.Org.Id && a.Target == id)
                .ToListAsync()
        )
            a.Revoked = true;
    }
}
