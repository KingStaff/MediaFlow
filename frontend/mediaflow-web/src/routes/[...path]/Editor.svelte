<script lang="ts">
  import { rows, today, money } from "$lib/api";
  export let org: any,
    item: any,
    modal: string,
    mutate: any,
    busy: boolean,
    upload: any,
    progress: string,
    stop: any;
  const w = org.w;
  const roles = ["Admin", "Photographer", "Videographer", "Editor"];
  const local = (d: string) =>
    d
      ? new Date(Date.parse(d) - new Date(d).getTimezoneOffset() * 60000)
          .toISOString()
          .slice(0, 16)
      : "";
  let projectId = item.id || Object.keys(w.projects)[0],
    lines = [{ name: "", price: 0, quantity: 1 }],
    discount = 0,
    files: FileList;
  function save(e: SubmitEvent) {
    const fd = new FormData(e.currentTarget as HTMLFormElement);
    const f: any = Object.fromEntries(fd);
    const id = item.id;
    const data = {
      name: f.name,
      clientId: f.clientId,
      date:
        f.date && f.date.includes("T")
          ? new Date(f.date).toISOString()
          : f.date,
      location: f.location,
      notes: f.notes,
      status: f.status || "New",
      minutes: +f.minutes,
    };
    switch (modal) {
      case "profile":
        return mutate("profile", f);
      case "delete gallery":
        return mutate("delete-gallery", { id });
      case "client":
        return mutate("clients", {
          id,
          data: { ...f, archived: item.archived },
        });
      case "enquiry":
        return mutate("enquiries", { id, data });
      case "project":
        return mutate("projects", {
          id,
          data: {
            event: data,
            amount: +f.amount,
            due: f.due,
            currency: org.currency,
          },
        });
      case "package":
        return mutate("service-packages", {
          id,
          data: { ...f, price: +f.price, active: !!f.active },
        });
      case "quotation":
        return mutate("quotations", { data: { ...f, discount, items: lines } });
      case "assignment":
        return mutate("assign", { id, ...f });
      case "deliverable":
        return mutate("deliverables", {
          projectId: id,
          data: { ...f, quantity: +f.quantity },
        });
      case "payment":
        return mutate("payments", {
          id,
          data: { ...f, amount: +f.amount, refund: f.type === "Refund" },
        });
      case "cancel":
        return mutate("status", { id, status: "Cancelled", ...f });
      case "settings":
        return mutate("settings", f);
      case "role":
        return mutate("members", { userId: item.userId, ...f });
      case "invite":
        return mutate("invite", f);
      case "gallery":
        return mutate("galleries", {
          data: {
            ...f,
            projectId,
            assets: fd.getAll("assets"),
            download: !!f.download,
          },
        });
      case "recipient":
        return mutate("publish", { id, ...f });
      case "upload":
        return upload(Array.from(files), projectId);
      case "remove":
        return mutate("media/" + id + "/cancel", {});
    }
  }
</script>

