/**
 * FRD Engine — Secured Signed Update Server (Cloudflare Workers + KV)
 * Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt4-arch)
 *
 * Endpoints:
 *   GET  /health                          -> Service status & ownership info
 *   GET  /v1/manifest.json                -> Latest RSA-3072 signed manifest (alias: /latest.json)
 *   GET  /v1/download/:tag/:filename      -> Secure streaming proxy to GitHub Releases asset
 *   PUT  /v1/admin/manifest               -> Publish signed manifest JSON (Bearer ADMIN_TOKEN)
 *
 * Security guarantees:
 *   - HTTPS-only enforcement + HSTS & strict security headers
 *   - Constant-time admin token verification (SHA-256 + crypto.subtle.timingSafeEqual)
 *   - Strict tag/filename allowlists (prevents path traversal & SSRF)
 *   - Direct body streaming (bounded memory usage)
 *   - Structured JSON logging with zero secret leakage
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
  if (!expected || expected.length < 24) {
    return false;
  }
  const auth = request.headers.get("Authorization") ?? "";
  if (!auth.startsWith("Bearer ")) {
    return false;
  }
  const provided = auth.slice(7).trim();
  if (!provided) {
    return false;
  }
  // Hash both to fixed 32-byte digests before timingSafeEqual to avoid length leaks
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
  if (!obj || typeof obj !== "object") {
    return { ok: false, error: "Manifest must be a JSON object." };
  }
  const m = obj as Partial<SignedManifest>;
  if (m.schemaVersion !== 1) return { ok: false, error: "Unsupported schemaVersion (expected 1)." };
  if (typeof m.version !== "string" || !SEMVER_RE.test(m.version)) {
    return { ok: false, error: "Invalid semantic version." };
  }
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

async function handleGetManifest(request: Request, env: WorkerEnv): Promise<Response> {
  const raw = await env.UPDATES_KV.get(MANIFEST_KEY, "text");
  if (!raw) {
    return jsonResponse({ error: "No update manifest published yet." }, 404, {
      "Cache-Control": "no-store",
    });
  }

  const digestBuf = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(raw));
  const etag = '"' + Array.from(new Uint8Array(digestBuf)).slice(0, 16).map((b) => b.toString(16).padStart(2, "0")).join("") + '"';

  if (request.headers.get("If-None-Match") === etag) {
    return new Response(null, {
      status: 304,
      headers: withSecurityHeaders({
        ETag: etag,
        "Cache-Control": "public, max-age=60, s-maxage=60",
      }),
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
  if (!check.ok) {
    return jsonResponse({ error: check.error }, 400);
  }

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
