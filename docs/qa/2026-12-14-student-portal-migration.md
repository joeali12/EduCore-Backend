# متابعة: EF PendingModelChanges وبوابة الطالب

التاريخ: 2026-12-14  
القاعدة المحلية الحالية وvolumes الإنتاج **لم تُمس**. التحقق على PostgreSQL disposable عبر Testcontainers فقط.

## عمليات الهجرة (مراجعة يدوية)

Migration: `20261213225403_StudentPortalAndAssignmentSubmissions`

| العملية | مخاطرة | معالجة |
|---|---|---|
| `academic.students.student_code` 40 → 80 | توسيع آمن. الرجوع يفشل إن وُجدت قيم أطول من 40. | فحص `char_length` في `Down` قبل الضيق. |
| أعمدة طالب: `user_id`, `phone`, `qr_payload`, `activation_token_hash`, `activation_expires_at` | كلها nullable. الصفوف القديمة تبقى بدون تفعيل/هاتف/QR. | لا backfill. |
| `platform.file_objects.extracted_text` text nullable | حجم النص قد يكبر الصفوف. لا قيمة افتراضية. | لا backfill. |
| `a_k_group_assignments_tenant_id_id` | مطلوب لـFK المركّب. القيم فريدة أصلًا عبر PK. | إضافة unique constraint فقط. |
| جدول `academic.assignment_submissions` | FKs مركبة `(tenant_id, assignment_id)` CASCADE و`(tenant_id, student_id)` RESTRICT. فهرس فريد للمستأجر+الواجب+الطالب. | جدول فارغ في البداية. |

لا يوجد FK من `students.user_id` إلى `identity.users` ولا من `assignment_submissions.file_id` إلى الملفات: النموذج الحالي لا يعرّفهما.

الترتيب المعتمد: **EF migrate → `db/roles.sql` → `db/rls.sql`**. السياسات وFORCE RLS لـ`assignment_submissions` موجودة أصلًا في `rls.sql`. الـGRANT يأتي من `GRANT … ON ALL TABLES IN SCHEMA academic` بعد الهجرة.

`db/student-portal.sql` بقي كترقيع قديم موثّق؛ ليس بديلًا عن EF.

## أوامر ونتائج

```
dotnet ef migrations has-pending-model-changes
# No changes have been made to the model since the last migration. exit 0

dotnet build EduCore.slnx -c Release
# 0 Warning(s) 0 Error(s)

dotnet test EduCore.slnx -c Release
# Passed! Failed: 0, Passed: 209, Total: 209, Duration: 39 s
```

Docker كان متاحًا. Testcontainers طبّق الهجرات بدور `educore_migrator` ثم `roles.sql`/`rls.sql`. اختبار دورة حياة منفصل أنشأ حاوية خاصة، طبّق الهجرة، نزل إلى `20261129224514_TeacherGroupScope` (اختفى الجدول ورجع طول الكود 40)، ثم أعاد التطبيق.

اختبار صلاحيات السكرتيرة عُدّل ليتوافق مع الكتالوج الحالي (`students.roster.read` مسموح، `students.read` غير مسموح). هذا لم يكن سبب PendingModelChanges.

## ملفات هذه الجولة

- `src/EduCore.Infrastructure/Persistence/Migrations/20261213225403_StudentPortalAndAssignmentSubmissions.cs`
- `…Designer.cs` و`EduCoreDbContextModelSnapshot.cs` (مولَّدة)
- `tests/EduCore.Infrastructure.Tests/StudentPortalSchemaAndRlsTests.cs`
- `tests/EduCore.Infrastructure.Tests/StudentPortalMigrationLifecycleTests.cs`
- `tests/EduCore.Infrastructure.Tests/SecurityAndFinanceRegressionTests.cs` (توقع صلاحية السكرتيرة)
- `db/student-portal.sql` (تعليق ترتيب المصدر)

لم يُنشر شيء ولم تُغيَّر إعدادات الإنتاج.
