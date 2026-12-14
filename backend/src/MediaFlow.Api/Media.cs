using System.Diagnostics;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using static Session;
using static Workspace;

class Storage(IConfiguration config)
{
    readonly AmazonS3Client? client = config["S3_URL"] is string url
        ? new(
            config["S3_KEY"],
            config["S3_SECRET"],
            new AmazonS3Config
            {
                ServiceURL = url,
                ForcePathStyle = true,
                AuthenticationRegion = config["S3_REGION"] ?? "us-east-1",
            }
        )
        : null;
    readonly string bucket = config["S3_BUCKET"] ?? "mediaflow";

    public string PathFor(Guid org, Guid id, string suffix = "")
    {
        var dir = Directory.CreateDirectory(System.IO.Path.Combine(".private", org.ToString()));
        return System.IO.Path.Combine(dir.FullName, id + suffix);
    }

    public async Task Put(string file, string key)
    {
        if (client != null)
            await client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = bucket,
                    Key = key,
                    FilePath = file,
                }
            );
        else
            File.Copy(file, file.Replace(".part", ""), true);
    }

    public async Task Delete(Guid org, Guid id)
    {
        foreach (var ext in new[] { "", ".jpg" })
        {
            if (client != null)
                await client.DeleteObjectAsync(bucket, $"{org}/{id}{ext}");
            File.Delete(PathFor(org, id, ext));
        }
        File.Delete(PathFor(org, id, ".part"));
    }

    public async Task<IResult> Send(Guid org, Guid id, Asset a, bool download, bool thumb)
    {
        Allow(a.State == "Ready");
        var ext = thumb && a.Mime.StartsWith("image") ? ".jpg" : "";
        var name = download ? a.Name : null;
        var mime = ext == "" ? a.Mime : "image/jpeg";
        if (client == null)
            return Results.File(PathFor(org, id, ext), mime, name, enableRangeProcessing: true);
        var req = new GetPreSignedUrlRequest
        {
            Protocol = config["S3_URL"]!.StartsWith("http://") ? Protocol.HTTP : Protocol.HTTPS,
            BucketName = bucket,
            Key = $"{org}/{id}{ext}",
            Expires = DateTime.UtcNow.AddMinutes(2),
        };
        req.ResponseHeaderOverrides.ContentType = mime;
        if (download)
            req.ResponseHeaderOverrides.ContentDisposition = "attachment";
        return Results.Redirect(await client.GetPreSignedURLAsync(req));
    }
}

record Upload(Guid ProjectId, string Name, long Size);

static class Uploads
{
    public static async Task<object> Start(Upload input, Session s)
    {
        s.Assigned(input.ProjectId);
        Require(
            input.Size > 0 && input.Size <= Limit - s.W.Media.Values.Sum(a => a.Size),
            "File empty or storage full"
        );
        var id = Guid.NewGuid();
        s.W.Media[id] = new(
            input.ProjectId,
            Path.GetFileName(input.Name),
            input.Size,
            s.Me.UserId,
            DateTime.UtcNow
        );
        await s.Save("Upload reserved");
        return new { id, signature = s.Protector.Protect(id.ToString()) };
    }

    public static async Task Process(
        Guid id,
        string action,
        Session s,
        HttpContext c,
        Storage storage
    )
    {
        var a = s.W.Media[id];
        s.Assigned(a.ProjectId);
        Allow(a.Uploader == s.Me.UserId || s.Me.Manager);
        var path = storage.PathFor(s.Org.Id, id, ".part");
        if (action == "cancel")
        {
            Require(
                !s.W.Galleries.Values.Any(g => g.Assets.Contains(id)),
                "File belongs to a gallery"
            );
            Allow(a.State != "Ready" || s.Me.Manager);
            s.W.Media.Remove(id);
            await s.Save("Media removed");
            await storage.Delete(s.Org.Id, id);
            return;
        }
        Require(a.State == "Uploading" && a.Created > DateTime.UtcNow.AddDays(-1));
        Allow(s.Protector.Unprotect(c.Request.Headers["X-Upload"].ToString()) == id.ToString());
        if (action == "part")
        {
            var offset = long.Parse(c.Request.Headers["X-Offset"].ToString());
            await using var file = new FileStream(
                path,
                FileMode.OpenOrCreate,
                FileAccess.Write,
                FileShare.None
            );
            Require(
                offset >= 0
                    && offset <= file.Length
                    && c.Request.ContentLength is > 0 and <= 8388608
                    && c.Request.ContentLength <= a.Size - offset
            );
            file.SetLength(offset);
            file.Position = offset;
            await c.Request.Body.CopyToAsync(file);
            return;
        }
        Require(action == "complete" && File.Exists(path) && new FileInfo(path).Length == a.Size);
        s.W.Media[id] = a with { State = "Processing" };
        await s.Save("Upload queued");
    }

    public static async Task<IResult> Read(
        Guid id,
        Session s,
        Storage storage,
        bool download = false,
        bool thumb = false
    )
    {
        var a = s.W.Media[id];
        s.Assigned(a.ProjectId);
        return await storage.Send(s.Org.Id, id, a, download, thumb);
    }

