# صواب سواب | Sawab Swap

أعِد نصّك إلى لغته الصحيحة بضغطة واحدة، في أي برنامج.

كتبتَ «hgsghl ugd;l» وأنت تقصد «السلام عليكم»؟ حدّد النص واضغط **Ctrl + Alt + Space**، فيعود إلى لغته الصحيحة، وتتبدّل لغة لوحة المفاتيح تلقائيًا.

## المزايا
- يعمل في جميع البرامج: المتصفح، وOutlook، وTeams، وWord، وغيرها.
- يعمل في الاتجاهين: من الإنجليزية إلى العربية، ومن العربية إلى الإنجليزية.
- يكتشف اتجاه التحويل تلقائيًا.
- إن لم تحدّد نصًّا، يُحوِّل السطر من بدايته حتى موضع المؤشر.
- خفيف جدًا، ولا يحتاج إلى تثبيت أي برامج إضافية.

## الخصوصية
- يعمل على جهازك فقط، ولا يتصل بالإنترنت إطلاقًا.
- لا يراقب ما تكتبه؛ فهو لا يعمل إلا حين تضغط الاختصار.
- لا يحفظ أي نص، ويُعيد محتوى الحافظة كما كان بعد التحويل.
- الشيفرة المصدرية مفتوحة ومتاحة للمراجعة.

## ملاحظات
- التحويل مبنيّ على لوحة المفاتيح العربية القياسية (101) والإنجليزية الأمريكية.

---

## For developers
- `src/Sawab` — the app (.NET Framework 4.8, WinForms tray app, no dependencies).
- `src/Sawab/LayoutConverter.cs` — the conversion logic.
- `tests/Sawab.Tests` — conversion tests (`dotnet run --project tests/Sawab.Tests`).
- `.github/workflows/build.yml` — builds `Sawab.exe` and `Sawab.msix` on every push to `main`.

Store identity is injected from repository variables:
`STORE_IDENTITY_NAME`, `STORE_PUBLISHER`, `STORE_PUBLISHER_DISPLAY_NAME`
(from Partner Center → your app → Product identity).

License: MIT.
