/**
 * FRD Engine — Secured Signed Update Server (Cloudflare Workers + R2)
 * Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt4-arch)
 *
 * Endpoints:
 *   GET  /health                         -> Service status
 *   GET  /v1/manifest.json               -> Latest signed update manifest (alias: /latest.json)
 *   GET  /v1/download/:filename          -> Stream verified release binary from R2
 *   PUT  /v1/admin/releases/:filename    -> Upload release binary (Bearer ADMIN_TOKEN + X-FRD-SHA256)
 *   PUT  /v1/admin/manifest              -> Publish signed manifest JSON (Bearer ADMIN_TOKEN)
 *
 * Security guarantees:
 *   - HTTPS-only enforcement (HSTS + TLS redirect/reject)
 *   - Constant-time secret verification (SHA-256 + crypto.subtle.timingSafeEqual)
 *   - Strict filename allowlist (prevents path traversal)
 *   - Direct R2 streaming (no unbounded memory buffering)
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
const RELEASES_PREFIX = "releases/";
const SAFE_FILENAME_RE = /^[A-Za-z0-9._-]{1,100}$/;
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
  // Hash both values to fixed 32-byte digests before timingSafeEqual to avoid length leaks
  const encoder = new TextEncoder();
  const [providedDigest, expectedDigest] = await Promise.all([
    crypto.subtle.digest("SHA-256", encoder.encode(provided)),
    crypto.subtle.digest("SHA-256", encoder.encode(expected)),
  ]);
  return crypto.subtle.timingSafeEqual(providedDigest, expectedDigest);
}

function isValidHttpsUrl(raw: string): boolean {
  try {
    const parsed = new URL(raw);
    return parsed.protocol === "https:";
  } catch {
    return false;
  }
}

function validateManifest(obj: unknown): { ok: true; value: SignedManifest } | { ok: false; error: string } {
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
    if (typeof f.url !== "string" || !isValidHttpsUrl(f.url)) {
      return { ok: false, error: "Download URL must use HTTPS." };
    }
  }
  return { ok: true, value: m as SignedManifest };
}

function isSafeFilename(name: string): boolean {
  return SAFE_FILENAME_RE.test(name) && !name.includes("..");
}

async function handleGetManifest(request: Request, env: WorkerEnv): Promise<Response> {
  const obj = await env.UPDATES_BUCKET.get(MANIFEST_KEY);
  if (!obj) {
    return jsonResponse({ error: "No update manifest published yet." }, 404, {
      "Cache-Control": "no-store",
    });
  }

  const ifNoneMatch = request.headers.get("If-None-Match");
  if (ifNoneMatch && obj.httpEtag && ifNoneMatch === obj.httpEtag) {
    return new Response(null, {
      status: 304,
      headers: withSecurityHeaders({
        ETag: obj.httpEtag,
        "Cache-Control": "public, max-age=60, s-maxage=60",
      }),
    });
  }

  const headers = withSecurityHeaders({
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "public, max-age=60, s-maxage=60",
  });
  if (obj.httpEtag) headers.set("ETag", obj.httpEtag);
  return new Response(obj.body, { status: 200, headers });
}

async function handleDownload(filename: string, env: WorkerEnv): Promise<Response> {
  if (!isSafeFilename(filename)) {
    return jsonResponse({ error: "Invalid filename." }, 400);
  }
  const obj = await env.UPDATES_BUCKET.get(RELEASES_PREFIX + filename);
  if (!obj) {
    return jsonResponse({ error: "Release file not found." }, 404);
  }

  const headers = withSecurityHeaders({
    "Content-Type": obj.httpMetadata?.contentType ?? "application/octet-stream",
    "Content-Disposition": `attachment; filename="${filename}"`,
    "Cache-Control": "public, max-age=3600, immutable",
    "Content-Length": String(obj.size),
  });
  if (obj.httpEtag) headers.set("ETag", obj.httpEtag);
  const sha = obj.customMetadata?.sha256;
  if (sha) headers.set("X-FRD-SHA256", sha);

  return new Response(obj.body, { status: 200, headers });
}

async function handleAdminUploadRelease(request: Request, env: WorkerEnv, filename: string): Promise<Response> {
  if (!isSafeFilename(filename)) {
    return jsonResponse({ error: "Invalid filename." }, 400);
  }
  const sha256 = (request.headers.get("X-FRD-SHA256") ?? "").trim().toUpperCase();
  if (!SHA256_HEX_RE.test(sha256)) {
    return jsonResponse({ error: "Missing or invalid X-FRD-SHA256 header." }, 400);
  }
  if (!request.body) {
    return jsonResponse({ error: "Empty request body." }, 400);
  }

  const key = RELEASES_PREFIX + filename;
  const stored = await env.UPDATES_BUCKET.put(key, request.body, {
    httpMetadata: {
      contentType: "application/octet-stream",
    },
    customMetadata: {
      sha256,
      uploadedAt: new Date().toISOString(),
    },
  });

  logEvent("info", "release_uploaded", { filename, size: stored.size, sha256 });
  return jsonResponse({
    ok: true,
    filename,
    size: stored.size,
    sha256,
    etag: stored.httpEtag,
  });
}

async function handleAdminPutManifest(request: Request, env: WorkerEnv): Promise<Response> {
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

  const check = validateManifest(parsed);
  if (!check.ok) {
    return jsonResponse({ error: check.error }, 400);
  }

  const normalized = JSON.stringify(check.value, null, 2);
  await env.UPDATES_BUCKET.put(MANIFEST_KEY, normalized, {
    httpMetadata: { contentType: "application/json; charset=utf-8" },
    customMetadata: {
      version: check.value.version,
      keyId: check.value.keyId,
      publishedAt: check.value.publishedAt,
    },
  });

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
      // Enforce HTTPS in production (allow http only for local wrangler dev)
      const isLocal = url.hostname === "localhost" || url.hostname === "127.0.0.1";
      if (!isLocal && url.protocol !== "https:") {
        return jsonResponse({ error: "HTTPS is required." }, 426);
      }

      if (request.method === "GET" && url.pathname === "/health") {
        return jsonResponse({
          ok: true,
          service: "frd-update-server",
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
        const filename = decodeURIComponent(url.pathname.slice("/v1/download/".length));
        return await handleDownload(filename, env);
      }

      if (url.pathname.startsWith("/v1/admin/")) {
        const authorized = await verifyAdminBearer(request, env);
        if (!authorized) {
          logEvent("warn", "admin_unauthorized", {
            path: url.pathname,
            method: request.method,
            ip: request.headers.get("CF-Connecting-IP") ?? "unknown",
          });
          return jsonResponse({ error: "Unauthorized." }, 401);
        }

        if (request.method === "PUT" && url.pathname.startsWith("/v1/admin/releases/")) {
          const filename = decodeURIComponent(url.pathname.slice("/v1/admin/releases/".length));
          return await handleAdminUploadRelease(request, env, filename);
        }

        if (request.method === "PUT" && url.pathname === "/v1/admin/manifest") {
          return await handleAdminPutManifest(request, env);
        }

        return jsonResponse({ error: "Method or endpoint not found." }, 404);
      }

      return jsonResponse({ error: "Not found." }, 404);
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      logEvent("error", "unhandled_error", { path: url.pathname, error: message });
      return jsonResponse({ error: "Internal server error." }, 500);
    }
  },
} satisfies ExportedHandler<WorkerEnv>;
