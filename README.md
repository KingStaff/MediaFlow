# MediaFlow

MediaFlow is a working development build for small photography and video teams. It includes a SvelteKit dashboard and recipient portal, an ASP.NET Core API, PostgreSQL migrations and a media worker. Use synthetic content while validating the pilot.

## Run locally

Install Node 22.12+ or 24, npm, the .NET 10 SDK and current ASP.NET Core 10 runtime, Docker Compose, FFmpeg with FFprobe, Bash and curl. From this directory run:

```sh
bash infrastructure/dev.sh
```

The script starts PostgreSQL on port 5433, applies migrations through the API on 5080 and launches Vite on 5173. Open the root path for a private development demo. Use `/register` to create an empty studio. The demo creates an independent database account per fresh browser, uses fictional records and generated imagery, and has no recoverable credentials. Do not enter real client details. The production build disables demo registration outside Development.

Local data remains in the Compose database volume and the API's ignored `.private` folder. Stop the development command and run `docker compose stop db` to pause the database.

## Studio walkthrough

1. Register the owner. In Settings, set the display name, currency and time zone before creating financial records. Times are entered in the device time zone and displayed in the studio time zone.
2. Add a client, then enter an enquiry. Alternatively, share the public form linked from Enquiries. Public submissions create new client records. Select an existing client for repeat jobs when entering leads manually.
3. Create an optional service package. Open an enquiry and create a quotation. Type a package name to select its current price. Add items, a discount and an expiry. Send and copy the private link. Without SMTP, share links manually. Keep them confidential.
4. Open the link in a separate browser as the recipient. Accept the quote. Refresh Quotations as the owner and confirm the booking once. A second confirmation reopens the same project. Withdraw an unanswered quotation before issuing a replacement.
5. In Team, invite a member. Use the invited address to register or sign in. Assign them from the project. Track outputs and deadlines, review schedule overlaps, and record payments and refunds with distinct references. Complete all deliverables and settle the balance before closing.
6. Upload JPEG, PNG or H.264 MP4 files. Wait for processing, remove failed files and retry. Create a gallery, select approved assets, choose download rights and publish to a recipient. Share a new link per recipient. Send any password separately. Revoking the gallery blocks all its links. To change its selection, revoke and replace the gallery.
7. To switch studios or sign out, open the account menu. Editors, photographers and videographers see assigned work only. Studio admins handle day-to-day operations. Owners control membership and settings.

## Verification

Use an isolated development database and keep external SMTP disabled. Tests create synthetic records. With the services running:

```sh
node --test backend/tests/workflow.test.mjs
python backend/tests/browser.py
bash infrastructure/restore-test.sh
npm --prefix frontend/mediaflow-web run check
npm --prefix frontend/mediaflow-web run build
dotnet build backend/src/MediaFlow.Api
```

The browser test requires Python Playwright and Chromium at `/usr/bin/chromium`. Run the local restore drill after uploading media and pausing writes. It temporarily restores into a separate database and directory and compares workspace records and media. It does not provide scheduled backups.

## Reference

- [Deployment, security and pilot checklist](docs/operations.md)
- [Development OpenAPI snapshot](docs/openapi.json)
- [Product plan and pilot criteria](docs/product-plan.md)
- [Pilot scorecard](docs/pilot-scorecard.csv)