<form on:submit|preventDefault={save}>
  {#if ["profile", "client", "settings", "package", "project", "enquiry", "deliverable", "gallery"].includes(modal)}
    <label>
      Name<input
        name="name"
        value={item.event ? "" : item.name || ""}
        required
      />
    </label>
  {/if}
  {#if ["client", "recipient", "invite"].includes(modal)}
    <label>
      Email<input
        name="email"
        type="email"
        value={item.email ||
          (modal === "recipient"
            ? w.clients[w.projects[item.projectId].event.clientId].email
            : "")}
        required
      />
    </label>
  {/if}
  {#if modal === "recipient"}<label>
      Optional gallery password<input
        name="password"
        type="password"
        minlength="8"
        autocomplete="new-password"
      />
    </label>{/if}
  {#if modal === "client"}
    <label>Phone<input name="phone" value={item.phone || ""} /></label><label>
      Client type<select name="type" value={item.type}>
        <option>Individual</option><option>Corporate</option>
      </select>
    </label>
  {:else if ["project", "enquiry"].includes(modal)}
    <label>
      Client<select name="clientId" required value={item.clientId}>
        <option value="">
          Select client
        </option>{#each rows(w.clients).filter((c) => !c.archived) as c}<option
            value={c.id}
          >
            {c.name}
          </option>{/each}
      </select>
    </label>
    <a href="/app/clients">Manage clients</a>
    <label>
      Event date and time (device local)<input
        type="datetime-local"
        name="date"
        value={local(item.date)}
        required
      />
    </label>
    <label>
      Duration in minutes<input
        type="number"
        min="1"
        max="1440"
        name="minutes"
        value={item.minutes || 120}
        required
      />
    </label>
    <label>
      Location<input name="location" required value={item.location || ""} />
    </label>
    {#if modal === "project"}<label>
        Agreed amount ({org.currency})<input
          name="amount"
          value={item.amount}
          readonly={!!item.id}
          type="number"
          min="0"
          step=".01"
          required
        />
      </label>
    {:else if item.id}<label>
        Status<select name="status" value={item.status}>
          <option>New</option><option>Contacted</option><option>
            Rejected
          </option>
        </select>
      </label>{/if}
  {:else if modal === "package"}
    <label>
      Service type<input name="type" value={item.type || ""} required />
    </label>
    <label>
      Price ({org.currency})<input
        name="price"
        type="number"
        min="0"
        step=".01"
        value={item.price}
        required
      />
    </label>
    <label class="flex">
      <input
        name="active"
        checked={item.active !== false}
        type="checkbox"
      />Active
    </label>
  {:else if modal === "quotation"}
    <label>
      Enquiry<select name="enquiryId" value={item.enquiryId} required>
        <option value="">
          Select open enquiry
        </option>{#each rows(w.enquiries).filter( (l) => ["New", "Contacted"].includes(l.status) ) as l}<option
            value={l.id}
          >
            {l.name} · {w.clients[l.clientId].name}
          </option>{/each}
      </select>
    </label>
    {#each lines as line, i}
      <label>
        Item {i + 1}<input
          list="packs"
          required
          bind:value={line.name}
          on:input={(e) => {
            const pack = rows(w.packages).find(
              (p) => p.active && p.name === e.currentTarget.value,
            );
            if (pack) line.price = pack.price;
          }}
        />
      </label>
      <div class="flex">
        <label>
          Quantity<input
            type="number"
            min="1"
            required
            bind:value={line.quantity}
          />
        </label><label>
          Unit price<input
            type="number"
            min="0"
            step=".01"
            required
            bind:value={line.price}
          />
        </label>
        {#if lines.length > 1}<button
            type="button"
            on:click={() => (lines = lines.filter((_, j) => i !== j))}
          >
            Remove
          </button>{/if}
      </div>
    {/each}
    <datalist id="packs">
      {#each rows(w.packages).filter((p) => p.active) as p}<option
          value={p.name}
        ></option>{/each}
    </datalist>
    <button
      type="button"
      on:click={() => (lines = [...lines, { name: "", quantity: 1, price: 0 }])}
    >
      Add item
    </button>
    <label>
      Discount<input
        type="number"
        min="0"
        required
        step=".01"
        bind:value={discount}
      />
    </label>
    <h2>
      {money(
        lines.reduce((s, l) => s + l.price * l.quantity, 0) - discount,
        org.currency,
      )}
    </h2>
  {:else if modal === "assignment"}
    <label>
      Member<select required name="userId">
        {#each org.members.filter((m) => m.role !== "Inactive") as m}<option
            value={m.userId}
          >
            {m.name}
          </option>{/each}
      </select>
    </label><label>
      Responsibility (leave blank to unassign)<input name="role" />
    </label>
  {:else if modal === "deliverable"}
    <label>
      Quantity<input name="quantity" type="number" min="1" required value="1" />
    </label>
  {:else if modal === "payment"}
    <label>
      Transaction<select name="type">
        <option>Payment</option><option>Refund</option>
      </select>
    </label>
    <label>
      Amount ({org.currency})<input
        name="amount"
        type="number"
        min=".01"
        step=".01"
        required
      />
    </label>
    <label>
      Method<select name="method">
        <option>Mobile money</option><option>Bank transfer</option><option>
          Cash
        </option><option>Card</option>
      </select>
    </label>
    <label>Reference<input name="reference" required /></label>
    <label>
      Date<input
        name="date"
        type="date"
        required
        value={today()}
        max={today()}
      />
    </label>
  {:else if modal === "cancel"}<label>
      Reason<input name="reason" required />
    </label>
  {:else if modal === "settings"}
    <label>
      Currency<select name="currency" value={org.currency}>
        {#each ["GHS", "USD", "EUR", "GBP", "NGN", "KES"] as c}<option>
            {c}
          </option>{/each}
      </select>
    </label>
    <label>Time zone<input name="zone" required value={org.zone} /></label>
  {:else if ["role", "invite"].includes(modal)}
    <label>
      Role<select name="role" value={item.role || "Photographer"}>
        {#each roles as r}<option>
            {r}
          </option>{/each}{#if modal === "role"}<option>Inactive</option>{/if}
      </select>
    </label>
  {:else if ["upload", "gallery"].includes(modal)}
    <label>
      Project<select bind:value={projectId} required>
        {#each rows(w.projects) as p}<option value={p.id}>
            {p.event.name}
          </option>{/each}
      </select>
    </label>
    {#if modal === "upload"}<label>
        JPEG, PNG or H.264 MP4<input
          type="file"
          required
          multiple
          accept="image/png,image/jpeg,video/mp4"
          bind:files
        />
      </label>
      {#if progress}<p>{progress}</p>
        <button type="button" on:click={stop}>Cancel upload</button>{/if}
    {:else}
      {#each rows(w.media).filter((a) => a.state === "Ready" && a.projectId === projectId) as a}<label
          class="flex"
        >
          <input type="checkbox" name="assets" value={a.id} />{a.name}
        </label>{:else}<p>Upload media to this project first.</p>{/each}
      <label class="flex">
        <input type="checkbox" name="download" />Allow downloads
      </label>
    {/if}
  {:else if modal === "delete gallery"}<p>
      Delete {item.name}? Files remain in the media library.
    </p>{:else if modal === "remove"}<p>Permanently remove {item.name}?</p>{/if}
  {#if ["enquiry", "project", "package", "client"].includes(modal)}<label>
      Notes<textarea name="notes" value={item.notes || ""}></textarea>
    </label>{/if}
  {#if ["gallery", "quotation"].includes(modal)}<label>
      Expiry<input
        name="expiry"
        type="date"
        min={today()}
        value={today(14)}
        required
      />
    </label>{/if}
  {#if ["project", "deliverable"].includes(modal)}<label>
      Delivery date<input name="due" type="date" value={item.due} required />
    </label>{/if}
  <button class="primary" disabled={busy}>
    {busy
      ? "Saving…"
      : (
          {
            upload: "Upload",
            cancel: "Cancel project",
            remove: "Remove permanently",
            invite: "Create invitation",
            recipient: "Create private link",
          } as any
        )[modal] || "Save"}
  </button>
</form>
