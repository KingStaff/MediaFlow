<script lang="ts">
  import { onMount, tick } from "svelte";
  import "@fontsource-variable/inter";
  import "./style.css";
  import {
    api,
    base,
    rows,
    date,
    money,
    today,
    assetPhoto,
    initials,
    stages,
    type StudioSnapshot,
    type Row,
  } from "$lib/api";
  import LayoutDashboard from "@lucide/svelte/icons/layout-dashboard";
  import Users from "@lucide/svelte/icons/users";
  import Inbox from "@lucide/svelte/icons/inbox";
  import Package from "@lucide/svelte/icons/package";
  import FileText from "@lucide/svelte/icons/file-text";
  import FolderKanban from "@lucide/svelte/icons/folder-kanban";
  import CalendarDays from "@lucide/svelte/icons/calendar-days";
  import Images from "@lucide/svelte/icons/images";
  import UsersRound from "@lucide/svelte/icons/users-round";
  import Settings from "@lucide/svelte/icons/settings";
  import Search from "@lucide/svelte/icons/search";
  import Bell from "@lucide/svelte/icons/bell";
  import Plus from "@lucide/svelte/icons/plus";
  import ChevronRight from "@lucide/svelte/icons/chevron-right";
  import ArrowRight from "@lucide/svelte/icons/arrow-right";
  import Clock from "@lucide/svelte/icons/clock";
  import MapPin from "@lucide/svelte/icons/map-pin";
  import Wallet from "@lucide/svelte/icons/wallet";
  import Menu from "@lucide/svelte/icons/menu";
  import X from "@lucide/svelte/icons/x";
  import LogOut from "@lucide/svelte/icons/log-out";
  import Cloud from "@lucide/svelte/icons/cloud";
  import Ellipsis from "@lucide/svelte/icons/ellipsis";
  import Picture from "@lucide/svelte/icons/image";
  import ArrowUpRight from "@lucide/svelte/icons/arrow-up-right";
  import ArrowLeft from "@lucide/svelte/icons/arrow-left";
  import Camera from "@lucide/svelte/icons/camera";
  import Copy from "@lucide/svelte/icons/copy";
  import ChevronsUpDown from "@lucide/svelte/icons/chevrons-up-down";
  import Public from "./Public.svelte";
  import Editor from "./Editor.svelte";
  const [, root, section, selected] = location.pathname.split("/");
  const page = section || "overview";
  const nav: any[] = [
    ["overview", "Overview", LayoutDashboard],
    ["projects", "Projects", FolderKanban],
    ["calendar", "Calendar", CalendarDays],
    ["clients", "Clients", Users],
    ["enquiries", "Enquiries", Inbox],
    ["quotations", "Quotations", FileText],
    ["packages", "Packages", Package],
    ["media", "Media library", Picture],
    ["galleries", "Galleries", Images],
    ["team", "Team", UsersRound],
    ["settings", "Settings", Settings],
  ];
  const actions: any = {
    overview: "project",
    calendar: "project",
    projects: "project",
    clients: "client",
    enquiries: "enquiry",
    packages: "package",
    quotations: "quotation",
    team: "invite",
    galleries: "gallery",
    media: "upload",
  };
  const title = nav.find((n) => n[0] === page)?.[1] || "Overview";
  let copied = false;
  let org: StudioSnapshot,
    studios: any[] = [],
    error = "",
    toast = "",
    search = "",
    drawer = false,
    filter = "",
    modal = "",
    item: any = {},
    dialog: HTMLDialogElement,
    link = "",
    timer: any,
    busy = false,
    progress = "",
    uploadStop = false;
  let path = (p: string) => "/app/" + p;
  let go = (p: string) => location.assign(p);
  let signout = async () => {
    await api("auth/logout", {});
    localStorage.removeItem("studio");
    go("/login");
  };
  async function refresh() {
    org = await api("organizations/current");
    clearTimeout(timer);
    if (rows(org.w.media).some((a) => a.state === "Processing"))
      timer = setTimeout(
        () => refresh().catch((e) => (error = e.message)),
        1800,
      );
  }
  onMount(() => {
    if (root && root !== "app") return;
    (async () => {
      studios = await api("auth/me").catch(() => null);
      if (!studios) {
        if ((root && location.pathname !== "/app") || localStorage.visited)
          return go("/login");
        try {
          await api("auth/demo", {});
        } catch {
          return go("/login");
        }
        studios = await api("auth/me");
      }
      localStorage.visited = "1";
      if (!studios.length)
        throw Error("No active studio. Sign in to another account.");
      if (!studios.some((s) => s.id === localStorage.studio))
        localStorage.studio = studios[0].id;
      await refresh();
    })().catch((e) => (error = e.message));
    return () => clearTimeout(timer);
  });
  $: w = org?.w;
  $: manager = org?.m.manager;
  $: projects = rows(w?.projects);
  $: active = projects.filter(
    (p) => !["Completed", "Cancelled"].includes(p.event.status),
  );
  $: schedule = active
    .slice()
    .sort((a, b) => a.event.date.localeCompare(b.event.date));
  $: upcoming = schedule.filter(
    (p) => p.event.date >= new Date().toISOString(),
  );
  $: leads = rows(w?.enquiries).reverse();
  $: clients = rows(w?.clients);
  $: project = projects.find((p) => p.id === selected);
  $: usage = rows(w?.media).reduce((n, a) => n + a.size, 0);
  $: matches = [
    ...projects.map((p) => [p.event.name, "projects/" + p.id]),
    ...clients.map((c) => [c.name, "clients/" + c.id]),
    ...leads.map((l) => [l.name, "enquiries/" + l.id]),
    ...nav
      .filter(
        (n) =>
          manager ||
          ["overview", "projects", "calendar", "media"].includes(n[0]),
      )
      .map((n) => [n[1], n[0]]),
  ]
    .filter((x) => x[0].toLowerCase().includes(search.toLowerCase()))
    .slice(0, 8);
  let metrics: any[];
  $: metrics = [
    [
      "Active projects",
      active.length,
      FolderKanban,
      "projects",
      "purple",
      active.filter((p) => p.event.status === "Editing").length + " in editing",
    ],
    [
      "Upcoming events",
      upcoming.length,
      CalendarDays,
      "calendar",
      "blue",
      upcoming.filter((p) => p.event.date.slice(0, 10) <= today(7)).length +
        " in the next 7 days",
    ],
    ...(manager
      ? [
          [
            "New enquiries",
            leads.filter((l) => l.status === "New").length,
            Inbox,
            "enquiries",
            "orange",
            leads.length + " total enquiries",
          ],
          [
            "Outstanding",
            money(
              active.reduce((n, p) => n + p.balance, 0),
              org.currency,
            ),
            Wallet,
            "projects",
            "green",
            "Across active projects",
          ],
        ]
      : []),
  ];
  const fmt = (d: string) =>
    date(d, { month: "short", day: "numeric", year: "numeric" }, org.zone);
  const time = (d: string) =>
    new Date(d).toLocaleTimeString("en-US", {
      hour: "numeric",
      minute: "2-digit",
      timeZone: org.zone,
    });
  const cash = (n: number) => money(n, org.currency);
  const size = (n: number) =>
    n > 1e6 ? (n / 1e6).toFixed(1) + " MB" : Math.ceil(n / 1000) + " KB";
  const conflict = (p: Row) =>
    schedule.some(
      (q) =>
        q.id !== p.id &&
        Date.parse(q.event.date) <
          Date.parse(p.event.date) + 60000 * p.event.minutes &&
        Date.parse(p.event.date) <
          Date.parse(q.event.date) + 60000 * q.event.minutes,
    );
  async function open(name: string, data: any = {}) {
    item = data;
    modal = name;
    error = "";
    drawer = false;
    await tick();
    dialog.showModal();
  }
  function close() {
    dialog.close();
    modal = "";
    error = "";
  }
  function notice(msg: string) {
    toast = msg;
    setTimeout(() => (toast = ""), 3500);
  }
  async function mutate(kind: string, data: any) {
    if (busy) return;
    busy = true;
    error = "";
    try {
      const r = await api(kind, data, { "If-Match": org.revision });
      if (modal) close();
      if (["projects", "convert"].includes(kind))
        return go(path("projects/" + r.id));
      await refresh();
      if (r.link) {
        copied = false;
        link = location.origin + r.link;
        open("share");
      } else if (kind === "quotations") go(path("quotations"));
      else notice("Changes saved");
    } catch (e: any) {
      error = e.message;
    } finally {
      busy = false;
    }
  }
  async function upload(files: File[], projectId: string) {
    busy = true;
    uploadStop = false;
    error = "";
    try {
      for (const file of files) {
        progress = "Preparing " + file.name;
        const { id, signature } = await api("media/upload-sessions", {
          projectId,
          name: file.name,
          size: file.size,
        });
        const h = { "X-Upload": signature };
        try {
          for (let pos = 0; pos < file.size; pos += 4194304) {
            if (uploadStop) throw Error("Upload cancelled");
            progress =
              file.name + " · " + Math.round((pos / file.size) * 100) + "%";
            for (let attempt = 0; ; attempt++)
              try {
                await api(
                  "media/" + id + "/part",
                  file.slice(pos, pos + 4194304),
                  { ...h, "X-Offset": String(pos) },
                );
                break;
              } catch (e) {
                if (attempt === 2) throw e;
              }
          }
          await api("media/" + id + "/complete", {}, h);
        } catch (e) {
          await api("media/" + id + "/cancel", {});
          throw e;
        }
      }
      close();
      notice("Upload received for validation");
    } catch (e: any) {
      error = e.message;
    } finally {
      progress = "";
      busy = false;
      await refresh();
    }
  }
