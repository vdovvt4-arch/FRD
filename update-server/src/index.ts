/**
 * FRD Engine — Live Website & Secured Signed Update Server (Cloudflare Workers + KV)
 * Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt32-hub)
 *
 * Endpoints:
 *   GET  /                                -> Live Arabic RTL landing page (reads latest release from KV)
 *   GET  /health                          -> Service status & ownership info
 *   GET  /v1/manifest.json                -> Latest RSA-3072 signed manifest (alias: /latest.json)
 *   GET  /v1/download/:tag/:filename      -> Secure streaming proxy to GitHub Releases asset
 *   PUT  /v1/admin/manifest               -> Publish signed manifest JSON (Bearer ADMIN_TOKEN)
 */

interface WorkerEnv extends Env {
  readonly ADMIN_TOKEN?: string;
}

interface ManifestFile {
  name: string;
  target: string;
  sha256: string;
  size: number;
  url: string;
}

interface SignedManifest {
  schemaVersion: number;
  version: string;
  minVersion?: string;
  publishedAt: string;
  notes?: string;
  keyId: string;
  signature: string;
  files: ManifestFile[];
}

const MANIFEST_KEY = "manifests/latest.json";
const SAFE_TAG_RE = /^v\d+\.\d+\.\d+(?:-[A-Za-z0-9.-]+)?$/;
const SAFE_FILENAME_RE = /^[A-Za-z0-9._-]{1,100}$/;
const ALLOWED_DOWNLOAD_FILES = new Set(["FRD.exe", "FRD-Core.exe", "SHA256SUMS.txt"]);
const SHA256_HEX_RE = /^[0-9A-Fa-f]{64}$/;
const SEMVER_RE = /^\d+\.\d+\.\d+(?:-[A-Za-z0-9.-]+)?$/;
const MAX_MANIFEST_BYTES = 64 * 1024;
const ALLOWED_TARGETS = new Set(["FRD.exe", "Engine/FRD-Core.exe"]);

const SECURITY_HEADERS: Record<string, string> = {
  "Strict-Transport-Security": "max-age=31536000; includeSubDomains; preload",
  "X-Content-Type-Options": "nosniff",
  "X-Frame-Options": "DENY",
  "Referrer-Policy": "no-referrer",
  "Permissions-Policy": "camera=(), microphone=(), geolocation=()",
};

function withSecurityHeaders(headers: HeadersInit = {}): Headers {
  const out = new Headers(headers);
  for (const [k, v] of Object.entries(SECURITY_HEADERS)) {
    out.set(k, v);
  }
  return out;
}

function escapeHtml(raw: string): string {
  return raw
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes <= 0) return "—";
  if (bytes >= 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  return `${Math.round(bytes / 1024)} KB`;
}

function jsonResponse(data: unknown, status = 200, extraHeaders: HeadersInit = {}): Response {
  const headers = withSecurityHeaders(extraHeaders);
  headers.set("Content-Type", "application/json; charset=utf-8");
  return new Response(JSON.stringify(data), { status, headers });
}

function logEvent(level: "info" | "warn" | "error", message: string, meta: Record<string, unknown> = {}): void {
  const payload = JSON.stringify({
    level,
    message,
    ts: new Date().toISOString(),
    ...meta,
  });
  if (level === "error") console.error(payload);
  else if (level === "warn") console.warn(payload);
  else console.log(payload);
}

async function verifyAdminBearer(request: Request, env: WorkerEnv): Promise<boolean> {
  const expected = env.ADMIN_TOKEN;
  if (!expected || expected.length < 24) return false;
  const auth = request.headers.get("Authorization") ?? "";
  if (!auth.startsWith("Bearer ")) return false;
  const provided = auth.slice(7).trim();
  if (!provided) return false;
  const encoder = new TextEncoder();
  const [providedDigest, expectedDigest] = await Promise.all([
    crypto.subtle.digest("SHA-256", encoder.encode(provided)),
    crypto.subtle.digest("SHA-256", encoder.encode(expected)),
  ]);
  return crypto.subtle.timingSafeEqual(providedDigest, expectedDigest);
}

