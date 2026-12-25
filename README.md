<div align="center">

<img src="docs/assets/icon.png" alt="FRD Engine" width="92" />

# FRD Engine

**واجهة تحكم وأداء عربية أصلية مبنية على محرك VODKA 0.9.0 مع تحديثات موقّعة رقمياً عبر Cloudflare**

[![Version](https://img.shields.io/badge/version-1.4.2-0EA5E9?style=for-the-badge)](https://frd-update-server.orde-eter-ot.workers.dev)
[![Core](https://img.shields.io/badge/core-VODKA%200.9.0-6366F1?style=for-the-badge)](https://github.com/vdovvt32-hub/FRD)
[![Security](https://img.shields.io/badge/updates-RSA--3072%20%2B%20SHA--256-22C55E?style=for-the-badge)](#الأمان-وحماية-التحديثات)
[![License](https://img.shields.io/badge/license-GPL--3.0-94A3B8?style=for-the-badge)](LICENSE)

[**🌐 الموقع الرسمي الحيّ**](https://frd-update-server.orde-eter-ot.workers.dev) · [**⬇ تحميل أحدث إصدار**](https://frd-update-server.orde-eter-ot.workers.dev/v1/download/v1.4.2/FRD.exe) · [**🔐 بيان التحديث الموقّع**](https://frd-update-server.orde-eter-ot.workers.dev/v1/manifest.json)

> **Copyright © 2026 Forde_Reter ([vdovvt32-hub](https://github.com/vdovvt32-hub))**

</div>

---

## لقطات من التطبيق

| الرئيسية واللعب | الرسوميات والأداء (VODKA 0.9.0) | التحديثات وحول FRD |
| :---: | :---: | :---: |
| ![الرئيسية](docs/assets/home.png) | ![الرسوميات](docs/assets/graphics.png) | ![التحديثات](docs/assets/updates.png) |

---

## المزايا الرئيسية

| القسم | الوصف |
| :--- | :--- |
| **محرك VODKA 0.9.0** | تنظيم الإطارات السلس (`LARP_FRAME_PACING`), مؤقت إطارات عالي الدقة (`LARP_FRAME_WAITABLE_TIMER`), إصلاح المطر والسماء (`LARP_RAIN_FIX`), وتحديث 33 مظللاً. |
| **فحص تحديثات حيّ داخل الواجهة** | شارة تحديثات تفاعلية في الشريط العلوي تفحص سيرفر Cloudflare تلقائياً عند فتح التطبيق، مع زر تثبيت آمن بضغطة واحدة. |
| **أداء و DLSS 4** | تحكم كامل بـ DLSS 4 / Frame Generation (2x–4x) / Reflex 2 / DLDSR مع 3 بروفايلات جاهزة في `Profiles/`. |
| **توثيق مكتبات التشغيل** | فحص وتحميل تلقائي لمكتبات `D3D12 Agility SDK` و`DLSS` و`Streamline` و`Reflex 2` مع تحقق `SHA-256`. |
| **استوديو الهندسة العكسية** | فحص ملفات `PE64`، حساب إنتروبيا الأقسام، دوال `.pdata`، وحاويات المظللات. |

---

## الأمان وحماية التحديثات

- **HTTPS / TLS 1.2+ إلزامي** مع `HSTS` وترويسات حماية (`CSP`, `nosniff`, `DENY`).
- **توقيع رقمي `RSA-3072` (`SHA-256`)** مدمج داخل [`FrdUpdater.cs`](SDK/frd-desktop-app/FrdUpdater.cs) — يرفض `FRD.exe` أي تحديث غير موقّع بالمفتاح الخاص للمالك.
- **تحقق `SHA-256` وحجم الملف** قبل الاستبدال وبعده، مع نسخة احتياطية ورجوع تلقائي (**Rollback**) عند أي خطأ.
- **نقطة الإدارة على Cloudflare** محمية بـ `ADMIN_TOKEN` بمقارنة ثابتة الزمن (`timingSafeEqual`)، ومفاتيح التوقيع الخاصة **لا تُرفع أبداً** إلى GitHub.

---

## البناء والتشغيل المحلي

```powershell
# بناء FRD.exe باستخدام مترجم .NET Framework المدمج في ويندوز
powershell -ExecutionPolicy Bypass -File .\scripts\build-frd.ps1

# فحص ذاتي للتطبيق والمكتبات
.\FRD.exe --selftest
```

لنشر تحديث جديد موقّع على سيرفر Cloudflare، راجع [`update-server/README.md`](update-server/README.md).

---

## حقوق الملكية والتراخيص

- **تطويرات وإضافات FRD Engine:** Copyright © 2026 **Forde_Reter** ([vdovvt32-hub](https://github.com/vdovvt32-hub)).
- **المحرك الأساسي (`SDK/`):** مبني على مشروع **VODKA 0.9.0** (المشتق من `larp`) المرخّص بموجب **GPL-3.0-or-later**. راجع [`LICENSE`](LICENSE) و[`NOTICE`](NOTICE).
- **ملاحظة قانونية:** لا يحتوي هذا المستودع على أي ملفات ألعاب أو مفاتيح خاصة أو مكتبات NVIDIA/Microsoft الثنائية.
