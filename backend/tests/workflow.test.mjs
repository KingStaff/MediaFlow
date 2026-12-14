import test from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { randomUUID } from "node:crypto";
import { setTimeout as wait } from "node:timers/promises";
const url = process.env.TEST_API || "http://127.0.0.1:5080/api/v1/";
function browser() {
  let cookies = {},
    studio = "";
  async function request(route, body, status = 200, headers = {}) {
    const res = await fetch(url + route, {
      headers: {
        "X-MediaFlow": "1",
        "X-Studio": studio,
        "Content-Type": Buffer.isBuffer(body)
          ? "application/octet-stream"
          : "application/json",
        Cookie: Object.values(cookies).join("; "),
        ...headers,
      },
      method: body === undefined ? "GET" : "POST",
      body: Buffer.isBuffer(body) ? body : JSON.stringify(body),
    });
    for (const c of res.headers.getSetCookie())
      cookies[c.split("=")[0]] = c.split(";")[0];
    const data = res.headers.get("Content-Type")?.includes("json")
      ? await res.json()
      : Buffer.from(await res.arrayBuffer());
    assert.equal(res.status, status, route + " " + (data.error || res.status));
    return data;
  }
  request.register = async (
    email = randomUUID() + "@example.com",
    token = "",
  ) => {
    await request("auth/register", {
      email,
      password: "Test1" + randomUUID(),
      name: "Alex",
      studio: "Studio",
      token,
    });
    studio = (await request("auth/me"))[0].id;
    return studio;
  };
  request.state = () => request("organizations/current");
  return request;
}
test("Isolated booking, assignments, payments and private media lifecycle", async () => {
  const a = browser(),
    b = browser(),
    staff = browser(),
    guest = browser();
  const org = await a.register();
  await b.register();
  await b("organizations/current", undefined, 403, { "X-Studio": org });
  await b(
    "clients",
    { data: { name: "Other", email: "other@example.com" } },
    403,
    { "X-Studio": org },
  );
  const slug = (await a.state()).slug;
  const event = {
    name: "Conference",
    date: "2030-01-01T12:00:00Z",
    location: "Accra",
    clientId: "00000000-0000-0000-0000-000000000000",
  };
  await guest("enquiry/" + slug, {
    client: { name: "Test", email: "test@example.com" },
    event,
  });
  const w = (await a.state()).w;
  const [lead] = Object.keys(w.enquiries);
  const e = w.enquiries[lead];
  assert.equal(Object.keys((await b.state()).w.clients).length, 0);
  const data = { event: e, amount: 200, due: "2030-01-10", currency: "GHS" };
  await b("projects", { data }, 404);
  const { id: q } = await a("quotations", {
    data: {
      enquiryId: lead,
      items: [{ name: "Photo", quantity: 2, price: 120.75 }],
      discount: 41.5,
      expiry: "2030-02-01",
    },
  });
  const token = (await a("send", { id: q })).link.split("/").pop();
  const quote = await guest("access/accept", { token });
  assert.equal(quote.quote.total, 200);
  await guest("access/reject", { token }, 400);
  const { id } = await a("convert", { id: q });
  assert.equal((await a("convert", { id: q })).id, id);
  const other = (await a("projects", { data })).id;
  const email = randomUUID() + "@example.com";
  const invite = await a("invite", { email, role: "Editor" });
  await staff.register(email, invite.link.split("/").pop());
  const userId = (await staff.state()).m.userId;
  await a("assign", { id, userId, role: "Editor" });
  await a("deliverables", {
    projectId: id,
    data: { name: "Film", quantity: 1, due: "2030-02-01" },
  });
  const visible = (await staff.state()).w;
  assert.deepEqual(Object.keys(visible.projects), [id]);
  assert.equal(visible.projects[id].amount, 0);
  const [key, task] = Object.entries(visible.projects[id].outputs)[0];
  await staff("deliverables", {
    id: key,
    projectId: id,
    data: { ...task, done: true },
  });
  await staff("payments", { id }, 403);
  await staff(
    "media/upload-sessions",
    { projectId: other, name: "x", size: 30 },
    403,
  );
  await a("status", { id, status: "Completed" }, 400);
  const payment = {
    date: "2026-01-01",
    amount: 200,
    method: "Cash",
    reference: "1",
  };
  await a("payments", { id, data: payment });
  await a("payments", {
    id,
    data: { ...payment, reference: "2", refund: true, amount: 40 },
  });
  assert.equal((await a.state()).w.projects[id].balance, 40);
  const files = [];
  for (const kind of ["image", "video", "invalid"]) {
    const bytes =
      kind === "invalid"
        ? Buffer.from("not media")
        : execFileSync("ffmpeg", [
            "-v",
            "error",
            "-f",
            "lavfi",
            "-i",
            "color=blue:s=96x96:d=1",
            ...(kind === "image"
              ? ["-frames:v", "1", "-f", "image2pipe", "-vcodec", "png"]
              : [
                  "-c:v",
                  "libx264",
                  "-f",
                  "mp4",
                  "-movflags",
                  "frag_keyframe+empty_moov",
                ]),
            "-",
          ]);
    const u = await staff("media/upload-sessions", {
      projectId: id,
      size: bytes.length,
      name: kind,
    });
    const h = { "X-Upload": u.signature };
    const prefix = "media/" + u.id + "/";
    await staff(prefix + "part", bytes.subarray(0, 4), 200, {
      ...h,
      "X-Offset": "0",
    });
    await staff(prefix + "complete", {}, 400, h);
    await staff(prefix + "part", bytes.subarray(4), 200, {
      ...h,
      "X-Offset": "4",
    });
    await staff(prefix + "complete", {}, 200, h);
    files.push({ id: u.id, bytes });
  }
  let media;
  for (let i = 0; i < 30; i++) {
    await wait(500);
    media = (await a.state()).w.media;
    if (Object.values(media).every((m) => m.state !== "Processing")) break;
  }
  assert.deepEqual(
    files.map((f) => media[f.id].state),
    ["Ready", "Ready", "Failed"],
  );
  const gallery = {
    projectId: id,
    name: "Private",
    assets: files.map((f) => f.id),
    expiry: "2030-02-01",
    download: true,
  };
  await a("galleries", { data: gallery }, 400);
  gallery.assets.pop();
  await a("galleries", { data: { ...gallery, projectId: other } }, 400);
  const g = (await a("galleries", { data: gallery })).id;
  const share = (await a("publish", { id: g, email })).link.split("/").pop();
  const locked = (
    await a("publish", { id: g, email, password: "TestViewer123" })
  ).link
    .split("/")
    .pop();
  assert.equal((await guest("access/view", { token: locked })).locked, true);
  await guest("access/view", { token: locked, password: "wrong" }, 403);
  await browser()("access/view", { token: locked, password: "TestViewer123" });
  const shared = "shared/" + files[0].id + "?gallery=" + g;
  await guest(shared, undefined, 403);
  await guest("access/view", { token: share });
  for (const file of files.slice(0, 2)) {
    await b("media/" + file.id, undefined, 404);
    assert.deepEqual(
      await guest("shared/" + file.id + "?gallery=" + g + "&download=true"),
      file.bytes,
    );
  }
  await guest("shared/" + files[1].id + "?gallery=" + g, undefined, 206, {
    Range: "bytes=0-10",
  });
  await a("revoke", { id: g });
  await guest(shared, undefined, 403);
  await guest("access/view", { token: share }, 403);
  await a("members", { userId, role: "Inactive" });
  await staff("organizations/current", undefined, 403);
});