    public static async Task<IResult> Shared(
        Guid id,
        Guid gallery,
        HttpContext c,
        Session session,
        Storage storage,
        bool download = false,
        bool thumb = false
    )
    {
        var hash = c.Request.Cookies["mf_" + gallery] ?? throw new UnauthorizedAccessException();
        var db = session.Db;
        var a = await db.Links.FindAsync(session.Protector.Unprotect(hash))
            ?? throw new UnauthorizedAccessException();
        Allow(
            a.Target == gallery && a.Kind == "portal" && !a.Revoked && a.Expires > DateTime.UtcNow
        );
        var o = (await db.Studios.FindAsync(a.OrganizationId))!;
        var w = o.Read();
        var g = w.Galleries[gallery];
        Allow(!o.Suspended && g.Published && g.Assets.Contains(id) && (!download || g.Download));
        return await storage.Send(o.Id, id, w.Media[id], download, thumb);
    }
}

class Worker(
    IServiceScopeFactory scopes,
    Storage storage,
    IConfiguration config,
    ILogger<Worker> log
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var s = scope.ServiceProvider.GetRequiredService<Session>();
                var db = s.Db;
                var mail = await db.Queue.FirstOrDefaultAsync(
                    m => m.State == "Queued" && m.Next <= DateTime.UtcNow,
                    ct
                );
                if (mail != null)
                {
                    if (config["SMTP_HOST"] is string host)
                    {
                        try
                        {
                            using var smtp = new System.Net.Mail.SmtpClient(
                                host,
                                int.Parse(config["SMTP_PORT"] ?? "587")
                            )
                            {
                                EnableSsl = true,
                                Credentials = new System.Net.NetworkCredential(
                                    config["SMTP_USER"],
                                    config["SMTP_PASSWORD"]
                                ),
                            };
                            await smtp.SendMailAsync(
                                config["SMTP_FROM"]!,
                                mail.Email,
                                mail.Subject,
                                s.Protector.Unprotect(mail.Payload)
                            );
                            mail.State = "Sent";
                            mail.Payload = "";
                        }
                        catch
                        {
                            mail.State = ++mail.Attempts >= 3 ? "Failed" : "Queued";
                            mail.Next = DateTime.UtcNow.AddMinutes(mail.Attempts);
                        }
                    }
                    else
                        mail.State = "SMTP disabled";
                    await db.SaveChangesAsync(ct);
                }
                foreach (
                    var org in await db
                        .Studios.Where(o =>
                            o.Data.Contains("Processing") || o.Data.Contains("Uploading")
                        )
                        .ToListAsync(ct)
                )
                {
                    var w = org.Read();
                    foreach (var (id, a) in w.Media.ToArray())
                    {
                        var file = storage.PathFor(org.Id, id, ".part");
                        if (a.State == "Uploading" && a.Created < DateTime.UtcNow.AddDays(-1))
                        {
                            w.Media.Remove(id);
                            org.Write(w);
                            await db.SaveChangesAsync(ct);
                            File.Delete(file);
                        }
                        if (a.State != "Processing")
                            continue;
                        try
                        {
                            var mime = await Validate(file, a.Size);
                            if (mime != "video/mp4")
                            {
                                await Run(
                                    "ffmpeg",
                                    "-v",
                                    "error",
                                    "-protocol_whitelist",
                                    "file",
                                    "-i",
                                    file,
                                    "-frames:v",
                                    "1",
                                    "-vf",
                                    "scale=480:-2",
                                    "-y",
                                    file + ".jpg"
                                );
                                await storage.Put(file + ".jpg", $"{org.Id}/{id}.jpg");
                            }
                            await storage.Put(file, $"{org.Id}/{id}");
                            await using var stream = File.OpenRead(file);
                            w.Media[id] = a with
                            {
                                State = "Ready",
                                Mime = mime,
                                Checksum = Convert.ToHexString(
                                    await SHA256.HashDataAsync(stream, ct)
                                ),
                            };
                        }
                        catch (Exception e)
                        {
                            log.LogWarning("Upload rejected {Type}", e.GetType().Name);
                            w.Media[id] = a with { State = "Failed" };
                        }
                        org.Write(w);
                        await db.SaveChangesAsync(ct);
                        File.Delete(file);
                        File.Delete(file + ".jpg");
                    }
                }
            }
            catch (Exception e)
            {
                log.LogWarning("Worker retry {Error}", e.GetType().Name);
            }
            await Task.Delay(1200, ct);
        }
    }

    static async Task<string> Validate(string file, long size)
    {
        byte[] header = new byte[12];
        using (var f = File.OpenRead(file))
        {
            Require(f.Length == size);
            f.ReadExactly(header);
        }
        var hex = Convert.ToHexString(header);
        var mime =
            hex.StartsWith("FFD8FF") ? "image/jpeg"
            : hex.StartsWith("89504E470D0A1A0A") ? "image/png"
            : hex.Substring(8, 8) == "66747970" ? "video/mp4"
            : throw new InvalidDataException();
        var codec = await Run(
            "ffprobe",
            "-v",
            "error",
            "-protocol_whitelist",
            "file",
            "-select_streams",
            "v:0",
            "-show_entries",
            "stream=codec_name",
            "-of",
            "csv=p=0",
            file
        );
        Require(
            codec.Trim()
                == (
                    mime == "video/mp4" ? "h264"
                    : mime == "image/png" ? "png"
                    : "mjpeg"
                )
        );
        return mime;
    }

    static async Task<string> Run(string name, params string[] args)
    {
        var info = new ProcessStartInfo(name)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args)
            info.ArgumentList.Add(arg);
        using var proc = Process.Start(info)!;
        using var timeout = new CancellationTokenSource(30000);
        try
        {
            await proc.WaitForExitAsync(timeout.Token);
        }
        catch
        {
            proc.Kill(true);
            throw;
        }
        Require(proc.ExitCode == 0);
        return await proc.StandardOutput.ReadToEndAsync();
    }
}
