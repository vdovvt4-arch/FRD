/**
 * FRD Engine — Live Showcase Website & Secured Signed Update Server
 * Cloudflare Workers + KV + GitHub Releases
 * Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt32-hub)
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
  for (const [k, v] of Object.entries(SECURITY_HEADERS)) out.set(k, v);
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
  const payload = JSON.stringify({ level, message, ts: new Date().toISOString(), ...meta });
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
    try { manifest = JSON.parse(raw) as SignedManifest; } catch { manifest = null; }
  }

  const version = escapeHtml(manifest?.version ?? "1.4.3");
  const publishedDate = manifest?.publishedAt ? escapeHtml(manifest.publishedAt.slice(0, 10)) : "2026-12-25";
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
  <title>FRD Engine v${version} — الموقع الرسمي والتحديثات المحمية</title>
  <meta name="description" content="FRD Engine — تطبيق تحكم وأداء عربي أصلي مبني على محرك VODKA 0.9.0 مع تحديثات موقّعة رقمياً عبر Cloudflare." />
  <link rel="icon" type="image/png" href="${rawBase}/icon.png" />
  <style>
    :root{
      --bg:#04070F;--surface:#0B1222;--surface2:#0F182E;--border:rgba(148,163,184,.14);
      --border-hi:rgba(56,189,248,.42);--cyan:#0EA5E9;--bright:#38BDF8;--indigo:#6366F1;
      --violet:#818CF8;--text:#F8FAFC;--muted:#94A3B8;--dim:#64748B;--ok:#22C55E;
    }
    *{box-sizing:border-box;margin:0;padding:0}
    html{scroll-behavior:smooth}
    body{
      font-family:"Segoe UI Variable Text","Segoe UI",Tahoma,system-ui,sans-serif;
      background:var(--bg);color:var(--text);line-height:1.7;min-height:100vh;overflow-x:hidden;
    }
    .bg-fx{position:fixed;inset:0;z-index:-2;pointer-events:none;overflow:hidden}
    .bg-fx::before{
      content:"";position:absolute;inset:-20%;
      background:
        radial-gradient(600px circle at 82% 12%,rgba(14,165,233,.20),transparent 60%),
        radial-gradient(640px circle at 15% 18%,rgba(99,102,241,.20),transparent 62%),
        radial-gradient(520px circle at 50% 85%,rgba(56,189,248,.09),transparent 65%);
      animation:drift 16s ease-in-out infinite alternate;
    }
    .bg-grid{
      position:fixed;inset:0;z-index:-1;pointer-events:none;
      background-image:linear-gradient(rgba(148,163,184,.04) 1px,transparent 1px),linear-gradient(90deg,rgba(148,163,184,.04) 1px,transparent 1px);
      background-size:48px 48px;
      mask-image:radial-gradient(ellipse 85% 65% at 50% 20%,#000 35%,transparent 100%);
    }
    @keyframes drift{from{transform:translate3d(0,0,0) scale(1)}to{transform:translate3d(-2%,2%,0) scale(1.06)}}
    @keyframes pulse{0%,100%{box-shadow:0 0 0 0 rgba(34,197,94,.55)}70%{box-shadow:0 0 0 8px rgba(34,197,94,0)}}
    a{color:inherit;text-decoration:none}
    .wrap{max-width:1160px;margin:0 auto;padding:22px 22px 72px}

    /* Nav */
    .nav{
      position:sticky;top:14px;z-index:20;
      display:flex;align-items:center;justify-content:space-between;gap:14px;
      padding:10px 18px;border:1px solid var(--border);
      background:rgba(7,11,20,.72);backdrop-filter:blur(16px);
      border-radius:18px;margin-bottom:34px;flex-wrap:wrap;
      box-shadow:0 16px 40px rgba(0,0,0,.35);
    }
    .brand{display:flex;align-items:center;gap:12px}
    .brand img{width:34px;height:34px;border-radius:9px;box-shadow:0 0 18px rgba(14,165,233,.35)}
    .brand-name{font-weight:900;font-size:16px;direction:ltr;letter-spacing:.6px}
    .brand-ver{font-size:11.5px;color:var(--bright);background:rgba(14,165,233,.14);border:1px solid rgba(56,189,248,.3);padding:2px 8px;border-radius:999px;direction:ltr;font-weight:700}
    .nav-links{display:flex;align-items:center;gap:18px;font-size:13.5px;color:var(--muted)}
    .nav-links a:hover{color:#fff}
    .live-pill{
      display:inline-flex;align-items:center;gap:8px;padding:6px 14px;border-radius:999px;
      font-size:12px;font-weight:700;background:rgba(34,197,94,.11);border:1px solid rgba(34,197,94,.38);color:#86EFAC;
    }
    .dot{width:8px;height:8px;border-radius:50%;background:var(--ok);animation:pulse 2.2s infinite}

    /* Hero */
    .hero{
      position:relative;text-align:center;padding:54px 24px 40px;border-radius:28px;
      border:1px solid rgba(56,189,248,.18);
      background:linear-gradient(180deg,rgba(14,22,40,.82) 0%,rgba(8,13,26,.92) 100%);
      box-shadow:0 30px 90px rgba(0,0,0,.5),inset 0 1px 0 rgba(255,255,255,.06);
      overflow:hidden;margin-bottom:26px;
    }
    .hero-glow{
      position:absolute;top:-120px;left:50%;transform:translateX(-50%);width:620px;height:280px;
      background:radial-gradient(ellipse,rgba(14,165,233,.28),transparent 70%);pointer-events:none;
    }
    .hero-icon{
      width:78px;height:78px;border-radius:20px;margin:0 auto 18px;display:block;
      box-shadow:0 14px 45px rgba(14,165,233,.35),0 0 0 1px rgba(255,255,255,.12);
    }
    .kicker{
      display:inline-flex;align-items:center;gap:8px;padding:5px 14px;border-radius:999px;
      background:rgba(99,102,241,.16);border:1px solid rgba(129,140,248,.38);
      color:#C7D2FE;font-size:12.5px;font-weight:700;margin-bottom:18px;direction:ltr;
    }
    h1{
      font-size:clamp(34px,5.2vw,56px);font-weight:900;line-height:1.15;letter-spacing:-.5px;margin-bottom:14px;
      background:linear-gradient(135deg,#FFFFFF 20%,#7DD3FC 60%,#A5B4FC 100%);
      -webkit-background-clip:text;background-clip:text;color:transparent;
    }
    .lead{font-size:17px;color:#C4D2E8;max-width:680px;margin:0 auto 28px}
    .cta-row{display:flex;flex-wrap:wrap;justify-content:center;gap:12px;margin-bottom:26px}
    .btn{
      display:inline-flex;align-items:center;justify-content:center;gap:9px;
      padding:14px 28px;border-radius:14px;font-weight:800;font-size:15px;
      transition:transform .2s,box-shadow .2s,background .2s;border:1px solid transparent;cursor:pointer;
    }
    .btn-primary{
      background:linear-gradient(135deg,var(--cyan),var(--indigo));color:#fff;
      box-shadow:0 12px 34px rgba(14,165,233,.38);
    }
    .btn-primary:hover{transform:translateY(-2px);box-shadow:0 18px 42px rgba(14,165,233,.50)}
    .btn-sec{background:rgba(255,255,255,.05);border-color:rgba(255,255,255,.15);color:var(--text)}
    .btn-sec:hover{background:rgba(255,255,255,.1);transform:translateY(-1px)}

    /* SHA bar */
    .sha-bar{
      max-width:760px;margin:0 auto;display:flex;align-items:center;gap:10px;flex-wrap:wrap;
      justify-content:space-between;padding:10px 14px;border-radius:13px;
      background:rgba(4,7,15,.85);border:1px solid var(--border);direction:ltr;
    }
    .sha-label{font-size:11px;font-weight:800;color:var(--bright);letter-spacing:.8px}
    .sha-val{font-family:"Cascadia Mono",Consolas,monospace;font-size:11.5px;color:#BAE6FD;word-break:break-all;flex:1;text-align:left}
    .copy-btn{
      border:1px solid rgba(56,189,248,.35);background:rgba(14,165,233,.14);color:#7DD3FC;
      padding:5px 12px;border-radius:8px;font-size:11.5px;font-weight:700;cursor:pointer;transition:.15s;
    }
    .copy-btn:hover{background:rgba(14,165,233,.28);color:#fff}

    /* Stats */
    .stats{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:14px;margin-bottom:44px}
    .stat{
      background:rgba(11,18,34,.78);border:1px solid var(--border);border-radius:18px;
      padding:18px 20px;backdrop-filter:blur(8px);
    }
    .stat-k{font-size:12px;color:var(--muted);margin-bottom:4px}
    .stat-v{font-size:20px;font-weight:800;direction:ltr;text-align:right;color:#fff}
    .stat-sub{font-size:11.5px;color:var(--dim);margin-top:2px}

    /* Showcase tabs */
    .sec-head{display:flex;align-items:end;justify-content:space-between;gap:14px;margin:46px 0 18px;flex-wrap:wrap}
    .sec-head h2{font-size:25px;font-weight:800}
    .sec-head p{font-size:14px;color:var(--muted)}
    .tabs{display:inline-flex;gap:6px;padding:5px;border-radius:13px;background:rgba(11,18,34,.9);border:1px solid var(--border);flex-wrap:wrap}
    .tab{
      border:0;background:transparent;color:var(--muted);padding:8px 16px;border-radius:9px;
      font-size:13px;font-weight:700;cursor:pointer;transition:.18s;font-family:inherit;
    }
    .tab.active,.tab:hover{color:#fff}
    .tab.active{background:linear-gradient(135deg,rgba(14,165,233,.32),rgba(99,102,241,.32));box-shadow:inset 0 0 0 1px rgba(56,189,248,.45)}
    .frame{
      border-radius:22px;padding:12px;border:1px solid rgba(56,189,248,.22);
      background:linear-gradient(180deg,rgba(15,24,46,.9),rgba(7,11,20,.95));
      box-shadow:0 28px 80px rgba(0,0,0,.55);
    }
    .frame img{width:100%;display:block;border-radius:14px;border:1px solid var(--border)}
    .frame img.hidden{display:none}
    .frame-cap{padding:12px 6px 4px;text-align:center;font-size:13.5px;color:var(--muted)}

    /* Bento */
    .bento{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:16px}
    .card{
      background:rgba(11,18,34,.8);border:1px solid var(--border);border-radius:20px;padding:24px;
      transition:border-color .2s,transform .2s;
    }
    .card:hover{border-color:var(--border-hi);transform:translateY(-2px)}
    .ic{
      width:44px;height:44px;border-radius:12px;display:flex;align-items:center;justify-content:center;
      margin-bottom:14px;background:rgba(14,165,233,.13);border:1px solid rgba(56,189,248,.28);color:var(--bright);
    }
    .ic.violet{background:rgba(99,102,241,.14);border-color:rgba(129,140,248,.32);color:#A5B4FC}
    .ic.green{background:rgba(34,197,94,.12);border-color:rgba(34,197,94,.3);color:#86EFAC}
    .card h3{font-size:17px;font-weight:800;margin-bottom:6px}
    .card p{font-size:13.5px;color:var(--muted)}

    /* Steps */
    .steps{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:16px}
    .step{background:rgba(11,18,34,.68);border:1px solid var(--border);border-radius:18px;padding:20px;display:flex;gap:14px;align-items:flex-start}
    .step-n{
      min-width:34px;height:34px;border-radius:10px;display:flex;align-items:center;justify-content:center;
      font-weight:900;background:linear-gradient(135deg,var(--cyan),var(--indigo));color:#fff;font-size:14px;
    }
    .step h4{font-size:15px;margin-bottom:3px}
    .step p{font-size:13px;color:var(--muted)}

    /* Footer */
    footer{
      margin-top:64px;padding:24px 0 0;border-top:1px solid var(--border);
      display:flex;flex-wrap:wrap;justify-content:space-between;align-items:center;gap:14px;font-size:13px;color:var(--dim);
    }
    footer a{color:var(--bright);margin-right:14px}
    footer a:hover{text-decoration:underline}
    @media(max-width:640px){.hero{padding:36px 18px 28px}.nav-links{display:none}}
  </style>
</head>
<body>
  <div class="bg-fx"></div>
  <div class="bg-grid"></div>
  <div class="wrap">
    <nav class="nav">
      <div class="brand">
        <img src="${rawBase}/icon.png" alt="FRD Logo" />
        <span class="brand-name">FRD ENGINE</span>
        <span class="brand-ver">v${version}</span>
      </div>
      <div class="nav-links">
        <a href="#preview">واجهة التطبيق</a>
        <a href="#security">الحماية</a>
        <a href="#start">طريقة التشغيل</a>
        <a href="${repoUrl}" target="_blank" rel="noopener">GitHub</a>
      </div>
      <div class="live-pill"><span class="dot"></span>متصل الآن · Cloudflare Edge</div>
    </nav>

    <section class="hero">
      <div class="hero-glow"></div>
      <img class="hero-icon" src="${rawBase}/icon.png" alt="FRD Engine Icon" />
      <div class="kicker">VODKA 0.9.0 Core • Signed RSA-3072 • Release v${version}</div>
      <h1>تجربة تحكم وتحديثات بمستوى آخر</h1>
      <p class="lead">${notes}</p>
      <div class="cta-row">
        <a class="btn btn-primary" href="${downloadUrl}">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/></svg>
          تحميل FRD.exe (v${version})
        </a>
        <a class="btn btn-sec" href="${repoUrl}" target="_blank" rel="noopener">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="currentColor"><path d="M12 .5C5.65.5.5 5.65.5 12a11.5 11.5 0 0 0 7.86 10.92c.58.1.79-.25.79-.56v-2c-3.2.7-3.87-1.36-3.87-1.36-.52-1.33-1.28-1.69-1.28-1.69-1.04-.71.08-.7.08-.7 1.15.08 1.76 1.18 1.76 1.18 1.03 1.76 2.7 1.25 3.36.96.1-.74.4-1.25.73-1.54-2.56-.29-5.25-1.28-5.25-5.7 0-1.26.45-2.29 1.18-3.1-.12-.29-.51-1.46.11-3.05 0 0 .97-.31 3.17 1.18a11 11 0 0 1 5.77 0c2.2-1.49 3.16-1.18 3.16-1.18.63 1.59.24 2.76.12 3.05.74.81 1.18 1.84 1.18 3.1 0 4.43-2.7 5.4-5.27 5.69.42.36.78 1.06.78 2.14v3.17c0 .31.21.67.8.56A11.5 11.5 0 0 0 23.5 12C23.5 5.65 18.35.5 12 .5Z"/></svg>
          مستودع GitHub
        </a>
        <a class="btn btn-sec" href="/v1/manifest.json" target="_blank" rel="noopener">بيان التوقيع JSON</a>
      </div>
      ${sha256 ? `<div class="sha-bar">
        <span class="sha-label">SHA-256</span>
        <span class="sha-val" id="shaText">${sha256}</span>
        <button class="copy-btn" type="button" id="copySha">نسخ البصمة</button>
      </div>` : ""}
    </section>

    <div class="stats">
      <div class="stat"><div class="stat-k">الإصدار الحالي</div><div class="stat-v">v${version}</div><div class="stat-sub">تاريخ النشر: ${publishedDate}</div></div>
      <div class="stat"><div class="stat-k">نواة المحرك</div><div class="stat-v">VODKA 0.9.0</div><div class="stat-sub">33 مظللاً محدّثاً + Frame Pacing</div></div>
      <div class="stat"><div class="stat-k">حجم التطبيق</div><div class="stat-v">${fileSize}</div><div class="stat-sub">ملف مستقل x64 لنظام Windows</div></div>
      <div class="stat"><div class="stat-k">التوقيع الرقمي</div><div class="stat-v">RSA-3072</div><div class="stat-sub">مفتاح موثق: ${keyId}</div></div>
    </div>

    <div id="preview">
      <div class="sec-head">
        <div>
          <h2>استعرض واجهة FRD Engine</h2>
          <p>لقطات حقيقية من داخل التطبيق — بدّل بين الصفحات بالأسفل.</p>
        </div>
        <div class="tabs" role="tablist">
          <button class="tab active" type="button" data-shot="home">الرئيسية</button>
          <button class="tab" type="button" data-shot="graphics">الرسوميات والأداء</button>
          <button class="tab" type="button" data-shot="updates">التحديثات وحول FRD</button>
        </div>
      </div>
      <div class="frame">
        <img id="shot-home" src="${rawBase}/home.png" alt="واجهة الرئيسية في FRD Engine" />
        <img id="shot-graphics" class="hidden" src="${rawBase}/graphics.png" alt="واجهة الرسوميات والأداء" />
        <img id="shot-updates" class="hidden" src="${rawBase}/updates.png" alt="واجهة التحديثات الموقّعة" />
        <div class="frame-cap" id="shotCap">الرئيسية — قراءة حية للعتاد والمكتبات، اختيار البروفايل، وشارة تحديث تلقائية في الشريط العلوي.</div>
      </div>
    </div>

    <div id="security">
      <div class="sec-head">
        <div>
          <h2>حماية متعددة الطبقات بدون أي تعقيد</h2>
          <p>التطبيق يثبّت رابط التحديث الرسمي داخلياً ويرفض أي عبث أو ملف غير موقّع.</p>
        </div>
      </div>
      <div class="bento">
        <div class="card">
          <div class="ic green"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><path d="m9 12 2 2 4-4"/></svg></div>
          <h3>توقيع رقمي RSA-3072</h3>
          <p>يرفض FRD.exe أي تحديث لا يطابق المفتاح العام المدمج — والمفتاح الخاص يبقى خارج المستودع تماماً.</p>
        </div>
        <div class="card">
          <div class="ic"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/></svg></div>
          <h3>رابط رسمي محمي ومغلق</h3>
          <p>واجهة التحديث تعرض زر «التحقق من التحديثات» فقط دون إمكانية تعديل الرابط، منعاً للروابط المزيفة.</p>
        </div>
        <div class="card">
          <div class="ic violet"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/></svg></div>
          <h3>فحص SHA-256 + رجوع تلقائي</h3>
          <p>يُفحص حجم وبصمة كل ملف قبل النسخ وبعده مع حفظ نسخة احتياطية والرجوع تلقائياً عند أي خطأ.</p>
        </div>
        <div class="card">
          <div class="ic"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg></div>
          <h3>أداء VODKA 0.9.0</h3>
          <p>تنظيم الإطارات السلس، مؤقت إطارات عالي الدقة، إصلاح المطر والسماء، و33 مظللاً محسّناً.</p>
        </div>
      </div>
    </div>

    <div id="start">
      <div class="sec-head">
        <div>
          <h2>ابدأ خلال دقيقة واحدة</h2>
          <p>بدون تثبيت معقد — تشغيل فوري ومحمول.</p>
        </div>
      </div>
      <div class="steps">
        <div class="step"><div class="step-n">1</div><div><h4>حمّل FRD.exe</h4><p>اضغط زر التحميل بالأعلى وتحقق من بصمة SHA-256 إن أحببت.</p></div></div>
        <div class="step"><div class="step-n">2</div><div><h4>افتح التطبيق واختر مجلد اللعبة</h4><p>يُحدّث تلقائياً مكتبات التشغيل ويفحص التحديثات بالخلفية.</p></div></div>
        <div class="step"><div class="step-n">3</div><div><h4>اختر البروفايل واضغط تشغيل</h4><p>استمتع بـ DLSS 4 وSmooth Frame Pacing مع تحكم كامل بالعربية.</p></div></div>
      </div>
    </div>

    <footer>
      <span>Copyright © 2026 <strong style="color:var(--text)">${owner}</strong> — FRD Engine (GPL-3.0-or-later)</span>
      <div>
        <a href="${repoUrl}" target="_blank" rel="noopener">GitHub</a>
        <a href="/health">/health</a>
        <a href="/v1/manifest.json">/v1/manifest.json</a>
      </div>
    </footer>
  </div>

  <script>
    (function(){
      var caps={
        home:"الرئيسية — قراءة حية للعتاد والمكتبات، اختيار البروفايل، وشارة تحديث تلقائية في الشريط العلوي.",
        graphics:"الرسوميات والأداء — تحكم كامل بـ DLSS 4 وتوليد الإطارات وSmooth Frame Pacing وإصلاح المطر.",
        updates:"التحديثات وحول FRD — زر نظيف للتحقق من التحديثات فقط بدون أي تعديل للروابط."
      };
      var tabs=document.querySelectorAll(".tab");
      for(var i=0;i<tabs.length;i++){
        tabs[i].addEventListener("click",function(){
          var key=this.getAttribute("data-shot");
          for(var j=0;j<tabs.length;j++) tabs[j].classList.remove("active");
          this.classList.add("active");
          ["home","graphics","updates"].forEach(function(k){
            var el=document.getElementById("shot-"+k);
            if(el) el.classList.toggle("hidden",k!==key);
          });
          var cap=document.getElementById("shotCap");
          if(cap&&caps[key]) cap.textContent=caps[key];
        });
      }
      var btn=document.getElementById("copySha");
      if(btn){
        btn.addEventListener("click",function(){
          var txt=document.getElementById("shaText").textContent;
          if(navigator.clipboard){navigator.clipboard.writeText(txt).then(function(){btn.textContent="تم النسخ ✓";setTimeout(function(){btn.textContent="نسخ البصمة"},1800)})}
        });
      }
    })();
  </script>
</body>
</html>`;

  return new Response(html, {
    status: 200,
    headers: withSecurityHeaders({
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "public, max-age=60, s-maxage=60",
      "Content-Security-Policy": "default-src 'none'; img-src https://raw.githubusercontent.com data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'",
    }),
  });
}

async function handleGetManifest(request: Request, env: WorkerEnv): Promise<Response> {
  const raw = await env.UPDATES_KV.get(MANIFEST_KEY, "text");
  if (!raw) return jsonResponse({ error: "No update manifest published yet." }, 404, { "Cache-Control": "no-store" });
  const digestBuf = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(raw));
  const etag = '"' + Array.from(new Uint8Array(digestBuf)).slice(0, 16).map((b) => b.toString(16).padStart(2, "0")).join("") + '"';
  if (request.headers.get("If-None-Match") === etag) {
    return new Response(null, { status: 304, headers: withSecurityHeaders({ ETag: etag, "Cache-Control": "public, max-age=60, s-maxage=60" }) });
  }
  return new Response(raw, {
    status: 200,
    headers: withSecurityHeaders({ "Content-Type": "application/json; charset=utf-8", "Cache-Control": "public, max-age=60, s-maxage=60", ETag: etag }),
  });
}

async function handleDownload(tag: string, filename: string, env: WorkerEnv): Promise<Response> {
  if (!SAFE_TAG_RE.test(tag) || !ALLOWED_DOWNLOAD_FILES.has(filename)) {
    return jsonResponse({ error: "Invalid tag or filename." }, 400);
  }
  const upstreamUrl = `https://github.com/${env.ALLOWED_REPO_SLUG}/releases/download/${encodeURIComponent(tag)}/${encodeURIComponent(filename)}`;
  const upstream = await fetch(upstreamUrl, { headers: { "User-Agent": "FRD-Update-Server/1.0" }, redirect: "follow" });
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
  if (lenHeader && Number(lenHeader) > MAX_MANIFEST_BYTES) return jsonResponse({ error: "Manifest payload too large." }, 413);
  const rawText = await request.text();
  if (rawText.length > MAX_MANIFEST_BYTES) return jsonResponse({ error: "Manifest payload too large." }, 413);
  let parsed: unknown;
  try { parsed = JSON.parse(rawText); } catch { return jsonResponse({ error: "Invalid JSON body." }, 400); }
  const check = validateManifest(parsed, workerHost, env.ALLOWED_REPO_SLUG);
  if (!check.ok) return jsonResponse({ error: check.error }, 400);
  await env.UPDATES_KV.put(MANIFEST_KEY, JSON.stringify(check.value, null, 2));
  logEvent("info", "manifest_published", { version: check.value.version, keyId: check.value.keyId, files: check.value.files.length });
  return jsonResponse({ ok: true, version: check.value.version, keyId: check.value.keyId });
}

export default {
  async fetch(request: Request, env: WorkerEnv): Promise<Response> {
    const url = new URL(request.url);
    try {
      const isLocal = url.hostname === "localhost" || url.hostname === "127.0.0.1";
      if (!isLocal && url.protocol !== "https:") return jsonResponse({ error: "HTTPS is required." }, 426);
      if ((request.method === "GET" || request.method === "HEAD") && url.pathname === "/") {
        return await handleLandingPage(env, url.origin);
      }
      if (request.method === "GET" && url.pathname === "/health") {
        return jsonResponse({ ok: true, service: "frd-update-server", storage: "kv+github-releases", app: env.APP_NAME, owner: env.OWNER_NAME, repo: env.ALLOWED_REPO });
      }
      if ((request.method === "GET" || request.method === "HEAD") && (url.pathname === "/v1/manifest.json" || url.pathname === "/latest.json")) {
        return await handleGetManifest(request, env);
      }
      if (request.method === "GET" && url.pathname.startsWith("/v1/download/")) {
        const rest = url.pathname.slice("/v1/download/".length).split("/");
        if (rest.length !== 2) return jsonResponse({ error: "Expected /v1/download/<tag>/<filename>." }, 400);
        return await handleDownload(decodeURIComponent(rest[0]), decodeURIComponent(rest[1]), env);
      }
      if (url.pathname === "/v1/admin/manifest") {
        if (!(await verifyAdminBearer(request, env))) {
          logEvent("warn", "admin_unauthorized", { path: url.pathname, method: request.method, ip: request.headers.get("CF-Connecting-IP") ?? "unknown" });
          return jsonResponse({ error: "Unauthorized." }, 401);
        }
        if (request.method === "PUT") return await handleAdminPutManifest(request, env, url.hostname);
        return jsonResponse({ error: "Method not allowed." }, 405);
      }
      return jsonResponse({ error: "Not found." }, 404);
    } catch (err) {
      logEvent("error", "unhandled_error", { path: url.pathname, error: err instanceof Error ? err.message : String(err) });
      return jsonResponse({ error: "Internal server error." }, 500);
    }
  },
} satisfies ExportedHandler<WorkerEnv>;
