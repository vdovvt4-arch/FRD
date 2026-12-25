# FRD Engine

> **Copyright © 2026 Forde_Reter ([vdovvt4-arch](https://github.com/vdovvt4-arch))**
> — واجهة التحكم وإدارة الأداء والتحديثات المحمية لمحرك **FRD**.
>
> المحرك الأساسي داخل `SDK/` مبني على مشروع **VODKA** (المشتق من `larp`) المرخّص تحت **GPL-3.0-or-later**.
> راجع ملفَي [`LICENSE`](LICENSE) و[`NOTICE`](NOTICE) للتفاصيل الكاملة عن حقوق الملكية والتراخيص.

---

## المزايا الرئيسية

- **واجهة عربية أصلية (`FRD.exe`)** مبنية بـ C# / WPF بدون أي متطلبات إضافية (تُبنى مباشرةً عبر .NET Framework `csc.exe`).
- **بروفايلات أداء جاهزة** (`Smooth 120 FPS`, `Silent Cool 120 FPS`, `Peak 160Hz`) داخل `Profiles/`.
- **التحكم الكامل بـ DLSS 4 / Frame Generation / Reflex 2** وتبديل دقة `DLDSR` تلقائياً.
- **فحص وتوثيق مكتبات التشغيل** (`D3D12 Agility SDK`, `DLSS`, `Streamline`, `Reflex 2`) عبر بصمة `SHA-256` من مصادرها الرسمية.
- **استوديو الهندسة العكسية (`RE Studio`)** لفحص ملفات PE64، إنتروبيا الأقسام، دوال `.pdata`، وحاويات المظللات.
- **نظام تحديثات محمي عبر Cloudflare Workers + R2** داخل [`update-server/`](update-server/):
  - **HTTPS / TLS 1.2+** إلزامي.
  - **توقيع رقمي `RSA-SHA256`** لملف التحديثات — يرفض `FRD.exe` أي تحديث غير موقّع بالمفتاح الخاص للمالك.
  - **تحقق إجباري من `SHA-256` وحجم الملف** قبل الاستبدال.
  - **نسخة احتياطية ورجوع تلقائي (Rollback)** إذا فشل استبدال الملف.
  - **حماية نقاط الإدارة على السيرفر** باستخدام `ADMIN_TOKEN` (مقارنة ثابتة الزمن `timingSafeEqual` عبر Web Crypto).

---

## هيكل المشروع

| المسار | الوصف |
|---|---|
| `SDK/frd-desktop-app/` | الكود المصدري لواجهة `FRD.exe` ونظام التحديثات الموقّع (`FrdUpdater.cs`) |
| `update-server/` | سيرفر التحديثات على **Cloudflare Workers + R2** |
| `scripts/build-frd.ps1` | سكربت بناء `FRD.exe` على ويندوز باستخدام `csc.exe` |
| `scripts/generate-update-keys.ps1` | توليد زوج مفاتيح التوقيع `RSA-3072` (خارج المستودع!) |
| `scripts/sign-release.ps1` | توقيع إصدار جديد وإنتاج `manifest.json` لرفعه إلى Cloudflare |
| `Profiles/` | قوالب بروفايلات الأداء (`JSON`) |
| `larp-hle/` | تعديلات/ملفات مساعدة لمحرك التوافق |
| `دليل مشروع FRD.md` | الدليل العربي التفصيلي لتشغيل التطبيق |
| `NOTICE` | إشعار حقوق الملكية (**Forde_Reter**) وتراخيص الطرف الثالث |
| `LICENSE` | رخصة GNU GPL v3.0 |

> **ملاحظة أمنية وقانونية:** لا يحتوي هذا المستودع على أي ملفات ألعاب، أو مفاتيح توقيع خاصة، أو مكتبات NVIDIA/Microsoft الثنائية (`*.dll` / `*.exe`). تُحفظ الملفات الثنائية في **GitHub Releases** أو **Cloudflare R2** وتُحمّل وتُوثّق تلقائياً عبر بصمة `SHA-256`.

---

## بناء `FRD.exe`

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-frd.ps1
```

ينتج الملف التنفيذي في جذر المجلد (`FRD.exe`)، ويمكن التحقق منه عبر:

```powershell
.\FRD.exe --selftest
```

---

## تشغيل سيرفر التحديثات (Cloudflare Workers + R2)

راجع الدليل الكامل داخل [`update-server/README.md`](update-server/README.md).

ملخص سريع:
1. أنشئ زوج مفاتيح التوقيع خارج مجلد المشروع (لا ترفع المفتاح الخاص أبداً إلى GitHub):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\generate-update-keys.ps1
   ```
2. أنشئ R2 bucket باسم `frd-updates` وانشر الـ Worker:
   ```powershell
   cd update-server
   npm install
   npx wrangler r2 bucket create frd-updates
   npx wrangler secret put ADMIN_TOKEN
   npx wrangler deploy
   ```
3. وقّع الإصدار وارفعه للسيرفر عبر `scripts/sign-release.ps1`.
4. حدّث `UpdateServerUrl` في `Engine\frd-config.json` (أو القيمة الافتراضية في `FrdUpdater.cs`) برابط الـ Worker الخاص بك.

---

## الحقوق والتواصل

- **المالك / المطوّر:** Forde_Reter — [@vdovvt4-arch](https://github.com/vdovvt4-arch)
- **الحقوق:** © 2026 Forde_Reter. تعديلات وإضافات FRD محفوظة لصاحبها تحت شروط الترخيص المذكورة في [`LICENSE`](LICENSE) و[`NOTICE`](NOTICE).
