<div align="center">

<img src="docs/assets/icon.png" alt="FRD Engine" width="88" />

# FRD Engine — Vice Edition (`v1.5.0`)

**تطبيق تحكم وتشغيل ثنائي اللغة (عربي / إنجليزي) لنواة VODKA 0.9.0 مع تحديثات موقّعة رقمياً عبر Cloudflare**  
**Bilingual (Arabic / English) Windows x64 Launcher & Control Center for VODKA 0.9.0**

[![Version](https://img.shields.io/badge/release-v1.5.0-E11D74?style=flat-square)](https://frd-update-server.orde-eter-ot.workers.dev)
[![Core](https://img.shields.io/badge/runtime-VODKA%200.9.0-0EA5E9?style=flat-square)](https://github.com/vdovvt32-hub/FRD)
[![Signature](https://img.shields.io/badge/signed-RSA--3072%20%2B%20SHA--256-22C55E?style=flat-square)](#أمن-التحديثات-وحماية-التطبيق)
[![License](https://img.shields.io/badge/license-GPL--3.0-64748B?style=flat-square)](LICENSE)

[**الموقع الرسمي / Official Site**](https://frd-update-server.orde-eter-ot.workers.dev) · [**تحميل FRD.exe / Download**](https://frd-update-server.orde-eter-ot.workers.dev/v1/download/v1.5.0/FRD.exe) · [**بيان التوقيع / Manifest**](https://frd-update-server.orde-eter-ot.workers.dev/v1/manifest.json)

**Copyright © 2026 Forde_Reter ([vdovvt32-hub](https://github.com/vdovvt32-hub))**

</div>

---

## واجهة التطبيق / Application Screenshots

| الواجهة العربية (RTL) | English Interface (LTR) |
| :---: | :---: |
| ![Home Arabic](docs/assets/home.png) | ![Home English](docs/assets/home-en.png) |

| الرسوميات والأداء (DLSS 4 + VODKA 0.9.0) | نظام التحديث المغلق والموقّع |
| :---: | :---: |
| ![Graphics](docs/assets/graphics.png) | ![Locked Updater](docs/assets/updates.png) |

---

## أبرز المزايا / Key Capabilities

- **ثنائي اللغة بالكامل (`العربية` / `English`):** تبديل لحظي لاتجاه الواجهة (`RTL` / `LTR`) وجميع القوائم والأدوات من الشريط العلوي بدون إعادة تشغيل.
- **هوية بصرية مستوحاة من فاي ستي (Vice Edition):** رسوميات متجهية أصلية (`WPF Vector Paths`) لأفق الغروب ونخيل ميامي بدقة كاملة على جميع الشاشات.
- **واجهة مقفلة ومحمية ضد العبث:** لا توجد حقول روابط قابلة للتعديل أو الحذف ولا محررات نصية خام؛ رابط التحديث الرسمي مدمج ومقفل داخلياً، ومسار اللعبة والأزرار تُضبط عبر قوائم وأزرار آمنة فقط.
- **نواة `VODKA 0.9.0` المحدّثة:** تنظيم الإطارات السلس (`LARP_FRAME_PACING`)، مؤقت إطارات عالي الدقة (`LARP_FRAME_WAITABLE_TIMER`)، إصلاح المطر والسماء (`LARP_RAIN_FIX`)، و33 مظللاً محسّناً.
- **فحص وتوثيق المكتبات (`SHA-256`):** تحقق تلقائي من `Direct3D 12 Agility SDK 1.620.2` و`DLSS 310.9.16` و`Streamline 2.14.16` و`Reflex 2`.

---

## أمن التحديثات وحماية التطبيق

- **رابط رسمي مقفل (`Hard-Pinned HTTPS`):** مدمج كقيمة ثابتة داخل [`FrdUpdater.cs`](SDK/frd-desktop-app/FrdUpdater.cs) ولا يقرأ أي رابط خارجي من ملفات الإعدادات.
- **توقيع رقمي `RSA-3072` (`SHA-256`):** يرفض `FRD.exe` أي تحديث لا يطابق المفتاح العام المدمج؛ والمفتاح الخاص محفوظ خارج المستودع تماماً.
- **تحقق مزدوج + رجوع تلقائي (`Rollback`):** فحص حجم الملف وبصمة `SHA-256` قبل النسخ وبعده مع حفظ نسخة احتياطية في `Engine\backups`.

---

## البناء المحلي / Local Build

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-frd.ps1
.\FRD.exe --selftest
```

---

## الحقوق والتراخيص / Copyright & Licensing

- **FRD Engine UI, Updater & Tooling:** Copyright © 2026 **Forde_Reter** ([vdovvt32-hub](https://github.com/vdovvt32-hub)).
- **Compatibility Runtime (`SDK/`):** Based on **VODKA 0.9.0** (`larp`), licensed under **GPL-3.0-or-later**. See [`LICENSE`](LICENSE) and [`NOTICE`](NOTICE).
