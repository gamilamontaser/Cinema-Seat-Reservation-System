# Cinema Reservation

نظام حجز تذاكر سينما بـ **F# + .NET 8 Windows Forms**.

## التشغيل

```bash
cd src/CinemaReservation
dotnet run
```

(محتاج Windows و .NET 8 SDK.)

## تقسيمة الشغل

| الشخص | الملف | المسؤولية |
|-------|-------|-----------|
| Person 1 | `Domain.fs` | Data Models |
| Person 2 | `SeatLayout.fs` | إنشاء المقاعد وحالاتها |
| Person 3 | `SeatLayoutForm.fs` | واجهة عرض المقاعد |
| Person 4 | `Booking.fs` | التحقق من اختيار المقعد |
| Person 5 | `Reservation.fs` | تنفيذ الحجز |
| Person 6 | `Ticket.fs` | إنشاء التذاكر وحفظها |
| Person 7 | `MainForm.fs`, `Program.fs` | الواجهة الرئيسية والدمج |

كل ملف فيه تعليق في أوله باسم صاحبه، وفي آخره `TODO` بالحاجات المطلوبة منه.

## ترتيب الاعتماد (Compile order)

`Domain -> SeatLayout -> Booking -> Reservation -> Ticket -> SeatLayoutForm -> MainForm -> Program`

ملف يقدر يستخدم الملفات اللي قبله بس. لو أضفت ملف جديد سجّله في `CinemaReservation.fsproj` بالترتيب الصح.

## طريقة الشغل على Git

1. اعمل branch باسمك: `git checkout -b person2/seat-layout`
2. اشتغل في ملفك بس. لو محتاج تعدّل ملف حد تاني، كلمه الأول.
3. تأكد إن المشروع بيتبني قبل الـ push: `dotnet build`
4. افتح Pull Request على `main` وخلي حد يراجعه.

## ملاحظات

- `Domain.fs` هو الأساس: أي تغيير في الأنواع بيأثر على الكل، فبلّغ الفريق.
- التذاكر بتتحفظ في مجلد `data/` جنب الـ exe (ومتتجاهلة في `.gitignore`).