function isAllowedHttpsUrl(raw: string, workerHost: string, repoSlug: string): boolean {
  try {
    const parsed = new URL(raw);
    if (parsed.protocol !== "https:") return false;
    if (parsed.hostname === workerHost && parsed.pathname.startsWith("/v1/download/")) return true;
    if (parsed.hostname === "github.com" && parsed.pathname.startsWith(`/${repoSlug}/releases/download/`)) return true;
    return false;
  } catch {
    return false;
  }
}

function validateManifest(
  obj: unknown,
  workerHost: string,
  repoSlug: string
): { ok: true; value: SignedManifest } | { ok: false; error: string } {
  if (!obj || typeof obj !== "object") return { ok: false, error: "Manifest must be a JSON object." };
  const m = obj as Partial<SignedManifest>;
  if (m.schemaVersion !== 1) return { ok: false, error: "Unsupported schemaVersion (expected 1)." };
  if (typeof m.version !== "string" || !SEMVER_RE.test(m.version)) return { ok: false, error: "Invalid semantic version." };
  if (m.minVersion !== undefined && (typeof m.minVersion !== "string" || !SEMVER_RE.test(m.minVersion))) {
    return { ok: false, error: "Invalid minVersion." };
  }
  if (typeof m.publishedAt !== "string" || Number.isNaN(Date.parse(m.publishedAt))) {
    return { ok: false, error: "Invalid publishedAt ISO timestamp." };
  }
  if (typeof m.keyId !== "string" || m.keyId.length < 1 || m.keyId.length > 64) {
    return { ok: false, error: "Missing or invalid keyId." };
  }
  if (typeof m.signature !== "string" || m.signature.length < 64) {
    return { ok: false, error: "Missing or invalid RSA-SHA256 signature." };
  }
  if (!Array.isArray(m.files) || m.files.length === 0 || m.files.length > 10) {
    return { ok: false, error: "Manifest must include 1 to 10 files." };
  }
  for (const f of m.files) {
    if (!f || typeof f !== "object") return { ok: false, error: "Invalid file entry." };
    if (typeof f.name !== "string" || !SAFE_FILENAME_RE.test(f.name) || f.name.includes("..")) {
      return { ok: false, error: "Invalid file name." };
    }
    if (typeof f.target !== "string" || !ALLOWED_TARGETS.has(f.target)) {
      return { ok: false, error: "Unsupported update target." };
    }
    if (typeof f.sha256 !== "string" || !SHA256_HEX_RE.test(f.sha256)) {
      return { ok: false, error: "Invalid file SHA-256." };
    }
    if (typeof f.size !== "number" || !Number.isInteger(f.size) || f.size <= 0) {
      return { ok: false, error: "Invalid file size." };
    }
    if (typeof f.url !== "string" || !isAllowedHttpsUrl(f.url, workerHost, repoSlug)) {
      return { ok: false, error: "Download URL must use HTTPS and point to this Worker or allowed GitHub repo." };
    }
  }
  return { ok: true, value: m as SignedManifest };
}

