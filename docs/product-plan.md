# MediaFlow | Ghana pilot plan

**Decision to test** — Will a small photography or video studio pay GH₵199 a month to carry a booking from its first enquiry to a private delivery without losing track of promises to the client?

MediaFlow is a working name. Check business names, trademarks and domains before investing in branding. Blaqeye is the proposed first customer and design partner. No agreement, pricing or demand has been confirmed.

## Business model

Sell monthly subscriptions directly to Ghanaian studios. Start with owner-led teams that handle both personal events and corporate assignments, regularly hand work between people and already share files online. The owner pays, the team runs projects and invited clients access their own deliveries free. Treat corporate buyers as recipients first. Selling archive software to their procurement departments would require a separate sales process.

The first sales conversation should start with a recent job. Ask the owner to show how a promised delivery date moves from a WhatsApp conversation to an editor and how the owner knows the client got the files. If that already works well, record which tools they use and what would justify switching. Compare against their actual alternatives, including spreadsheets, shared drives, Pixieset and Studio Ninja.

### Proposed monthly prices

| Offer | Price | Test |
| --- | ---: | --- |
| Starter | GH₵99 | Can a solo creator onboard independently with one seat and a smaller allowance? |
| Studio | GH₵199 | Will an owner pay for five seats, assignments and branded delivery? |
| Business | GH₵399 | Do larger teams need more seats, storage and formal sign-off? |

**Sell only Studio during validation.** Quote the price before the trial. Include one guided setup, unlimited client records and a written media allowance. Use 20 GB stored and 40 GB transferred per studio per 30 days as provisional pilot caps after checking provider rates and typical job sizes. Alert at 80%, pause new uploads at the storage limit and agree on any extra transfer before incurring charges. Keep an export path available. Avoid automatic overage fees. Revisit allowances after measuring several real deliveries. Add paid migration, storage packs and annual billing only after repeat use.

At ten paying studios, monthly subscription revenue is GH₵1,990. At fifty it is GH₵9,950. These scenarios exclude taxes and expenses. For an illustrative 70% contribution margin, direct costs must stay at or below GH₵59.70 per GH₵199 account. Count average stored GB, downloads including repeat views, processing, payment fees and support time at a realistic hourly rate. Convert supplier bills to cedis at the actual exchange rate. At GH₵139.30 contribution, GH₵2,000 in monthly fixed expenses would require 15 paying studios to break even. Replace all assumptions with measured costs before expansion.

## Founding partnership

Keep MediaFlow independently branded. Offer Blaqeye a time-limited pilot and guided migration of two selected jobs. Keep its existing website and link to a hosted enquiry form after approval. Brand client deliveries with the studio's identity.

| Proposed responsibility | Owner |
| --- | --- |
| Software, security, support, pricing and roadmap | MediaFlow |
| Workflow walkthrough, weekly feedback, project selection and client permissions | Blaqeye |
| Pilot review and any public case study | Both, with separate written publication permission |
| Introductions to other studios | Blaqeye, by agreement |

Document software ownership, existing creative rights, data handling, confidentiality, fees after trial, support expectations, export and deletion on exit. Keep referrals under a separate written agreement defining eligible sales and payment dates. Discuss equity separately if ongoing responsibilities change. Obtain local legal review of the agreement and Ghanaian privacy obligations before processing real client data. Use synthetic media until then.

## MVP release criteria

The studio dashboard should answer “What needs attention today?” The mobile client portal should answer “What was agreed and where are my files?”

| Step | Minimum working behavior | Acceptance test |
| --- | --- | --- |
| Enquiry | Hosted form collects name, contact, event type, date and brief. Staff can enter WhatsApp leads manually. | A returning client can have two events without overwriting the first. Staff review possible duplicates. |
| Quote and booking | Staff send a dated GHS package quote and record acceptance with evidence. | Revising a quote preserves the old version. Confirming twice creates one project tied to the accepted version. |
| Production | Owner assigns a lead, outputs and due dates. Team sees upcoming and overdue work. | A wedding album can be complete while the highlight film remains overdue. |
| Delivery | Staff upload edited photos and browser-compatible MP4s, preview the selection and explicitly publish. | An interrupted upload stays unpublished. An invited client can play video and download permitted originals on mobile. |
| Closeout | Track delivery, acknowledgement and outstanding changes. Revoke access and export records. | A corporate reviewer can request a change. Only the approved replacement appears after republication. |

Use one project model for weddings and corporate jobs. Allow one designated reviewer and a simple acknowledgement or change request. Defer multi-stage approvals. Provide a copyable WhatsApp message with a private invitation, with staff controlling when to send it.

