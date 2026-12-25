# FRD Cloudflare Update Server

سيرفر تحديثات محمي وموقع رقمياً لتطبيق **FRD Engine** مبني على **Cloudflare Workers + R2**.
Copyright © 2026 **Forde_Reter** ([vdovvt4-arch](https://github.com/vdovvt4-arch))

## الحماية المدمجة

- **HTTPS إلزامي** (`HSTS` + رفض الطلبات غير المشفرة).
- **توقيع رقمي `RSA-SHA256`**: يتحقق `FRD.exe` من توقيع `manifest.json` قبل تنزيل أي ملف.
- **تحقق `SHA-256` وحجم الملف** عند الرفع (`X-FRD-SHA256`) وعند التنزيل داخل التطبيق.
- **حماية نقاط الإدارة (`/v1/admin/*`)** عبر `ADMIN_TOKEN` باستخدام `SHA-256 + crypto.subtle.timingSafeEqual` لمنع هجمات التوقيت.
- **منع اختراق المسارات (Path Traversal)** عبر قائمة تحقق صارمة لأسماء الملفات وأهداف التحديث (`FRD.exe`, `Engine/FRD-Core.exe`).
- **توصية إضافية في Cloudflare Dashboard:** فعّل قاعدة **Rate Limiting** في `Security -> WAF -> Rate limiting rules` (مثلاً: حد 60 طلباً/دقيقة لكل IP على `/v1/*`).

## خطوات النشر (Deploy)

```powershell
cd update-server
npm install
npx wrangler r2 bucket create frd-updates
npm run types
npm run typecheck
```

أضف مفتاح الإدارة السري (اختر كلمة/مفتاح عشوائي طويل لا تقل عن 32 حرفاً، ولا تحفظه في GitHub!):

```powershell
npx wrangler secret put ADMIN_TOKEN
```

ثم انشر الـ Worker:

```powershell
npm run deploy
```

## نشر تحديث جديد

من جذر مشروع `FRD`:

```powershell
# 1. ابنِ FRD.exe
.\scripts\build-frd.ps1

# 2. وقّع الإصدار وأنتج manifest.json (يستخدم مفتاحك الخاص من %USERPROFILE%\.frd-secrets\)
.\scripts\sign-release.ps1 `
  -Version "1.3.1" `
  -ServerUrl "https://frd-update-server.<your-subdomain>.workers.dev" `
  -Notes "وصف التحديث" `
  -Upload
```

*(تأكد من تعيين متغير البيئة `$env:FRD_ADMIN_TOKEN` مؤقتاً في جلستك عند استخدام `-Upload`.)*