async function handleLandingPage(env: WorkerEnv, origin: string): Promise<Response> {
  const raw = await env.UPDATES_KV.get(MANIFEST_KEY, "text");
  let manifest: SignedManifest | null = null;
  if (raw) {
    try {
      manifest = JSON.parse(raw) as SignedManifest;
    } catch {
      manifest = null;
    }
  }

  const version = escapeHtml(manifest?.version ?? "1.4.2");
  const publishedDate = manifest?.publishedAt
    ? escapeHtml(manifest.publishedAt.slice(0, 10))
    : "2026-12-25";
  const notes = escapeHtml(
    manifest?.notes ?? "ترقية المحرك الأساسي إلى VODKA 0.9.0 مع تحديثات موقّعة رقمياً RSA-3072 عبر Cloudflare."
  );
  const frdFile = manifest?.files?.find((f) => f.target === "FRD.exe") ?? manifest?.files?.[0];
  const downloadUrl = escapeHtml(frdFile?.url ?? `${origin}/v1/download/v${version}/FRD.exe`);
  const sha256 = escapeHtml((frdFile?.sha256 ?? "").toUpperCase());
  const fileSize = escapeHtml(frdFile ? formatBytes(frdFile.size) : "—");
  const keyId = escapeHtml(manifest?.keyId ?? "frd-rsa-2026-01");
  const repoUrl = escapeHtml(env.ALLOWED_REPO);
  const rawBase = `https://raw.githubusercontent.com/${env.ALLOWED_REPO_SLUG}/main/docs/assets`;
  const owner = escapeHtml(env.OWNER_NAME);

  const html = `<!doctype html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>FRD Engine — الإصدار الرسمي v${version}</title>
  <meta name="description" content="FRD Engine — تطبيق تحكم وأداء عربي أصلي مبني على محرك VODKA 0.9.0 مع تحديثات موقّعة رقمياً عبر Cloudflare." />
  <style>
    :root{--bg:#070B14;--sidebar:#0A1020;--card:#0E1628;--border:#1A2741;--cyan:#0EA5E9;--bright:#38BDF8;--indigo:#6366F1;--text:#F1F5F9;--muted:#94A3B8;--dim:#64748B;--ok:#22C55E;}
    *{box-sizing:border-box;margin:0;padding:0}
    body{font-family:"Segoe UI Variable Text","Segoe UI",Tahoma,system-ui,sans-serif;background:radial-gradient(circle at 80% 0%,#0E2244 0%,var(--bg) 48%);color:var(--text);line-height:1.7;min-height:100vh}
    a{color:inherit;text-decoration:none}
    .wrap{max-width:1120px;margin:0 auto;padding:24px 20px 64px}
    .nav{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:12px 18px;border:1px solid var(--border);background:rgba(10,16,32,.82);backdrop-filter:blur(10px);border-radius:16px;margin-bottom:28px;flex-wrap:wrap}
    .brand{display:flex;align-items:center;gap:12px}
    .logo{background:linear-gradient(135deg,var(--cyan),var(--indigo));color:#fff;font-weight:900;font-size:14px;padding:5px 12px;border-radius:10px;direction:ltr;letter-spacing:.5px}
    .brand-title{font-weight:800;font-size:16px;direction:ltr}
    .status{display:inline-flex;align-items:center;gap:8px;padding:6px 14px;border-radius:999px;font-size:12.5px;font-weight:600;background:rgba(34,197,94,.12);border:1px solid rgba(34,197,94,.4);color:#86EFAC}
    .dot{width:8px;height:8px;border-radius:50%;background:var(--ok);box-shadow:0 0 10px var(--ok)}
    .hero{position:relative;overflow:hidden;border-radius:22px;padding:42px 36px;border:1px solid #1D3A5E;background:linear-gradient(135deg,#0A2342 0%,#1E1B4B 100%);margin-bottom:28px}
    .hero::after{content:"FRD";position:absolute;left:28px;bottom:-36px;font-size:180px;font-weight:900;color:#fff;opacity:.04;pointer-events:none;direction:ltr;line-height:1}
    .chip{display:inline-flex;align-items:center;gap:8px;background:rgba(14,165,233,.18);color:var(--bright);border:1px solid rgba(56,189,248,.35);padding:4px 12px;border-radius:8px;font-size:12.5px;font-weight:600;margin-bottom:14px}
    h1{font-size:clamp(28px,4.5vw,44px);font-weight:800;line-height:1.2;margin-bottom:12px}
    .lead{font-size:16px;color:#C4D1E6;max-width:720px;margin-bottom:26px}
    .actions{display:flex;flex-wrap:wrap;gap:12px;margin-bottom:22px}
    .btn{display:inline-flex;align-items:center;justify-content:center;gap:8px;padding:13px 24px;border-radius:12px;font-weight:700;font-size:15px;transition:.2s;border:1px solid transparent;cursor:pointer}
    .btn-primary{background:linear-gradient(135deg,var(--cyan),var(--indigo));color:#fff;box-shadow:0 10px 30px rgba(14,165,233,.32)}
    .btn-primary:hover{filter:brightness(1.08);transform:translateY(-1px)}
    .btn-sec{background:rgba(255,255,255,.06);border-color:rgba(255,255,255,.16);color:var(--text)}
    .btn-sec:hover{background:rgba(255,255,255,.11)}
    .meta-row{display:flex;flex-wrap:wrap;gap:18px;font-size:13px;color:var(--muted)}
    .meta-row b{color:var(--text);direction:ltr;display:inline-block}
    .hash-box{margin-top:16px;background:rgba(6,10,19,.85);border:1px solid var(--border);border-radius:12px;padding:10px 14px;font-family:Consolas,monospace;font-size:12px;color:#7DD3FC;direction:ltr;word-break:break-all;text-align:left}
    .section-title{font-size:21px;font-weight:800;margin:34px 0 14px}
    .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:14px}
    .card{background:var(--card);border:1px solid var(--border);border-radius:16px;padding:20px}
    .card h3{font-size:16px;margin-bottom:6px;color:var(--text)}
    .card p{font-size:13.5px;color:var(--muted)}
    .badge{display:inline-block;font-size:11.5px;font-weight:700;padding:3px 9px;border-radius:7px;background:rgba(14,165,233,.15);color:var(--bright);margin-bottom:10px;direction:ltr}
    .shots{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:16px}
    .shot{background:var(--card);border:1px solid var(--border);border-radius:16px;overflow:hidden}
    .shot img{width:100%;display:block;height:auto;border-bottom:1px solid var(--border)}
    .shot figcaption{padding:10px 14px;font-size:13px;color:var(--muted)}
    footer{margin-top:44px;padding-top:20px;border-top:1px solid var(--border);display:flex;flex-wrap:wrap;justify-content:space-between;gap:12px;font-size:13px;color:var(--dim)}
    footer a{color:var(--bright)}
  </style>
</head>
<body>
  <div class="wrap">
    <nav class="nav">
      <div class="brand">
        <span class="logo">FRD</span>
        <span class="brand-title">FRD ENGINE</span>
        <span style="color:var(--dim);font-size:12.5px;direction:ltr">v${version}</span>
      </div>
      <div class="status"><span class="dot"></span>سيرفر التحديثات يعمل — Cloudflare Edge</div>
    </nav>

    <section class="hero">
      <div class="chip">الإصدار الحيّ v${version} • محرك VODKA 0.9.0</div>
      <h1>مركز التحكم والتحديثات المحمية لمحرك FRD</h1>
      <p class="lead">${notes}</p>
      <div class="actions">
        <a class="btn btn-primary" href="${downloadUrl}">⬇ تحميل FRD.exe (v${version})</a>
        <a class="btn btn-sec" href="${repoUrl}" target="_blank" rel="noopener">عرض المشروع على GitHub</a>
        <a class="btn btn-sec" href="/v1/manifest.json" target="_blank" rel="noopener">بيان التحديث الموقّع (JSON)</a>
      </div>
      <div class="meta-row">
        <span>تاريخ النشر: <b>${publishedDate}</b></span>
        <span>الحجم: <b>${fileSize}</b></span>
        <span>مفتاح التوقيع: <b>${keyId}</b></span>
      </div>
      ${sha256 ? `<div class="hash-box">SHA-256: ${sha256}</div>` : ""}
    </section>

    <h2 class="section-title">لقطات من داخل التطبيق</h2>
    <div class="shots">
      <figure class="shot">
        <img src="${rawBase}/home.png" alt="واجهة الرئيسية في FRD Engine" loading="lazy" />
        <figcaption>الرئيسية — اختيار البروفايل، قراءة العتاد، وفحص المكتبات والتحديثات في الأعلى.</figcaption>
      </figure>
      <figure class="shot">
        <img src="${rawBase}/graphics.png" alt="إعدادات الرسوميات والأداء" loading="lazy" />
        <figcaption>الرسوميات والأداء — تحكم كامل بـ DLSS 4 وFrame Generation وSmooth Frame Pacing.</figcaption>
      </figure>
      <figure class="shot">
        <img src="${rawBase}/updates.png" alt="التحديثات الموقّعة وحول FRD" loading="lazy" />
        <figcaption>التحديثات وحول FRD — تحقق تلقائي من توقيع RSA-3072 وبصمة SHA-256 عبر Cloudflare.</figcaption>
      </figure>
    </div>

    <h2 class="section-title">طبقات الحماية والمزايا</h2>
    <div class="grid">
      <div class="card">
        <span class="badge">RSA-3072</span>
        <h3>تحديثات موقّعة رقمياً</h3>
        <p>يرفض FRD.exe أي تحديث غير موقّع بالمفتاح الخاص للمالك، مع تحقق HTTPS / TLS 1.2+ إلزامي.</p>
      </div>
      <div class="card">
        <span class="badge">SHA-256 + ROLLBACK</span>
        <h3>سلامة الملفات ورجوع تلقائي</h3>
        <p>يُفحص حجم الملف وبصمة SHA-256 قبل الاستبدال وبعده، مع نسخة احتياطية للرجوع التلقائي عند أي فشل.</p>
      </div>
      <div class="card">
        <span class="badge">VODKA 0.9.0</span>
        <h3>أحدث محرك ومظللات</h3>
        <p>تنظيم إطارات سلس (Smooth Frame Pacing)، مؤقت عالي الدقة، إصلاح المطر، و33 مظللاً محدّثاً.</p>
      </div>
      <div class="card">
        <span class="badge">CLOUDFLARE EDGE</span>
        <h3>سيرفر تحديثات حيّ ومحمي</h3>
        <p>بث مباشر للإصدارات مع مقارنة ثابتة الزمن للتوكن الإداري (timingSafeEqual) ومنع اختراق المسارات.</p>
      </div>
    </div>

    <footer>
      <span>Copyright © 2026 <strong>${owner}</strong> — FRD Engine (GPL-3.0-or-later)</span>
      <span><a href="${repoUrl}" target="_blank" rel="noopener">GitHub</a> · <a href="/health">/health</a> · <a href="/v1/manifest.json">/v1/manifest.json</a></span>
    </footer>
  </div>
</body>
</html>`;

  return new Response(html, {
    status: 200,
    headers: withSecurityHeaders({
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "public, max-age=60, s-maxage=60",
      "Content-Security-Policy": "default-src 'none'; img-src https://raw.githubusercontent.com data:; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'",
    }),
  });
}