**Outside the pilot** — Online payments, automated messaging, accounting, full chat, native apps, RAW archives, automatic transcoding, AI and a website builder. Collect subscription payments manually through an agreed business process during validation.

### Proposed engineering defaults

Start with a responsive SvelteKit and TypeScript frontend, ASP.NET Core modular API, Identity, EF Core and PostgreSQL. Use private S3-compatible storage. Keep early development local and require a cost estimate before paid hosting. Support photos and video from the first delivery test, limited to JPEG and web-ready MP4. Test playback on the clients' actual phones before promising format support.

- Model organizations, memberships, clients, enquiries, versioned quotes, projects, assignments, deliverables, galleries, assets, invitations and audit events. Enforce organization membership and tenant-scoped relationships on the server. Derive the studio from the authenticated context or validated invitation.
- Restrict staff by role and clients by gallery. Exchange expiring invitations for scoped sessions. Issue short-lived signed media URLs after authorization. Revocation must block new URLs immediately. Test expiration of previously issued URLs and explain that downloaded copies remain with recipients.
- Validate file types, sizes and quotas before publication. Keep originals private. Record upload failures and retries. Log access changes without storing tokens. Back up records and media and test restoration. Agree on retention, expiry warnings and deletion before the first live upload.
- Block live use if a second studio can read, modify or download another studio's materials. Test this with two synthetic tenants, including guessed identifiers, revoked invitations and unpublished assets.

## Six-month roadmap

| Month | Work | Exit decision |
| --- | --- | --- |
| 1 | Interview Blaqeye and at least three independent studios. Prototype both interfaces and test tenant isolation. | Proceed if two independent owners report the same costly handoff problem and will trial a named job at the quoted post-trial price. |
| 2 | Build enquiry, quote, booking, assignments and due dates. | An owner runs a mock wedding and corporate booking without developer help. |
| 3 | Add private delivery, permissions, usage metering and recovery. | Pass the acceptance tests, cross-studio checks and restore drill. Review costs and privacy terms. |
| 4 | Pilot two approved Blaqeye jobs, ideally one of each type. | Compare against similar past jobs and resolve delivery failures before inviting others. |
| 5 | Recruit five external studios for staggered 30-day trials. Record billing manually. | Measure activation and paid conversion for completed trials. |
| 6 | Review renewals, support time and margins. | Expand if the thresholds below hold. Otherwise fix the largest observed obstacle and repeat the test. |

### First 14 days

1. **Days 1–4** — Walk through two completed Blaqeye jobs. Record handoff delays, admin minutes, missed deadlines, download issues and file sizes. Rank five problems by frequency and cost.
2. **Days 5–6** — Interview three unrelated owners. Ask what they last paid for, what failed on their last job and who authorizes purchases.
3. **Days 7–8** — Select the most repeated problem and write acceptance tests using anonymized examples. Drop features that do not help complete those jobs.
4. **Days 9–11** — Prototype a dashboard with new enquiries, next deadlines and unpublished deliveries. Prototype a mobile portal with project summary, gallery, video, download and acknowledgement.
5. **Days 12–14** — Have owners and a recipient try the prototype without prompting. Present GH₵199, ask for a specific trial job and record objections. Agree on pilot terms and check the month-one demand threshold before committing to the full build.

## Commercial launch

Ask Blaqeye for introductions and recruit independently through local studio networks. Prioritize studios with a delivery due within 30 days. Use a five-minute demonstration with synthetic files. Offer to set up one live project after permissions are in place.

> How do you track a job from the first WhatsApp message to the final download? I’m testing MediaFlow with Ghanaian studios. We can set up one upcoming job together and measure how much admin time it saves. The guided trial lasts 30 days. Continuing costs GH₵199 per month.

On day 1 set up the team and record a baseline. On day 7 observe the first booking. On day 21 check delivery and recipient friction. On day 30 ask for payment or export and close the account. Check the first renewal a month later. Publish a permissioned case study with the measured change, a short demo and clear pricing before spending on ads.

Use the [pilot scorecard](pilot-scorecard.csv) with one anonymized row per studio. Keep Blaqeye separate from the five external trials. Leave unobserved values blank. Count payment only when collected.

- **Activation** — Target four of five external studios completing a real booking and client download within 30 days.
- **Value** — Aim for at least 25% lower median admin time per comparable job. Record both baseline and pilot minutes. Investigate any failed client access individually.
- **Demand** — Target three of five paying GH₵199 after trial and at least two renewing at the next billing date. Wait for each cohort's due date before judging results.
- **Economics** — Target 70% contribution margin across paying studios. If video transfer breaks the budget, retest allowances and pricing. If adoption is high but payment is low, interview lost accounts before adding features.

These are proposed decision thresholds for a small pilot. Repeat with a second cohort before treating the results as evidence for geographic expansion.