</script>

{#snippet logo()}
  <span class="logo">
    <svg
      width="34"
      height="34"
      viewBox="0 0 36 36"
      fill="none"
      aria-hidden="true"
    >
      <rect width="36" height="36" rx="11" fill="#6945F5" /><path
        d="M7 23V13L13 19L20 10V25M25 11V25"
        stroke="white"
        stroke-width="3.5"
        stroke-linejoin="round"
        stroke-linecap="round"
      />
    </svg>MediaFlow
  </span>
{/snippet}
{#snippet pill(status: string)}
  <span class="pill" data-status={status}>{status}</span>
{/snippet}
{#snippet cover(p: any)}
  <span
    class="cover"
    style={p.event.cover >= 0 ? assetPhoto(p.event.cover) : ""}
  >
    {#if p.event.cover < 0}<Camera size={18} />{/if}
  </span>
{/snippet}
{#snippet heading(label: string, url: string)}
  <div class="row panelhead">
    <h2>{label}</h2>
    <a class="text" href={path(url)}>View all <ArrowRight size={15} /></a>
  </div>
{/snippet}
{#snippet projectTable(list: Row[])}
  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th>Project</th><th>Event date</th><th>Status</th><th
            aria-label="Details"
          ></th>
        </tr>
      </thead><tbody>
        {#each list as p}
          <tr>
            <td>
              <a href={path("projects/" + p.id)} class="flex">
                {@render cover(p)}
                <div>
                  <strong>{p.event.name}</strong><small>
                    {w.clients[p.event.clientId]?.name || p.event.location}
                  </small>
                </div>
              </a>
            </td><td>{fmt(p.event.date)}</td><td>
              {@render pill(p.event.status)}
            </td><td>
              <a aria-label="View project" href={path("projects/" + p.id)}>
                <ChevronRight size={16} />
              </a>
            </td>
          </tr>
        {:else}<tr><td colspan="4">No projects found.</td></tr>{/each}
      </tbody>
    </table>
  </div>
{/snippet}
{#snippet eventList(list: Row[])}
  {#each list as p, i}
    <a class="event" href={path("projects/" + p.id)}>
      <span class="day" class:alt={i % 2 === 1}>
        {date(p.event.date, { month: "short" }, org.zone)}<b>
          {date(p.event.date, { day: "numeric" }, org.zone)}
        </b>
      </span>
      <div>
        <strong>{p.event.name}</strong><small>
          <Clock size={13} />{time(p.event.date)} · {p.event.minutes} min
        </small><small><MapPin size={13} />{p.event.location}</small>
        {#if conflict(p)}<small class="danger">Schedule overlap</small>{/if}
      </div>
    </a>
  {:else}<p>No events scheduled.</p>{/each}
{/snippet}
{#snippet leadList(list: Row[])}
  {#each list as l, i}
    <a class="entry" href={path("enquiries/" + l.id)}>
      <span class="avatar" style={org.demo && i < 4 ? assetPhoto(i + 8) : ""}>
        {org.demo && i < 4 ? "" : initials(w.clients[l.clientId].name)}
      </span>
      <div class="grow">
        <strong>{w.clients[l.clientId].name}</strong><small>{l.name}</small>
      </div>
      {@render pill(l.status)}<ChevronRight size={16} />
    </a>
  {:else}<p>No enquiries yet.</p>{/each}
{/snippet}

{#if root && root !== "app"}
  <Public {logo} />
{:else if !org}
  <div class="center">
    {@render logo()}{#if error}<p>{error}</p>
      <button on:click={signout}>Sign in</button>{:else}<p>
        Opening your workspace…
      </p>{/if}
  </div>
{:else}
  {#if drawer}<button
      class="shade"
      aria-label="Close navigation"
      on:click={() => (drawer = false)}
    ></button>{/if}
  <aside class:drawer>
    <a class="brand" href="/app">{@render logo()}</a>
    <button class="studio" on:click={() => open("workspace")}>
      <span class="studioicon"><Camera size={18} /></span><span class="grow">
        {org.name}<small>{org.demo ? "Demo workspace" : org.m.role}</small>
      </span><ChevronsUpDown size={15} />
    </button>
    <nav>
      {#each nav as n, i}
        {#if manager || ["overview", "projects", "calendar", "media"].includes(n[0])}
          {#if i === 0 || i === 3 || i === 7 || i === 9}<h4>
              {i === 0
                ? "Workspace"
                : i === 3
                  ? "Business"
                  : i === 7
                    ? "Delivery"
                    : "Studio"}
            </h4>{/if}
          <a
            class:active={page === n[0]}
            href={path(n[0] === "overview" ? "" : n[0])}
          >
            <svelte:component
              this={n[2]}
              size={18}
            />{n[1]}{#if i === 4 && leads.some((l) => l.status === "New")}<b
                class="count"
              >
                {leads.filter((l) => l.status === "New").length}
              </b>{/if}
          </a>
        {/if}
      {/each}
    </nav>
    <div class="bottom">
      {#if manager}<a class="storage" href={path("media")}>
          <strong class="flex"><Cloud size={17} />Storage</strong><progress
            max={org.limit}
            value={usage}
          ></progress><small>{size(usage)} of {org.limit / 1e9} GB used</small>
        </a>{/if}
      <button class="profile" on:click={() => open("workspace")}>
        <span class="avatar" style={org.demo ? assetPhoto(11) : ""}>
          {org.demo ? "" : initials(org.m.name)}
        </span><span class="grow">
          {org.m.name}<small>{org.m.role}</small>
        </span><Ellipsis size={18} />
      </button>
    </div>
  </aside>
  <main>
    <header>
      <button
        class="mobile icon"
        aria-label="Menu"
        on:click={() => (drawer = true)}
      >
        <Menu />
      </button><span class="crumb">
        {org.name}<ChevronRight size={15} /><b>{title}</b>
      </span>
      <div class="search">
        <Search size={17} /><input
          placeholder="Search workspace…"
          aria-label="Search workspace"
          bind:value={search}
          on:keydown={(e) => {
            if (e.key === "Escape") search = "";
            if (e.key === "Enter" && matches[0]) go(path(matches[0][1]));
          }}
        />
        {#if search}<button
            class="icon"
            aria-label="Clear search"
            on:click={() => (search = "")}
          >
            <X size={14} />
          </button>
          <div class="results">
            {#each matches as x}<a href={path(x[1])}>{x[0]}</a>{:else}<p>
                No results
              </p>{/each}
          </div>{/if}
      </div>
      <button
        class="icon bell"
        aria-label="Recent activity"
        on:click={() => open("activity")}
      >
        <Bell size={20} />{#if leads.some((l) => l.status === "New")}<i
          ></i>{/if}
      </button>
      <button
        class="avatar"
        aria-label="Account"
        style={org.demo ? assetPhoto(11) : ""}
        on:click={() => open("workspace")}
      >
        {org.demo ? "" : initials(org.m.name)}
      </button>
    </header>
    <div class="content">
      {#if error && !modal}<p class="danger" role="alert">{error}</p>{/if}
      {#if selected}<a class="text" href={path(page)}>
          <ArrowLeft size={15} />Back to {title}
        </a>{/if}
      <div class="row intro">
        <div>
          <h1>
            {page === "overview"
              ? "Studio overview"
              : project?.event.name || title}
          </h1>
          {#if page === "overview"}<p>
              {date(today(), {
                weekday: "long",
                month: "long",
                day: "numeric",
                year: "numeric",
              })}
            </p>{/if}
        </div>
        {#if !selected && actions[page] && (manager || page === "media") && (page !== "team" || org.m.role === "Owner")}
          <button class="primary" on:click={() => open(actions[page])}>
            <Plus size={18} />{page === "team"
              ? "Invite member"
              : page === "media"
                ? "Upload files"
                : "New " + actions[page]}
          </button>{/if}
      </div>
      {#if page === "overview"}
        <div class="metrics">
          {#each metrics as m}<a
              class={"panel metric " + m[3]}
              href={path(m[3])}
            >
              <div class="flex">
                <span class={"symbol " + m[4]}>
                  <svelte:component this={m[2]} size={19} />
                </span>{m[0]}
              </div>
              <b>{m[1]}</b><small>{m[5]}</small>
            </a>{/each}
        </div>
        <div class="columns">
          <div class="stack">
            <section class="panel">
              {@render heading(
                "Recent projects",
                "projects",
              )}{@render projectTable(
                (org.demo
                  ? projects.slice(8).reverse().concat(projects.slice(0, 8))
                  : projects.slice().reverse()
                ).slice(0, 5),
              )}
            </section>
            {#if manager}<section class="panel">
                {@render heading(
                  "Recent enquiries",
                  "enquiries",
                )}{@render leadList(leads.slice(0, 4))}
              </section>{/if}
          </div>
          <div class="stack">
            <section class="panel">
              {@render heading(
                "Upcoming events",
                "calendar",
              )}{@render eventList(upcoming.slice(0, 4))}
            </section>
            <section class="panel">
              <div class="panelhead"><h2>Quick actions</h2></div>
              {#each (manager ? [["client", "Add client", Users], ["quotation", "Create quotation", FileText], ["gallery", "Create gallery", Images]] : []).concat( [["upload", "Upload files", Cloud]] ) as a}
                <button class="entry" on:click={() => open(String(a[0]))}>
                  <svelte:component this={a[2] as any} size={18} /><span
                    class="grow"
                  >
                    {a[1]}
                  </span><ArrowUpRight size={16} />
                </button>
              {/each}
            </section>
          </div>
        </div>
      {:else if page === "projects" && !selected}
        <section class="panel">
          <div class="panelhead">
            <select aria-label="Filter status" bind:value={filter}>
              <option value="">
                All projects
              </option>{#each [...stages, "Cancelled"] as status}<option>
                  {status}
                </option>{/each}
            </select>
          </div>
          {@render projectTable(
            projects
              .filter((p) => !filter || filter === p.event.status)
              .reverse(),
          )}
        </section>
      {:else if page === "calendar"}
        <div class="columns">
          {#each [upcoming, schedule
              .filter((p) => !upcoming.includes(p))
              .reverse()] as list, i}<section class="panel">
              <div class="panelhead">
                <h2>
                  {i ? "Past events with active work" : "Upcoming events"} · {org.zone}
                </h2>
              </div>
              {@render eventList(list)}
            </section>{/each}
        </div>
      {:else if project}
        {@const p = project}
        {@const next = stages[stages.indexOf(p.event.status) + 1]}
        {@const editable = !["Completed", "Cancelled"].includes(p.event.status)}
        <div class="columns">
          <div class="stack">
            <section class="panel pad">
              <div class="row">
                <strong>#{p.id.slice(0, 8)}</strong>{@render pill(
                  p.event.status,
                )}
              </div>
              <p>{w.clients[p.event.clientId]?.name} · {p.event.location}</p>
              <p>
                {fmt(p.event.date)} at {time(p.event.date)} ({org.zone}) · {p
                  .event.minutes} min
              </p>
              <p>Delivery by {fmt(p.due)}</p>
              <p>{p.event.notes} {p.reason}</p>
              {#if manager && editable}<div class="flex wrap">
                  <button
                    class="primary"
                    on:click={() =>
                      mutate("status", { id: p.id, status: next })}
                  >
                    Move to {next}
                  </button><button
                    on:click={() =>
                      open("project", {
                        ...p.event,
                        id: p.id,
                        due: p.due,
                        amount: p.amount,
                      })}
                  >
                    Edit schedule
                  </button><button on:click={() => open("cancel", p)}>
                    Cancel project
                  </button>
                </div>{/if}
            </section>
            <section class="panel">
              <div class="row panelhead">
                <h2>Deliverables</h2>
                {#if manager && editable}<button
                    on:click={() => open("deliverable", p)}
                  >
                    Add
                  </button>{/if}
              </div>
              {#each rows(p.outputs) as d}<label class="entry">
                  <input
                    type="checkbox"
                    checked={d.done}
                    disabled={!editable}
                    on:change={(e) => {
                      e.currentTarget.checked = d.done;
                      mutate("deliverables", {
                        projectId: p.id,
                        id: d.id,
                        data: { ...d, done: !d.done },
                      });
                    }}
                  />{d.quantity} × {d.name} · {fmt(d.due)}
                </label>{:else}<p>No deliverables</p>{/each}
            </section>
            <section class="panel">
              <div class="row panelhead">
                <h2>Project media</h2>
                <button on:click={() => open("upload", p)}>Upload files</button>
              </div>
              {@render library(p.id)}
            </section>
          </div>
          <div class="stack">
            {#if manager}<section class="panel pad">
                <h2>Payments</h2>
                <p>Agreed {cash(p.amount)}</p>
                <p>Paid {cash(p.paid)}</p>
                <h2>Due {cash(p.balance)}</h2>
                {#each p.payments as pay}<p>
                    {pay.date} · {pay.method} · {pay.reference} · {pay.refund
                      ? "-"
                      : ""}{cash(pay.amount)}
                  </p>{/each}
                {#if p.event.status !== "Completed"}<button
                    on:click={() => open("payment", p)}
                  >
                    Record payment or refund
                  </button>{/if}
              </section>{/if}
            <section class="panel pad">
              <h2>Team</h2>
              {#each org.members.filter((m) => p.team[m.userId]) as m}<p>
                  {m.name} · {p.team[m.userId]}
                </p>{/each}
              {#if manager}<button on:click={() => open("assignment", p)}>
                  Manage assignments
                </button>{/if}
            </section>
          </div>
        </div>
      {:else if page === "clients"}
        {#if selected && w.clients[selected]}
          {@const c = w.clients[selected]}
          <div class="stack">
            <section class="panel pad">
              <div class="row">
                <h2>{c.name}</h2>
                <button on:click={() => open("client", { ...c, id: selected })}>
                  Edit client
                </button>
              </div>
              <p>{c.type} · {c.email} · {c.phone}</p>
              <p>{c.notes}</p>
              <button
                on:click={() =>
                  mutate("clients", {
                    id: selected,
                    data: { ...c, archived: !c.archived },
                  })}
              >
                {c.archived ? "Restore" : "Archive"}
              </button>
            </section>
            <section class="panel">
              {@render projectTable(
                projects.filter((p) => p.event.clientId === selected),
              )}
            </section>
          </div>
        {:else}<section class="panel">
            <div class="panelhead">
              <input placeholder="Search clients" bind:value={filter} />
            </div>
            {#each clients
              .filter((c) => (c.name + c.phone + c.email)
                  .toLowerCase()
                  .includes(filter.toLowerCase()))
              .reverse() as c}
              <a class="entry" href={path("clients/" + c.id)}>
                <span class="avatar">{initials(c.name)}</span><span
                  class="grow"
                >
                  {c.name}
                  {c.archived ? "(archived)" : ""}<small>
                    {c.email} · {c.phone}
                  </small>
                </span>{c.type}<ChevronRight size={16} />
              </a>{:else}<p>No clients found</p>{/each}
          </section>{/if}
      {:else if page === "enquiries"}
        {#if selected && w.enquiries[selected]}
          {@const e = w.enquiries[selected]}
          <section class="panel pad">
            <div class="row">
              <h2>{e.name}</h2>
              {@render pill(e.status)}
            </div>
            <a class="text" href={path("clients/" + e.clientId)}>
              {w.clients[e.clientId].name}
            </a>
            <p>{fmt(e.date)} · {time(e.date)} · {e.location}</p>
            <p>{e.notes}</p>
            <div class="flex wrap">
              {#if ["New", "Contacted", "Rejected"].includes(e.status)}<button
                  on:click={() => open("enquiry", { ...e, id: selected })}
                >
                  Edit enquiry
                </button>{/if}
              {#if ["New", "Contacted"].includes(e.status)}<button
                  class="primary"
                  on:click={() => open("quotation", { enquiryId: selected })}
                >
                  Create quotation
                </button>{:else}<a href={path("quotations")}>
                  View quotations
                </a>{/if}
            </div>
          </section>
        {:else}<section class="panel">
            <a class="text panelhead" href={"/enquiry/" + org.slug}>
              Public enquiry form <ArrowUpRight size={16} />
            </a>{@render leadList(leads)}
          </section>{/if}
      {:else if page === "packages"}
        <section class="panel">
          {#each rows(w.packages) as pack}<button
              class="entry"
              on:click={() => open("package", pack)}
            >
              <span class="grow">
                {pack.name}
                {pack.active ? "" : "(inactive)"}<small>
                  {pack.type} · {pack.notes}
                </small>
              </span>{cash(pack.price)}<ChevronRight size={16} />
            </button>{:else}<p>No packages yet</p>{/each}
        </section>
      {:else if page === "quotations"}
        <div class="stack">
          {#each rows(w.quotes).reverse() as q}<section class="panel pad">
              <div class="row">
                <h2>{w.enquiries[q.enquiryId].name}</h2>
                {@render pill(q.status)}
              </div>
              {#each q.items as line}<p>
                  {line.name} · {line.quantity} × {cash(line.price)}
                </p>{/each}
              <strong>{cash(q.total)}</strong>
              <p>Discount {cash(q.discount)} · Valid through {q.expiry}</p>
              {#if q.status === "Draft"}<button
                  class="primary"
                  on:click={() => mutate("send", { id: q.id })}
                >
                  Send quotation
                </button>
              {:else if q.status === "Accepted"}<button
                  class="primary"
                  on:click={() => mutate("convert", { id: q.id })}
                >
                  {w.enquiries[q.enquiryId].status === "Converted"
                    ? "View project"
                    : "Confirm booking"}
                </button>
              {:else if q.status === "Sent"}<button
                  on:click={() => mutate("withdraw", { id: q.id })}
                >
                  Withdraw quote
                </button>{/if}
            </section>
          {:else}<p>No quotations yet. Start with an enquiry.</p>{/each}
        </div>
      {:else if page === "media"}<section class="panel">
          {@render library("")}
        </section>
      {:else if page === "galleries"}
        <div class="cards">
          {#each rows(w.galleries) as g}<section class="panel pad">
              <div class="row">
                <h2>{g.name}</h2>
                {@render pill(g.published ? "Published" : "Private")}
              </div>
              <p>
                {g.assets.length} files · Expires {g.expiry} · {g.download
                  ? "Downloads allowed"
                  : "View only"}
              </p>
              <div class="flex wrap">
                <button class="primary" on:click={() => open("recipient", g)}>
                  {g.published ? "Share again" : "Publish & share"}
                </button>{#if g.published}<button
                    on:click={() => mutate("revoke", { id: g.id })}
                  >
                    Revoke all links
                  </button>{:else}<button
                    on:click={() => open("delete gallery", g)}
                  >
                    Delete gallery
                  </button>{/if}
              </div>
            </section>{:else}<p>
              No galleries yet. Upload project media to get started.
            </p>{/each}
        </div>
      {:else if page === "team"}<section class="panel">
          {#each org.members as m}<div class="entry">
              <span class="grow">
                {m.name}<small>{m.email}</small>
              </span>{m.role}{#if m.role !== "Owner" && org.m.role === "Owner"}<button
                  on:click={() => open("role", m)}
                >
                  Change
                </button>{/if}
            </div>{/each}
        </section>
      {:else if page === "settings" && manager}<div class="stack">
          <section class="panel pad">
            <h2>{org.name}</h2>
            <p>{org.currency} · {org.zone}</p>
            {#if org.m.role === "Owner"}<button
                on:click={() => open("settings", org)}
              >
                Edit studio
              </button>{/if}
            <p>Enquiry form</p>
            <a class="text" href={"/enquiry/" + org.slug}>
              {location.origin}/enquiry/{org.slug}
            </a>
          </section>
          <section class="panel">
            <div class="panelhead"><h2>Email delivery</h2></div>
            {#each org.mail as mail}<div class="entry">
                <div class="grow">
                  {mail.subject}<small>{mail.email}</small>
                </div>
                {mail.state}{#if !["Queued", "Sent"].includes(mail.state)}<button
                    on:click={() => mutate("retry", { id: mail.id })}
                  >
                    Retry
                  </button>{/if}
              </div>{:else}<p>No messages</p>{/each}
          </section>
        </div>
      {:else}<p>Page unavailable</p>{/if}
    </div>
  </main>

  {#snippet library(id: string)}
    <div class="cards pad">
      {#each rows(w.media).filter((a) => !id || a.projectId === id) as a}
        <div class="asset">
          {#if a.state === "Ready"}
            {#if a.mime === "video/mp4"}<video
                controls
                src={base + "media/" + a.id + "?studio=" + org.id}
                muted
              ></video>{:else}<a
                href={base + "media/" + a.id + "?studio=" + org.id}
              >
                <img
                  src={base +
                    "media/" +
                    a.id +
                    "?studio=" +
                    org.id +
                    "&thumb=true"}
                  alt={a.name}
                />
              </a>{/if}
          {:else}<p>{a.state}</p>{/if}
          <strong>{a.name}</strong><small>
            {size(a.size)} · {w.projects[a.projectId].event.name}
          </small>
          {#if a.state === "Failed"}<button
              on:click={() => open("upload", { id: a.projectId })}
            >
              Retry upload
            </button>{/if}
          {#if manager || a.state !== "Ready"}<button
              on:click={() => open("remove", a)}
            >
              Remove
            </button>{/if}
        </div>{:else}<p>No media uploaded</p>{/each}
    </div>
  {/snippet}
  <dialog
    bind:this={dialog}
    on:close={() => {
      if (!dialog.open) modal = "";
    }}
  >
    <div class="row">
      <h2>
        {(
          {
            activity: "Recent activity",
            share: "Share private link",
            workspace: "Your workspace",
            profile: "Edit profile",
            recipient: "Share gallery",
            cancel: "Cancel project",
            settings: "Studio settings",
            role: "Member role",
            assignment: "Project team",
            upload: "Upload files",
            remove: "Remove file",
            payment: "Record transaction",
            invite: "Invite member",
          } as any
        )[modal] || (item.id ? "Edit " : "New ") + modal}
      </h2>
      <button class="icon" aria-label="Close" on:click={close}>
        <X size={20} />
      </button>
    </div>
    {#if modal === "workspace"}
      {#each studios as s}<button
          class="entry"
          on:click={() => {
            localStorage.studio = s.id;
            go("/app");
          }}
        >
          {s.name}
          {s.id === org.id ? "✓" : ""}
        </button>{/each}
      {#if org.demo}<p>
          This private demo uses fictional data. Create a separate studio for
          your work.
        </p>
        <a class="text" href="/register">Register studio</a>{/if}
      <button class="entry" on:click={() => open("profile", org.m)}>
        Edit profile
      </button><button class="entry" on:click={signout}>
        <LogOut size={16} />Sign out
      </button>
    {:else if modal === "share"}<p>
        Send this link only to the intended recipient. Check email delivery in
        Settings.
      </p>
      <input
        readonly
        value={link}
        on:focus={(e) => e.currentTarget.select()}
      /><button
        class="primary"
        on:click={async () => {
          try {
            await navigator.clipboard.writeText(link);
            copied = true;
          } catch {
            error = "Select the link and copy it manually";
          }
        }}
      >
        <Copy size={16} />
        {copied ? "Copied" : "Copy link"}
      </button>
    {:else if modal === "activity"}
      {#each leads.filter((l) => l.status === "New") as l}<a
          class="entry"
          href={path("enquiries/" + l.id)}
        >
          New enquiry · {l.name}
        </a>{/each}
      {#each w.history.slice(0, 20) as h}<p>
          {h.actor} · {h.action.startsWith("Member ")
            ? h.action
            : h.action.split(" ")[0]} · {fmt(h.at)}
        </p>{/each}
      {#if !leads.length && !w.history.length}<p>No activity yet</p>{/if}
    {:else if modal}
      <Editor
        {org}
        {item}
        {modal}
        {mutate}
        {busy}
        {upload}
        {progress}
        stop={() => (uploadStop = true)}
      />
    {/if}
    {#if error}<p class="danger" role="alert">{error}</p>{/if}
  </dialog>
  {#if toast}<div class="toast" role="status">{toast}</div>{/if}
{/if}
