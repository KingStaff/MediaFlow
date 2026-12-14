<script lang="ts">
  import { onMount } from "svelte";
  import { api, base, money, empty, date } from "$lib/api";
  export let logo: any;
  const [, route, part] = location.pathname.split("/");
  const token = decodeURIComponent(part || "");
  let password = "";
  let info: any = {},
    error = "",
    success = "",
    busy = false,
    login = false,
    ready = false;
  const labels: any = {
    register: "Create your studio",
    login: "Sign in",
    invite: "Join studio",
    "forgot-password": "Request password reset",
    "reset-password": "Reset password",
    enquiry: "Event enquiry",
  };
  onMount(async () => {
    try {
      if (["invite", "portal", "quote"].includes(route))
        info = await api("access/view", { token });
      if (route === "enquiry") info = await api("enquiry/" + token);
      ready = true;
    } catch (e: any) {
      error = e.message;
    }
  });
  async function action(kind: string) {
    busy = true;
    error = "";
    try {
      info = await api("access/" + kind, { token, password });
    } catch (e: any) {
      error = e.message;
    } finally {
      busy = false;
    }
  }
  async function submit(e: SubmitEvent) {
    busy = true;
    error = "";
    const f: any = Object.fromEntries(
      new FormData(e.currentTarget as HTMLFormElement),
    );
    try {
      if (route === "enquiry") {
        await api("enquiry/" + token, {
          client: { name: f.name, email: f.email, phone: f.phone },
          event: {
            clientId: empty,
            date: new Date(f.date).toISOString(),
            name: f.type,
            location: f.location,
            notes: f.notes,
          },
        });
        success = "Your enquiry has been received.";
      } else {
        const path =
          route === "invite" ? (login ? "login" : "register") : route;
        await api("auth/" + path, { ...f, token });
        if (route === "invite" && login)
          await api("access/join", { token, name: f.name });
        if (route === "forgot-password")
          success =
            "If your account exists and email is configured, check your inbox.";
        else location.assign(route === "reset-password" ? "/login" : "/app");
      }
    } catch (e: any) {
      error = e.message;
    } finally {
      busy = false;
    }
  }
</script>

<div class="public" class:wide={route === "portal"}>
  {#if info.studio || route === "enquiry"}<h1>
      {info.studio || info.name}
    </h1>{:else}{@render logo()}{/if}
  <section class="panel pad">
    {#if !ready && !error}Loading…
    {:else if success}<p>{success}</p>
      {#if route !== "enquiry"}<a href="/login">Sign in</a>{/if}
    {:else if info.locked}
      <form on:submit|preventDefault={() => action("view")}>
        <label>
          Gallery password<input
            type="password"
            required
            bind:value={password}
          />
        </label><button class="primary" disabled={busy}>Unlock gallery</button>
      </form>
    {:else if ready && route === "portal"}
      <h2>{info.name}</h2>
      <p>Private gallery · {info.assets.length} files</p>
      <div class="cards">
        {#each info.assets as a}
          {@const url = base + "shared/" + a.id + "?gallery=" + info.gallery}
          <div class="asset">
            {#if a.mime.startsWith("video")}<video
                src={url}
                controls
                playsinline
                controlslist={info.download ? "" : "nodownload"}
              >
                <track kind="captions" />
              </video>{:else}<a href={url}>
                <img alt={a.name} src={url + "&thumb=true"} />
              </a>{/if}
            <p>{a.name}</p>
            {#if info.download}<a class="text" href={url + "&download=true"}>
                Download
              </a>{/if}
          </div>
        {/each}
      </div>
    {:else if ready && route === "quote"}
      {@const q = info.quote}
      <h2>{info.name}</h2>
      <p>{date(info.date)} · {q.status}</p>
      {#each q.items as line}<p>
          {line.name} · {line.quantity} × {money(line.price, q.currency)}
        </p>{/each}
      <p>Discount {money(q.discount, q.currency)}</p>
      <h2>Total {money(q.total, q.currency)}</h2>
      <p>Valid through {q.expiry}</p>
      {#if q.status === "Sent"}<div class="flex">
          <button
            disabled={busy}
            class="primary"
            on:click={() => action("accept")}
          >
            Accept quotation
          </button><button disabled={busy} on:click={() => action("reject")}>
            Reject
          </button>
        </div>{/if}
    {:else if ready && labels[route]}
      <h2>{labels[route]}</h2>
      <form on:submit|preventDefault={submit}>
        {#if route === "register"}<label>
            Studio name<input name="studio" required />
          </label>{/if}
        {#if ["register", "invite", "enquiry"].includes(route)}<label>
            Full name<input name="name" required />
          </label>{/if}
        <label>
          Email<input
            type="email"
            name="email"
            value={info.email ||
              new URLSearchParams(location.search).get("email") ||
              ""}
            readonly={route === "invite"}
            required
          />
        </label>
        {#if route === "enquiry"}
          <label>Phone<input name="phone" required /></label><label>
            Service or event type<input name="type" required />
          </label>
          <label>
            Event date and time (local)<input
              name="date"
              type="datetime-local"
              required
            />
          </label>
          <label>Location<input name="location" required /></label><label>
            Requirements<textarea name="notes"></textarea>
          </label>
        {:else if route !== "forgot-password"}<label>
            Password<input
              name="password"
              type="password"
              required
              minlength="10"
            />
          </label><small>
            At least 10 characters with a lowercase letter and a digit
          </small>{/if}
        <button class="primary" disabled={busy}>
          {busy
            ? "Please wait…"
            : route === "enquiry"
              ? "Send enquiry"
              : labels[route]}
        </button>
        {#if route === "invite"}<button
            type="button"
            on:click={() => (login = !login)}
          >
            {login ? "Use a new account" : "Use existing account"}
          </button>
        {:else if route === "login"}<a href="/register">Create a studio</a><a
            href="/forgot-password"
          >
            Forgot password?
          </a>
        {:else if route !== "enquiry"}<a href="/login">Sign in</a>{/if}
      </form>
    {:else if !error}<a href="/app">Open workspace</a>{/if}
    {#if error}<p role="alert" class="danger">{error}</p>{/if}
  </section>
</div>
