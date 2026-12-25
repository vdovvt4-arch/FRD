# FRD Cloudflare Update Server

سيرفر تحديثات محمي وموقع رقمياً لتطبيق **FRD Engine** مبني على **Cloudflare Workers + KV + GitHub Releases** (مجاني بالكامل بدون الحاجة لتفعيل بطاقة R2).
Copyright © 2026 **Forde_Reter** ([vdovvt32-hub](https://github.com/vdovvt32-hub))

## الحماية المدمجة

- **HTTPS إلزامي** (`HSTS` + رفض الطلبات غير المشفرة).
- **توقيع رقمي `RSA-3072 (SHA-256)`**: يتحقق `FRD.exe` من توقيع `manifest.json` قبل تنزيل أي ملف.
- **تحقق `SHA-256` وحجم الملف** داخل `FRD.exe` قبل الاستبدال وبعده، مع نسخة احتياطية ورجوع تلقائي (`Rollback`).
- **حماية نقطة الإدارة (`PUT /v1/admin/manifest`)** عبر `ADMIN_TOKEN` بمقارنة ثابتة الزمن (`SHA-256 + crypto.subtle.timingSafeEqual`).
- **منع SSRF واختراق المسارات** عبر قائمة تحقق صارمة للمستودع والوسم (`vX.Y.Z`) وأسماء الملفات المسموحة (`FRD.exe`, `FRD-Core.exe`, `SHA256SUMS.txt`).
- **توصية إضافية في Cloudflare Dashboard:** فعّل قاعدة **Rate Limiting** في `Security -> WAF -> Rate limiting rules` على `/v1/*`.

## نشر تحديث جديد

```powershell
# 1. ابنِ FRD.exe
.\scripts\build-frd.ps1

# 2. ارفع الإصدار كـ GitHub Release (مثلاً v1.3.2) عبر gh أو git tag

# 3. وقّع الإصدار وانشر manifest.json إلى Cloudflare KV
$env:FRD_ADMIN_TOKEN = (Get-Content "$env:USERPROFILE\.frd-secrets\frd-admin-token.txt" -Raw).Trim()
.\scripts\sign-release.ps1 `
  -Version "1.3.2" `
  -ServerUrl "https://frd-update-server.<subdomain>.workers.dev" `
  -Notes "وصف التحديث" `
  -PublishManifest
```
