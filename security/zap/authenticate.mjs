// Authenticated-DAST auth driver: registers a throwaway user, completes the full
// password + TOTP login against the running CI stack, and writes the resulting
// aegis_session + aegis_csrf cookies to security/zap/auth.env for ZAP to consume.
//
// Why this works: /totp-setup returns the TOTP secret, so we can compute a live code
// with otplib — no DB seeding and no browser needed (Playwright's request API is a
// plain HTTP client with a cookie jar). The login endpoints are CSRF-exempt, so the
// auth sequence itself needs no CSRF token; ZAP needs it only for authenticated POSTs.
import { request } from "playwright";
import { authenticator } from "otplib";   // pinned v12 → SHA1/6/30 defaults match the otpauth URI
import { randomBytes } from "node:crypto";
import { writeFileSync } from "node:fs";

const BASE = process.env.ZAP_TARGET ?? "http://localhost:8080";
const suffix = randomBytes(6).toString("hex");
const email = `zap.${suffix}@example.com`;
const password = `Zap-${suffix}-Aa1!scan`;          // 12+ chars, 4 char-classes, not on the denylist
const displayName = "ZAP Scanner";

const ctx = await request.newContext({ baseURL: BASE, ignoreHTTPSErrors: true });
const must = async (label, res) => {
  if (!res.ok()) throw new Error(`${label} failed: ${res.status()} ${await res.text()}`);
  return res;
};

await must("register", await ctx.post("/api/WebPortal/register", { data: { email, displayName, password } }));
await must("login",    await ctx.post("/api/WebPortal/login",    { data: { email, password } }));

const setup = await (await must("totp-setup", await ctx.get("/api/WebPortal/totp-setup"))).json();
const code = authenticator.generate(setup.secret);
await must("verify-totp", await ctx.post("/api/WebPortal/verify-totp", { data: { code } }));

// touch an authenticated endpoint: confirms the session works AND guarantees a CSRF token is issued
await must("/me", await ctx.get("/api/WebPortal/me"));

const { cookies } = await ctx.storageState();
const val = (name) => cookies.find((c) => c.name === name)?.value;
const session = val("aegis_session");
const csrf = val("aegis_csrf");
if (!session || !csrf) throw new Error("authenticated but aegis_session / aegis_csrf cookie missing");

writeFileSync("security/zap/auth.env", `AEGIS_SESSION=${session}\nAEGIS_CSRF=${csrf}\n`);
console.log(`Authenticated as ${email}. Captured aegis_session + aegis_csrf for ZAP.`);
await ctx.dispose();
