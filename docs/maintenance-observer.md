# مراقب المنظومة

## الوظيفة

تعرض الشاشة سجل `T_Observer` وتوفر التصفية حسب المستخدم، والفترة، ونوع بيانات المنظومة، ونوع العملية، والحقل. تقصر الاستعلامات على الفرع والموقع في جلسة الدخول. بند الشاشة في الإعدادات والاختصار `Ctrl+Shift+O` متاحان لمن لديه صلاحية إدارة المستخدمين `foruser`.

## التسجيل

`Maintenance_app/dbContext/Maintenance_DabaseContext.Observer.cs` يلتقط إدراجات الكيانات وتعديلاتها وحذفها عند `SaveChanges`. تُحفظ بيانات العمل وسجل المراقبة في معاملة واحدة، ويُستثنى جدول `T_Observer` من التسجيل لتجنب التكرار. الإدراج والحذف يسجلان صفًا واحدًا لكل سجل؛ والتعديل يسجل الحقول التي تغيرت مع القيمتين السابقة والجديدة. تُستبعد كلمات المرور. مسارات CRUD الحالية تستخدم EF Core، وتوجد دالة مساعدة لتسجيل أي عملية SQL مباشرة عند الحاجة.

## العرض

الأعمدة عربية ومتمركزة، وتُعرض أسماء الحقول المعروفة بعناوين عربية مع بقاء قيمها المخزنة كما هي للبحث. لا يظهر `Action_ID` كعمود، بل ضمن تفاصيل العملية. عمليات الإدراج والحذف تعرض «السجل كاملًا» ولا تعرض قيم حقول السجل. تُجمع الصفوف التاريخية في العرض فقط إذا كانت بياناتها تميز عملية واحدة بوضوح؛ ولا يجري تعديل تاريخ قاعدة البيانات.

## الملفات

- `Maintenance_app/Observers/ObserverMonitorWindow.xaml`
- `Maintenance_app/Observers/ObserverMonitorWindow.xaml.cs`
- `Maintenance_app/dbContext/Maintenance_DabaseContext.Observer.cs`
- `Maintenance_app/main_Windows/MainWindow.Observers.cs`
- `Maintenance_app/main_Windows/MainWindow.xaml`
- `Maintenance_app/main_Windows/MainWindow.xaml.cs`
- `Maintenance_app/main_Windows/MainWindow.WorkspacePermissions.cs`

## التحقق والحدود

نجح بناء `Maintenance_app.slnx` في `Debug/x64` و`Release/x64` بتاريخ 2026-12-04، بصفر أخطاء و224 تحذيرًا في كل بناء. لم يُفتح التطبيق على قاعدة العمل ولم تُكتب سجلات تجريبية؛ يلزم التأكد أثناء الاستخدام من صلاحية جدول `T_Observer` والقيود المرتبطة بالمستخدم والموقع، ثم تجربة إدراج وتعديل وحذف من بيانات اختبار.
