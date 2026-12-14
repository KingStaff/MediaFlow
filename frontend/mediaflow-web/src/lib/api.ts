export const base = "/api/v1/";
export type Row = { id: string; [key: string]: any };
export const rows = (d: any): Row[] =>
  Object.entries(d || {}).map(([id, item]: any) => ({ ...item, id }));
export const empty = "00000000-0000-0000-0000-000000000000";
export const stages = [
  "Draft",
  "Confirmed",
  "Scheduled",
  "In progress",
  "Editing",
  "Review",
  "Delivered",
  "Completed",
];
export async function api<T = any>(
  route: string,
  body?: any,
  headers: Record<string, string> = {},
): Promise<T> {
  const response = await fetch(base + route, {
    method: body === undefined ? "GET" : "POST",
    headers: {
      "X-MediaFlow": "1",
      "X-Studio": localStorage.studio || "",
      ...(body instanceof Blob ? {} : { "Content-Type": "application/json" }),
      ...headers,
    },
    body: body instanceof Blob ? body : JSON.stringify(body),
  });
  const value = await response.json().catch(() => null);
  if (!response.ok)
    throw new Error(
      value?.error ||
        (response.status === 401
          ? "Sign in to continue"
          : response.status === 429
            ? "Please wait a minute and retry"
            : "Unable to save. Check all fields."),
    );
  return value;
}
export const date = (
  d: string,
  options: Intl.DateTimeFormatOptions = {
    month: "short",
    day: "numeric",
    year: "numeric",
  },
  zone = "Africa/Accra",
) => new Date(d).toLocaleDateString("en-US", { ...options, timeZone: zone });
export const today = (days = 0) =>
  new Date(Date.now() + days * 86400000).toISOString().slice(0, 10);
export const money = (value: number, currency = "GHS") =>
  (currency === "GHS" ? "GH₵ " : currency + " ") +
  value.toLocaleString("en-US", { maximumFractionDigits: 2 });
export const initials = (n: string) =>
  n
    ?.split(" ")
    .slice(0, 2)
    .map((x) => x[0])
    .join("");
export const assetPhoto = (n: number) =>
  "background-image:url(/portfolio.png);background-size:410% 410%;background-position:" +
  (n % 4) * 33.33 +
  "% " +
  Math.floor(n / 4) * 33.33 +
  "%";
export interface Member {
  userId: string;
  name: string;
  email: string;
  role: string;
  manager: boolean;
}
export interface StudioSnapshot {
  id: string;
  name: string;
  slug: string;
  currency: string;
  zone: string;
  demo: boolean;
  revision: string;
  limit: number;
  m: Member;
  members: Member[];
  mail: { id: string; subject: string; state: string; email: string }[];
  w: {
    clients: Record<
      string,
      {
        name: string;
        phone: string;
        email: string;
        type: string;
        archived: boolean;
        notes: string;
      }
    >;
    enquiries: Record<
      string,
      {
        name: string;
        clientId: string;
        status: string;
        date: string;
        location: string;
        notes: string;
      }
    >;
    projects: Record<string, any>;
    packages: Record<string, any>;
    media: Record<string, any>;
    quotes: Record<string, any>;
    galleries: Record<string, any>;
    history: { at: string; actor: string; action: string }[];
  };
}
