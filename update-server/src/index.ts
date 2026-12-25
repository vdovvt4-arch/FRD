/**
 * FRD Engine — Official Release Page & Signed Update Server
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

async function handleLandingPage(request: Request, env: WorkerEnv, origin: string): Promise<Response> {
  const urlObj = new URL(request.url);
  const defaultEn = urlObj.searchParams.get("lang") === "en";
  const raw = await env.UPDATES_KV.get(MANIFEST_KEY, "text");
  let manifest: SignedManifest | null = null;
  if (raw) {
    try { manifest = JSON.parse(raw) as SignedManifest; } catch { manifest = null; }
  }

  const version = escapeHtml(manifest?.version ?? "1.5.0");
  const publishedDate = manifest?.publishedAt ? escapeHtml(manifest.publishedAt.slice(0, 10)) : "2026-12-25";
  const frdFile = manifest?.files?.find((f) => f.target === "FRD.exe") ?? manifest?.files?.[0];
  const downloadUrl = escapeHtml(frdFile?.url ?? `${origin}/v1/download/v${version}/FRD.exe`);
  const sha256 = escapeHtml((frdFile?.sha256 ?? "").toUpperCase());
  const fileSize = escapeHtml(frdFile ? formatBytes(frdFile.size) : "—");
  const keyId = escapeHtml(manifest?.keyId ?? "frd-rsa-2026-01");
  const repoUrl = escapeHtml(env.ALLOWED_REPO);
  const rawBase = `https://raw.githubusercontent.com/${env.ALLOWED_REPO_SLUG}/main/docs/assets`;
  const owner = escapeHtml(env.OWNER_NAME);

  const html = `<!doctype html>
<html lang="${defaultEn ? "en" : "ar"}" dir="${defaultEn ? "ltr" : "rtl"}">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>FRD Engine ${version} — Windows x64</title>
  <meta name="description" content="FRD Engine — 64-bit Windows launcher and configuration frontend for VODKA 0.9.0 with Arabic/English UI and RSA-3072 signed updates." />
  <link rel="icon" type="image/png" href="${rawBase}/icon.png" />
  <style>
    :root{
      --bg:#080B12;--panel:#0E1320;--panel2:#12192B;--line:#1D2740;--line2:#2A3759;
      --pink:#E11D74;--coral:#FF7A45;--cyan:#0EA5E9;--text:#EDF2F7;--muted:#94A3B8;--dim:#64748B;--ok:#22C55E;
    }
    *{box-sizing:border-box;margin:0;padding:0}
    body{
      font-family:"Segoe UI Variable Text","Segoe UI",Tahoma,-apple-system,sans-serif;
      background:var(--bg);color:var(--text);line-height:1.65;font-size:15px;
    }
    a{color:inherit;text-decoration:none}
    .top-rule{height:3px;background:linear-gradient(90deg,var(--pink) 0%,var(--coral) 45%,var(--cyan) 100%)}
    .bar{border-bottom:1px solid var(--line);background:#0A0E18}
    .bar-in{max-width:1180px;margin:0 auto;padding:0 24px;height:58px;display:flex;align-items:center;justify-content:space-between;gap:16px}
    .brand{display:flex;align-items:center;gap:11px;direction:ltr}
    .brand svg{width:28px;height:28px;flex-shrink:0}
    .brand-title{font-weight:800;font-size:15.5px;letter-spacing:.4px;color:#fff}
    .brand-sub{font-size:11px;font-weight:700;color:var(--pink);letter-spacing:.8px;margin-left:4px}
    .menu{display:flex;align-items:center;gap:22px;font-size:13.5px;color:var(--muted)}
    .menu a:hover{color:#fff}
    .lang-btn{
      border:1px solid var(--line2);background:var(--panel);color:var(--text);
      padding:5px 12px;border-radius:6px;font-size:12.5px;font-weight:700;cursor:pointer;font-family:inherit;
    }
    .lang-btn:hover{border-color:var(--cyan);color:#fff}

    .container{max-width:1180px;margin:0 auto;padding:44px 24px 72px}

    /* Split Hero */
    .split{display:grid;grid-template-columns:5fr 7fr;gap:40px;align-items:center;padding-bottom:48px;border-bottom:1px solid var(--line)}
    .ver-line{display:inline-flex;align-items:center;gap:8px;font-size:12.5px;color:var(--muted);margin-bottom:14px;direction:ltr}
    .ver-dot{width:7px;height:7px;border-radius:50%;background:var(--ok)}
    h1{font-size:36px;font-weight:800;line-height:1.18;color:#fff;margin-bottom:14px;letter-spacing:-.3px}
    .desc{color:var(--muted);font-size:15.5px;margin-bottom:24px}
    .actions{display:flex;flex-wrap:wrap;gap:10px;margin-bottom:22px}
    .btn-dl{
      display:inline-flex;align-items:center;gap:9px;background:var(--pink);color:#fff;
      padding:11px 20px;border-radius:7px;font-weight:700;font-size:14.5px;border:1px solid #F43F5E;
    }
    .btn-dl:hover{background:#F43F5E}
    .btn-alt{
      display:inline-flex;align-items:center;gap:8px;background:var(--panel);color:var(--text);
      padding:11px 16px;border-radius:7px;font-weight:600;font-size:14px;border:1px solid var(--line2);
    }
    .btn-alt:hover{border-color:#475B8A;background:var(--panel2)}

    .build-box{
      background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:12px 14px;
      font-size:12.5px;color:var(--muted);direction:ltr;text-align:left;
    }
    .build-row{display:flex;justify-content:space-between;gap:12px;padding:3px 0}
    .build-row span:last-child{color:var(--text);font-family:Consolas,monospace}
    .sha-line{
      margin-top:8px;padding-top:8px;border-top:1px solid var(--line);
      display:flex;align-items:center;justify-content:space-between;gap:10px;
      font-family:Consolas,monospace;font-size:11.5px;color:#7DD3FC;word-break:break-all;
    }
    .copy-link{
      background:transparent;border:1px solid var(--line2);color:var(--text);
      padding:2px 8px;border-radius:4px;font-size:11px;cursor:pointer;flex-shrink:0;
    }
    .copy-link:hover{border-color:var(--cyan)}

    /* Preview stage with subtle Vice horizon */
    .stage{
      position:relative;background:linear-gradient(180deg,#0E1528 0%,#1A122B 100%);
      border:1px solid var(--line2);border-radius:10px;padding:14px 14px 10px;overflow:hidden;
    }
    .vice-svg{position:absolute;left:0;right:0;bottom:0;height:110px;opacity:.32;pointer-events:none}
    .stage img{position:relative;z-index:2;width:100%;height:auto;display:block;border-radius:6px;border:1px solid #253354;box-shadow:0 18px 40px rgba(0,0,0,.55)}

    /* Screenshot Switcher */
    .sec{padding-top:44px}
    .sec-bar{display:flex;align-items:baseline;justify-content:space-between;gap:16px;flex-wrap:wrap;margin-bottom:16px;border-bottom:1px solid var(--line);padding-bottom:10px}
    .sec-bar h2{font-size:20px;font-weight:800;color:#fff}
    .tabs{display:flex;gap:18px;flex-wrap:wrap}
    .tab{
      background:none;border:0;border-bottom:2px solid transparent;color:var(--muted);
      padding:6px 2px;font-size:13.5px;font-weight:600;cursor:pointer;font-family:inherit;margin-bottom:-11px;
    }
    .tab:hover{color:#fff}
    .tab.active{color:#fff;border-bottom-color:var(--pink)}
    .viewer{background:var(--panel);border:1px solid var(--line);border-radius:9px;padding:12px}
    .viewer img{width:100%;height:auto;display:block;border-radius:5px;border:1px solid var(--line2)}
    .viewer img.hidden{display:none}
    .caption{margin-top:10px;font-size:13px;color:var(--muted)}

    /* Technical Specs Tables */
    .specs{display:grid;grid-template-columns:1fr 1fr;gap:24px;margin-top:18px}
    .spec-box{background:var(--panel);border:1px solid var(--line);border-radius:9px;overflow:hidden}
    .spec-head{padding:12px 16px;background:var(--panel2);border-bottom:1px solid var(--line);font-weight:700;font-size:14px;color:#fff}
    table{width:100%;border-collapse:collapse;font-size:13.5px}
    td{padding:10px 16px;border-bottom:1px solid var(--line);vertical-align:top}
    tr:last-child td{border-bottom:0}
    td.k{color:var(--muted);width:38%;font-weight:600}
    td.v{color:var(--text);direction:ltr;text-align:left;font-family:"Segoe UI",sans-serif}
    html[dir="rtl"] td.v{text-align:right}

    footer{
      margin-top:56px;padding-top:20px;border-top:1px solid var(--line);
      display:flex;justify-content:space-between;flex-wrap:wrap;gap:12px;font-size:12.5px;color:var(--dim);
    }
    footer a{color:var(--muted);margin:0 8px}
    footer a:hover{color:#fff}

    [data-en]{display:none}
    html[lang="en"] [data-ar]{display:none}
    html[lang="en"] [data-en]{display:inline}
    html[lang="en"] div[data-en],html[lang="en"] p[data-en],html[lang="en"] h1[data-en],html[lang="en"] h2[data-en]{display:block}
    html[lang="ar"] div[data-ar],html[lang="ar"] p[data-ar],html[lang="ar"] h1[data-ar],html[lang="ar"] h2[data-ar]{display:block}

    @media(max-width:900px){.split,.specs{grid-template-columns:1fr}.menu{display:none}}
  </style>
</head>
<body>
  <div class="top-rule"></div>
  <header class="bar">
    <div class="bar-in">
      <div class="brand">
        <svg viewBox="0 0 40 40" aria-hidden="true">
          <defs>
            <linearGradient id="vsun" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stop-color="#FFD166"/>
              <stop offset="100%" stop-color="#E11D74"/>
            </linearGradient>
          </defs>
          <rect width="40" height="40" rx="9" fill="#14132B" stroke="#2D2654"/>
          <circle cx="20" cy="19" r="11.5" fill="url(#vsun)"/>
          <rect x="6" y="22.5" width="28" height="1.5" fill="#14132B"/>
          <rect x="6" y="25.5" width="28" height="1.8" fill="#14132B"/>
          <rect x="6" y="28.4" width="28" height="2.2" fill="#14132B"/>
          <path fill="#070914" d="M17 35C17.5 28 19 22 21 16.5L23 17C21.3 22.8 20.2 28.8 20 35ZM21.8 16.8C17 13.2 11.5 14 8.5 17C12.5 16 17 16.3 21 18ZM22 16.4C18.5 10.6 13.5 9.5 10 11C14 11.3 18 13 21.4 17ZM22.4 16.4C23 10.3 27.5 8.5 31.6 10.2C27.8 10.8 24.5 12.8 22.6 17ZM22.6 17C27 13.3 32.5 14 35 17.2C31 16 26.8 16.3 22.5 18Z"/>
          <rect x="3" y="34" width="34" height="1.8" fill="#00D4FF"/>
        </svg>
        <span class="brand-title">FRD ENGINE</span>
        <span class="brand-sub">VICE</span>
      </div>
      <nav class="menu">
        <a href="#screens"><span data-ar>واجهة التطبيق</span><span data-en>Screenshots</span></a>
        <a href="#specs"><span data-ar>المواصفات والحماية</span><span data-en>Specifications</span></a>
        <a href="${repoUrl}" target="_blank" rel="noopener">GitHub</a>
        <a href="/v1/manifest.json" target="_blank" rel="noopener">Manifest</a>
      </nav>
      <button class="lang-btn" type="button" id="langBtn">${defaultEn ? "العربية" : "English"}</button>
    </div>
  </header>

  <main class="container">
    <section class="split">
      <div>
        <div class="ver-line">
          <span class="ver-dot"></span>
          <span>Release v${version} &middot; VODKA 0.9.0 Core &middot; Windows x64</span>
        </div>
        <h1 data-ar>FRD Engine — إصدار فاي ستي</h1>
        <h1 data-en>FRD Engine — Vice Edition</h1>
        <p class="desc" data-ar>
          تطبيق سطح مكتب أصلي لنظام ويندوز 64-بت لإدارة وتشغيل نواة التوافق VODKA 0.9.0، مزوّد بواجهة ثنائية اللغة (عربي / إنجليزي)، بروفايلات أداء جاهزة لـ DLSS 4 و Frame Generation، ونظام تحديث رسمي مغلق وموقّع رقمياً بـ RSA-3072.
        </p>
        <p class="desc" data-en>
          Native 64-bit Windows frontend for the VODKA 0.9.0 runtime. Features instant Arabic/English UI switching, pre-tuned DLSS 4 &amp; Frame Generation profiles, SHA-256 runtime verification, and a locked RSA-3072 signed update channel.
        </p>

        <div class="actions">
          <a class="btn-dl" href="${downloadUrl}">
            <span>&#8595;</span>
            <span data-ar>تحميل FRD.exe (v${version})</span>
            <span data-en>Download FRD.exe (v${version})</span>
          </a>
          <a class="btn-alt" href="${repoUrl}" target="_blank" rel="noopener">GitHub</a>
          <a class="btn-alt" href="/v1/manifest.json" target="_blank" rel="noopener">manifest.json</a>
        </div>

        <div class="build-box">
          <div class="build-row"><span>Version</span><span>${version} (VODKA 0.9.0)</span></div>
          <div class="build-row"><span>Published</span><span>${publishedDate}</span></div>
          <div class="build-row"><span>Binary Size</span><span>${fileSize}</span></div>
          <div class="build-row"><span>Signing Key</span><span>RSA-3072 (${keyId})</span></div>
          ${sha256 ? `<div class="sha-line">
            <span id="shaVal">SHA256: ${sha256}</span>
            <button class="copy-link" type="button" id="copyBtn">Copy</button>
          </div>` : ""}
        </div>
      </div>

      <div class="stage">
        <svg class="vice-svg" viewBox="0 0 600 120" preserveAspectRatio="none" aria-hidden="true">
          <path fill="#070A14" d="M0,95 L45,95 L45,68 L72,68 L72,95 L98,95 L98,52 L130,52 L130,95 L440,95 L440,60 L472,60 L472,42 L502,42 L502,95 L535,95 L535,70 L565,70 L565,95 L600,95 L600,120 L0,120 Z"/>
          <line x1="0" y1="95" x2="600" y2="95" stroke="#00D4FF" stroke-width="1.5" opacity="0.7"/>
        </svg>
        <img src="${rawBase}/home.png" alt="FRD Engine Desktop Interface" />
      </div>
    </section>

    <section class="sec" id="screens">
      <div class="sec-bar">
        <h2 data-ar>معاينة الواجهة (عربي / إنجليزي)</h2>
        <h2 data-en>Interface Preview (Arabic &amp; English)</h2>
        <div class="tabs">
          <button class="tab active" type="button" data-tab="home"><span data-ar>الرئيسية (عربي)</span><span data-en>Home (Arabic)</span></button>
          <button class="tab" type="button" data-tab="home-en"><span data-ar>الرئيسية (English)</span><span data-en>Home (English)</span></button>
          <button class="tab" type="button" data-tab="graphics"><span data-ar>الرسوميات والأداء</span><span data-en>Graphics &amp; DLSS 4</span></button>
          <button class="tab" type="button" data-tab="updates"><span data-ar>التحديثات المقفلة</span><span data-en>Locked Updater</span></button>
        </div>
      </div>
      <div class="viewer">
        <img id="img-home" src="${rawBase}/home.png" alt="FRD Home Arabic" />
        <img id="img-home-en" class="hidden" src="${rawBase}/home-en.png" alt="FRD Home English" loading="lazy" />
        <img id="img-graphics" class="hidden" src="${rawBase}/graphics.png" alt="FRD Graphics" loading="lazy" />
        <img id="img-updates" class="hidden" src="${rawBase}/updates.png" alt="FRD Locked Updates" loading="lazy" />
        <p class="caption" data-ar>تبديل فوري بين العربية والإنجليزية من الشريط العلوي، مع واجهة تحديثات مغلقة ضد تغيير الروابط أو العبث.</p>
        <p class="caption" data-en>Instant Arabic/English toggle in the title bar, with a hard-pinned update channel and locked configuration inputs.</p>
      </div>
    </section>

    <section class="sec" id="specs">
      <div class="sec-bar">
        <h2 data-ar>المواصفات التقنية وبنية الحماية</h2>
        <h2 data-en>Technical &amp; Security Architecture</h2>
      </div>
      <div class="specs">
        <div class="spec-box">
          <div class="spec-head"><span data-ar>المحرك والرسوميات</span><span data-en>Runtime &amp; Graphics</span></div>
          <table>
            <tr><td class="k">Core Runtime</td><td class="v">VODKA 0.9.0 (64-bit Xbox Series layer)</td></tr>
            <tr><td class="k">Direct3D</td><td class="v">Agility SDK 1.620.2 (SM 6.6 + Enhanced Barriers)</td></tr>
            <tr><td class="k">Upscaling &amp; FG</td><td class="v">DLSS 310.9.16 (Preset K) + Streamline 2.14.16 (2x–4x)</td></tr>
            <tr><td class="k">Frame Pacing</td><td class="v">Smooth Frame Pacer + High-Res Waitable Timer</td></tr>
            <tr><td class="k">Localization</td><td class="v">Bilingual Native WPF (Arabic RTL + English LTR)</td></tr>
          </table>
        </div>
        <div class="spec-box">
          <div class="spec-head"><span data-ar>أمن التحديثات وسلامة الملفات</span><span data-en>Update Integrity &amp; Lockdown</span></div>
          <table>
            <tr><td class="k">Digital Signature</td><td class="v">RSA-3072 / SHA-256 canonical manifest verification</td></tr>
            <tr><td class="k">Endpoint Lock</td><td class="v">Hard-compiled HTTPS URL (non-editable in UI &amp; config)</td></tr>
            <tr><td class="k">File Integrity</td><td class="v">Pre-install &amp; post-copy SHA-256 + byte-size check</td></tr>
            <tr><td class="k">Fault Recovery</td><td class="v">Timestamped Engine\backups snapshot + auto-rollback</td></tr>
            <tr><td class="k">Input Protection</td><td class="v">Read-only paths &amp; structured presets (no raw text edits)</td></tr>
          </table>
        </div>
      </div>
    </section>

    <footer>
      <span>Copyright &copy; 2026 ${owner} &middot; GPL-3.0-or-later</span>
      <div>
        <a href="${repoUrl}" target="_blank" rel="noopener">GitHub</a>
        <a href="/health">/health</a>
        <a href="/v1/manifest.json">/v1/manifest.json</a>
      </div>
    </footer>
  </main>

  <script>
    (function(){
      var html=document.documentElement;
      var langBtn=document.getElementById("langBtn");
      if(langBtn){
        langBtn.addEventListener("click",function(){
          var toEn=html.getAttribute("lang")!=="en";
          html.setAttribute("lang",toEn?"en":"ar");
          html.setAttribute("dir",toEn?"ltr":"rtl");
          langBtn.textContent=toEn?"العربية":"English";
        });
      }
      var tabs=document.querySelectorAll(".tab");
      var keys=["home","home-en","graphics","updates"];
      for(var i=0;i<tabs.length;i++){
        tabs[i].addEventListener("click",function(){
          var t=this.getAttribute("data-tab");
          for(var j=0;j<tabs.length;j++) tabs[j].classList.remove("active");
          this.classList.add("active");
          for(var k=0;k<keys.length;k++){
            var el=document.getElementById("img-"+keys[k]);
            if(el) el.classList.toggle("hidden",keys[k]!==t);
          }
        });
      }
      var copyBtn=document.getElementById("copyBtn");
      if(copyBtn){
        copyBtn.addEventListener("click",function(){
          var raw=(document.getElementById("shaVal").textContent||"").replace("SHA256: ","").trim();
          if(navigator.clipboard){
            navigator.clipboard.writeText(raw).then(function(){
              copyBtn.textContent="Copied";
              setTimeout(function(){copyBtn.textContent="Copy"},1600);
            });
          }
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
  const upstream = await fetch(upstreamUrl, { headers: { "User-Agent": "FRD-Update-Server/1.5" }, redirect: "follow" });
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
        return await handleLandingPage(request, env, url.origin);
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
