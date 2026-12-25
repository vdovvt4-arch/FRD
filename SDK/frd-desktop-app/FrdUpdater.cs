/*
 * FRD Engine — Locked & Signed Cloudflare Auto-Updater
 * Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt32-hub)
 *
 * Security model:
 *   - Immutable hard-pinned official HTTPS update endpoint (cannot be edited, cleared, or overridden).
 *   - HTTPS / TLS 1.2+ required for manifest and binary downloads.
 *   - RSA-3072 (SHA-256) digital signature verification over canonical manifest payload.
 *   - Public key only embedded in binary; private key remains offline/outside repository.
 *   - Mandatory exact file size and SHA-256 verification before and after replacement.
 *   - Multi-process safe self-replacement with timestamped backup and automatic rollback.
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace FrdApp
{
    public class UpdateFileInfo
    {
        public string name { get; set; }
        public string target { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
        public string url { get; set; }
    }

    public class UpdateManifest
    {
        public int schemaVersion { get; set; }
        public string version { get; set; }
        public string minVersion { get; set; }
        public string publishedAt { get; set; }
        public string notes { get; set; }
        public string keyId { get; set; }
        public string signature { get; set; }
        public List<UpdateFileInfo> files { get; set; }
    }

    public class UpdateCheckResult
    {
        public bool Ok;
        public bool UpdateAvailable;
        public bool SignatureValid;
        public string Error;
        public string ErrorEn;
        public UpdateManifest Manifest;
    }

    public static class FrdUpdater
    {
        // Immutable official Cloudflare Workers endpoint — never editable by user or config file.
        private const string OfficialServerUrl = "https://frd-update-server.orde-eter-ot.workers.dev";

        // Embedded RSA-3072 PUBLIC KEY ONLY (private key is stored outside the repo)
        private const string TrustedKeyId = "frd-rsa-2026-01";
        private const string TrustedModulusB64 =
            "zuYm8qFBPZyxk68GtQGnrUoBpMEDVf3wSVZa76kQQSXtqYaZGUaOzGC7qoaYc2VsEiGXjq+OqTMI3IZR81ctgwBy5c+nAjLhkHQjtcRJLyVsCPI4TAhPH9f401XYeCnalyNrVlRsdJwqWsM+clbrT4TwEtYCyWxoiyOBkDTLqgrw28Cc2/UJh5GwxJCwM80YO5zV9DiQdByJEfAuGzYhPtWGDeMff0l7xBkbdOeyaJHvhQFv9TW5uslsD4zLnor4qcBL+ZUsazbeXdK7EW69RN80goAzq8BqmPreaLwEPQ9Ao+2FzcTzJPZyQ9gPK3AbaOEmTW2dAZYDjFSsUY48mGMNsOghyc5QhA4wPC8RAlPmLakYD5L+nsf5hxsMO23Hca2800abvIhNFkd8zRGRt8gj1OQkjrhJz7sebStkicaRd2zSp9+t3ink6GxyqibVw9NRMK1kv4mTsNs0rh+9+PaMv9AUNW13BVia35f9E3ilrkvN6yO4Ui8Hrlmzk/J1";
        private const string TrustedExponentB64 = "AQAB";

        private static readonly Regex SafeNameRe = new Regex("^[A-Za-z0-9._-]{1,100}$", RegexOptions.Compiled);
        private static readonly Regex Sha256Re = new Regex("^[0-9A-Fa-f]{64}$", RegexOptions.Compiled);

        public static string ResolveServerUrl(FrdConfig cfg)
        {
            return OfficialServerUrl;
        }

        private static bool IsHttpsUrl(string raw)
        {
            Uri uri;
            return Uri.TryCreate(raw, UriKind.Absolute, out uri)
                && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAllowedTarget(string target)
        {
            return string.Equals(target, "FRD.exe", StringComparison.Ordinal)
                || string.Equals(target, "Engine/FRD-Core.exe", StringComparison.Ordinal);
        }

        private static string BuildCanonicalPayload(UpdateManifest m)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("FRD-UPDATE-V1\n");
            sb.Append((m.version ?? "") + "\n");
            sb.Append((m.publishedAt ?? "") + "\n");
            sb.Append((m.minVersion ?? "") + "\n");
            if (m.files != null)
            {
                for (int i = 0; i < m.files.Count; i++)
                {
                    UpdateFileInfo f = m.files[i];
                    sb.Append(string.Format("{0}|{1}|{2}|{3}|{4}\n",
                        f.name ?? "",
                        f.target ?? "",
                        (f.sha256 ?? "").ToUpperInvariant(),
                        f.size,
                        f.url ?? ""));
                }
            }
            return sb.ToString();
        }

        public static bool VerifyManifestSignature(UpdateManifest m)
        {
            if (m == null || m.schemaVersion != 1) return false;
            if (!string.Equals(m.keyId, TrustedKeyId, StringComparison.Ordinal)) return false;
            if (string.IsNullOrWhiteSpace(m.signature)) return false;
            if (m.files == null || m.files.Count == 0 || m.files.Count > 10) return false;

            for (int i = 0; i < m.files.Count; i++)
            {
                UpdateFileInfo f = m.files[i];
                if (f == null) return false;
                if (string.IsNullOrEmpty(f.name) || !SafeNameRe.IsMatch(f.name) || f.name.Contains("..")) return false;
                if (!IsAllowedTarget(f.target)) return false;
                if (string.IsNullOrEmpty(f.sha256) || !Sha256Re.IsMatch(f.sha256)) return false;
                if (f.size <= 0) return false;
                if (!IsHttpsUrl(f.url)) return false;
            }

            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(BuildCanonicalPayload(m));
                byte[] sig = Convert.FromBase64String(m.signature.Trim());
                RSAParameters rp = new RSAParameters();
                rp.Modulus = Convert.FromBase64String(TrustedModulusB64);
                rp.Exponent = Convert.FromBase64String(TrustedExponentB64);
                using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.ImportParameters(rp);
                    return rsa.VerifyData(payload, CryptoConfig.MapNameToOID("SHA256"), sig);
                }
            }
            catch
            {
                return false;
            }
        }

        private static Version ParseSemver(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string clean = raw.Trim().TrimStart('v', 'V');
            int dash = clean.IndexOf('-');
            if (dash > 0) clean = clean.Substring(0, dash);
            Version v;
            return Version.TryParse(clean, out v) ? v : null;
        }

        public static UpdateCheckResult CheckForUpdates(string ignoredUrl, string currentVersion)
        {
            UpdateCheckResult res = new UpdateCheckResult();
            string baseUrl = OfficialServerUrl;

            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                string manifestUrl = baseUrl + "/v1/manifest.json";
                string json;
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers[HttpRequestHeader.UserAgent] = "FRD-Engine/" + currentVersion;
                    json = wc.DownloadString(manifestUrl);
                }

                JavaScriptSerializer ser = new JavaScriptSerializer();
                UpdateManifest manifest = ser.Deserialize<UpdateManifest>(json);
                if (manifest == null)
                {
                    res.Error = "تعذّر قراءة بيان التحديث من السيرفر الرسمي.";
                    res.ErrorEn = "Could not parse update manifest from official server.";
                    return res;
                }

                if (!VerifyManifestSignature(manifest))
                {
                    res.SignatureValid = false;
                    res.Error = "تحذير أمني: فشل التحقق من التوقيع الرقمي (RSA-3072) — تم رفض التحديث!";
                    res.ErrorEn = "Security alert: RSA-3072 digital signature verification failed — update rejected!";
                    return res;
                }

                res.Ok = true;
                res.SignatureValid = true;
                res.Manifest = manifest;

                Version latest = ParseSemver(manifest.version);
                Version current = ParseSemver(currentVersion);
                res.UpdateAvailable = (latest != null && current != null && latest > current);
                return res;
            }
            catch (Exception ex)
            {
                res.Error = "تعذّر الاتصال بسيرفر التحديثات: " + ex.Message;
                res.ErrorEn = "Unable to reach update server: " + ex.Message;
                return res;
            }
        }

        public static void DownloadAndStageUpdate(UpdateManifest manifest, Action<string> log, out bool restartRequired)
        {
            restartRequired = false;
            if (!VerifyManifestSignature(manifest))
                throw new InvalidOperationException("Signature verification failed (RSA-3072).");

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            string stageDir = Path.Combine(Path.GetTempPath(), "frd-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stageDir);

            string backupDir = Path.Combine(FrdPaths.EngineRoot, "backups",
                "update-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-pre-" + manifest.version);
            Directory.CreateDirectory(backupDir);

            List<KeyValuePair<string, KeyValuePair<string, string>>> deferredSwaps =
                new List<KeyValuePair<string, KeyValuePair<string, string>>>();

            for (int i = 0; i < manifest.files.Count; i++)
            {
                UpdateFileInfo f = manifest.files[i];
                if (!IsHttpsUrl(f.url))
                    throw new InvalidOperationException("Insecure download URL rejected.");

                log("[↓] Downloading verified update: " + f.name + " ...");
                string tmpFile = Path.Combine(stageDir, f.name);
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "FRD-Updater/1.5";
                    wc.DownloadFile(f.url, tmpFile);
                }

                FileInfo fi = new FileInfo(tmpFile);
                if (fi.Length != f.size)
                    throw new InvalidOperationException("File size mismatch: " + f.name);

                string actualSha = FrdRuntimes.ComputeSha256(tmpFile);
                if (!string.Equals(actualSha, f.sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SHA-256 mismatch: " + f.name);

                log("[✔] Verified SHA-256 & size: " + f.name);

                string destPath = f.target == "FRD.exe"
                    ? Path.Combine(FrdPaths.AppRoot, "FRD.exe")
                    : Path.Combine(FrdPaths.EngineRoot, "FRD-Core.exe");

                string backupPath = Path.Combine(backupDir, Path.GetFileName(destPath));
                if (File.Exists(destPath))
                    File.Copy(destPath, backupPath, true);

                if (string.Equals(f.target, "FRD.exe", StringComparison.Ordinal))
                {
                    deferredSwaps.Add(new KeyValuePair<string, KeyValuePair<string, string>>(
                        destPath, new KeyValuePair<string, string>(tmpFile, f.sha256.ToUpperInvariant())));
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                    try
                    {
                        File.Copy(tmpFile, destPath, true);
                        string postSha = FrdRuntimes.ComputeSha256(destPath);
                        if (!string.Equals(postSha, f.sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Post-copy SHA-256 verification failed.");
                        log("[✔] Updated " + f.target + " successfully.");
                    }
                    catch
                    {
                        if (File.Exists(backupPath)) File.Copy(backupPath, destPath, true);
                        throw;
                    }
                }
            }

            if (deferredSwaps.Count > 0)
            {
                KeyValuePair<string, KeyValuePair<string, string>> item = deferredSwaps[0];
                string exeDst = item.Key;
                string exeNew = item.Value.Key;
                string expectedSha = item.Value.Value;
                string exeBackup = Path.Combine(backupDir, "FRD.exe");
                int pid = Process.GetCurrentProcess().Id;

                string psScriptPath = Path.Combine(stageDir, "apply-update.ps1");
                StringBuilder ps = new StringBuilder();
                ps.AppendLine("$ErrorActionPreference = 'Stop'");
                ps.AppendLine("try { Wait-Process -Id " + pid + " -Timeout 30 -ErrorAction SilentlyContinue } catch {}");
                ps.AppendLine("$dst = '" + exeDst.Replace("'", "''") + "'");
                ps.AppendLine("Get-Process -Name 'FRD' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $dst } | Stop-Process -Force -ErrorAction SilentlyContinue");
                ps.AppendLine("Start-Sleep -Milliseconds 700");
                ps.AppendLine("$new = '" + exeNew.Replace("'", "''") + "'");
                ps.AppendLine("$bak = '" + exeBackup.Replace("'", "''") + "'");
                ps.AppendLine("$exp = '" + expectedSha + "'");
                ps.AppendLine("try {");
                ps.AppendLine("  Copy-Item -LiteralPath $new -Destination $dst -Force");
                ps.AppendLine("  $got = (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash.ToUpperInvariant()");
                ps.AppendLine("  if ($got -ne $exp) { throw 'Post-copy SHA-256 mismatch' }");
                ps.AppendLine("} catch {");
                ps.AppendLine("  if (Test-Path -LiteralPath $bak) { Copy-Item -LiteralPath $bak -Destination $dst -Force }");
                ps.AppendLine("}");
                ps.AppendLine("Start-Process -FilePath $dst");
                ps.AppendLine("Remove-Item -LiteralPath '" + stageDir.Replace("'", "''") + "' -Recurse -Force -ErrorAction SilentlyContinue");

                File.WriteAllText(psScriptPath, ps.ToString(), new UTF8Encoding(false));

                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + psScriptPath + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
                restartRequired = true;
                log("[↻] Update staged safely with rollback protection. Restarting FRD...");
            }
        }
    }
}