async function handleGetManifest(request: Request, env: WorkerEnv): Promise<Response> {
  const raw = await env.UPDATES_KV.get(MANIFEST_KEY, "text");
  if (!raw) {
    return jsonResponse({ error: "No update manifest published yet." }, 404, { "Cache-Control": "no-store" });
  }
  const digestBuf = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(raw));
  const etag = '"' + Array.from(new Uint8Array(digestBuf)).slice(0, 16).map((b) => b.toString(16).padStart(2, "0")).join("") + '"';
  if (request.headers.get("If-None-Match") === etag) {
    return new Response(null, {
      status: 304,
      headers: withSecurityHeaders({ ETag: etag, "Cache-Control": "public, max-age=60, s-maxage=60" }),
    });
  }
  return new Response(raw, {
    status: 200,
    headers: withSecurityHeaders({
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "public, max-age=60, s-maxage=60",
      ETag: etag,
    }),
  });
}

async function handleDownload(tag: string, filename: string, env: WorkerEnv): Promise<Response> {
  if (!SAFE_TAG_RE.test(tag) || !ALLOWED_DOWNLOAD_FILES.has(filename)) {
    return jsonResponse({ error: "Invalid tag or filename." }, 400);
  }
  const upstreamUrl = `https://github.com/${env.ALLOWED_REPO_SLUG}/releases/download/${encodeURIComponent(tag)}/${encodeURIComponent(filename)}`;
  const upstream = await fetch(upstreamUrl, {
    headers: { "User-Agent": "FRD-Update-Server/1.0" },
    redirect: "follow",
  });
  if (!upstream.ok || !upstream.body) {
    logEvent("warn", "release_fetch_failed", { tag, filename, status: upstream.status });
    return jsonResponse({ error: "Release asset not found." }, upstream.status === 404 ? 404 : 502);
  }
  const headers = withSecurityHeaders({
    "Content-Type": filename.endsWith(".txt") ? "text/plain; charset=utf-8" : "application/octet-stream",
    "Content-Disposition": `attachment; filename="${filename}"`,
    "Cache-Control": "public, max-age=3600, immutable",
  });
  const contentLength = upstream.headers.get("Content-Length");
  if (contentLength) headers.set("Content-Length", contentLength);
  return new Response(upstream.body, { status: 200, headers });
}

async function handleAdminPutManifest(request: Request, env: WorkerEnv, workerHost: string): Promise<Response> {
  const lenHeader = request.headers.get("Content-Length");
  if (lenHeader && Number(lenHeader) > MAX_MANIFEST_BYTES) {
    return jsonResponse({ error: "Manifest payload too large." }, 413);
  }
  const rawText = await request.text();
  if (rawText.length > MAX_MANIFEST_BYTES) {
    return jsonResponse({ error: "Manifest payload too large." }, 413);
  }
  let parsed: unknown;
  try {
    parsed = JSON.parse(rawText);
  } catch {
    return jsonResponse({ error: "Invalid JSON body." }, 400);
  }
  const check = validateManifest(parsed, workerHost, env.ALLOWED_REPO_SLUG);
  if (!check.ok) return jsonResponse({ error: check.error }, 400);

  const normalized = JSON.stringify(check.value, null, 2);
  await env.UPDATES_KV.put(MANIFEST_KEY, normalized);
  logEvent("info", "manifest_published", {
    version: check.value.version,
    keyId: check.value.keyId,
    files: check.value.files.length,
  });
  return jsonResponse({ ok: true, version: check.value.version, keyId: check.value.keyId });
}

export default {
  async fetch(request: Request, env: WorkerEnv): Promise<Response> {
    const url = new URL(request.url);
    try {
      const isLocal = url.hostname === "localhost" || url.hostname === "127.0.0.1";
      if (!isLocal && url.protocol !== "https:") {
        return jsonResponse({ error: "HTTPS is required." }, 426);
      }
      if ((request.method === "GET" || request.method === "HEAD") && url.pathname === "/") {
        return await handleLandingPage(env, url.origin);
      }
      if (request.method === "GET" && url.pathname === "/health") {
        return jsonResponse({
          ok: true,
          service: "frd-update-server",
          storage: "kv+github-releases",
          app: env.APP_NAME,
          owner: env.OWNER_NAME,
          repo: env.ALLOWED_REPO,
        });
      }
      if (
        (request.method === "GET" || request.method === "HEAD") &&
        (url.pathname === "/v1/manifest.json" || url.pathname === "/latest.json")
      ) {
        return await handleGetManifest(request, env);
      }
      if (request.method === "GET" && url.pathname.startsWith("/v1/download/")) {
        const rest = url.pathname.slice("/v1/download/".length).split("/");
        if (rest.length !== 2) {
          return jsonResponse({ error: "Expected /v1/download/<tag>/<filename>." }, 400);
        }
        return await handleDownload(decodeURIComponent(rest[0]), decodeURIComponent(rest[1]), env);
      }
      if (url.pathname === "/v1/admin/manifest") {
        const authorized = await verifyAdminBearer(request, env);
        if (!authorized) {
          logEvent("warn", "admin_unauthorized", {
            path: url.pathname,
            method: request.method,
            ip: request.headers.get("CF-Connecting-IP") ?? "unknown",
          });
          return jsonResponse({ error: "Unauthorized." }, 401);
        }
        if (request.method === "PUT") {
          return await handleAdminPutManifest(request, env, url.hostname);
        }
        return jsonResponse({ error: "Method not allowed." }, 405);
      }
      return jsonResponse({ error: "Not found." }, 404);
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      logEvent("error", "unhandled_error", { path: url.pathname, error: message });
      return jsonResponse({ error: "Internal server error." }, 500);
    }
  },
} satisfies ExportedHandler<WorkerEnv>;
