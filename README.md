# OriyaCakes — אתר קניות לקונדיטוריית בוטיק

פרויקט אקדמי במסגרת לימודי הנדסת תוכנה (תקשורת מחשבים / פיתוח Full Stack).  
המערכת היא חנות מקוונת בעברית (RTL) לקונדיטוריית בוטיק, הכוללת קטלוג מוצרים, סינון מתקדם, סל קניות, תהליך רכישה מאובטח, פאנל ניהול ועוזרת קניות מבוססת AI.

**קישור לריפוזיטורי ב־GitHub:** https://github.com/oriyahadad-23/OriyaCakes

## טכנולוגיות מרכזיות
- **ASP.NET Core 8.0 MVC** (C#, Razor Views)
- **Entity Framework Core** + **SQL Server Express** (`OriyaCakesDB`)
- **ASP.NET Core Identity** (תפקידי `Administrator` ו־`Customer`)
- **HTML5 / CSS3 / Bootstrap 5** + קוד לקוח מותאם ב־JavaScript
- **חיבור ל־AI חיצוני (Groq API)** בצד השרת דרך `HttpClient`

## פיצ'רים עיקריים שמומשו
- **קטלוג וחיפוש:** 4 קטגוריות, 27 מוצרים אמיתיים הנטענים ממסד הנתונים (`ProductSeed`), סינון לפי כשרות (חלבי/פרווה), ללא גלוטן, טווח מחירים, מבצעים, במלאי ומיון (כולל לפי פופולריות מכירות).
- **מבצעים מוגבלים בזמן:** אילוצים בצד השרת ובמסד הנתונים (עד 7 ימים, מחיר מבצע תקין ופעיל רק בטווח התאריכים).
- **סל קניות והזמנות:** תמיכה באורחים (`Session`) ובמשתמשים מחוברים (`DB`) עם מיזוג אוטומטי בהתחברות, `Buy Now`, תשלום מדומה (אישור/דחייה), `CheckoutToken` למניעת כפילות, טרנזקציה אטומית להפחתת מלאי ושמירת Snapshots היסטוריים ב־`OrderItems`.
- **פאנל ניהול (`Administrator`):** ניהול מוצרים, מלאי, מבצעים, העלאת תמונות, הסתרה זמנית (`IsHidden`), הסרה לוגית (`IsDeleted`), ניהול קטגוריות ועדכון סטטוס הזמנות.
- **עוזרת קניות AI:** תקשורת מאובטחת מול השרת (`/AiAssistant/Ask`) עם `AntiForgeryToken`, פלט `json_schema` מובנה ואימות כל המלצת מוצר ישירות מול מסד הנתונים.

## דרישות מוקדמות והרצה מקומית (Visual Studio 2022)
1. **דרישות:** `.NET 8 SDK`, `Visual Studio 2022`, ו־`SQL Server Express` פעיל (`localhost\SQLEXPRESS`).
   *(אם שם שרת ה־SQL במחשב שונה, יש לעדכן את `ConnectionStrings:DefaultConnection` בקובץ `appsettings.json`).*
2. שכפלו את הפרויקט מ־GitHub ופתחו את קובץ הפתרון `OriyaCakes.sln`.
3. הריצו ב־**Package Manager Console** ליצירת מסד הנתונים והקטגוריות:
   ```powershell
   Update-Database
   ```
   *(27 המוצרים נטענים אוטומטית בהרצה הראשונה של האתר דרך `ProductSeed`).*
4. הגדירו מפתחות סודיים מקומית דרך **Manage User Secrets** (קליק ימני על הפרויקט `OriyaCakes` ב־Solution Explorer — מפתחות API אינם נשמרים בקוד או ב־Git מטעמי אבטחה):
   ```json
   {
     "AdminEmail": "your-admin-email@example.com",
     "AiAssistant": {
       "ApiKey": "your-groq-api-key"
     }
   }
   ```
5. הריצו את הפרויקט בלחיצה על `F5`:
   - **הפעלת הרשאות מנהלת (`Administrator`):** הירשמו באתר כרגיל עם האימייל שהוגדר ב־`AdminEmail`, ולאחר מכן הפעילו מחדש את האפליקציה — המערכת תשייך לחשבון אוטומטית גם את תפקיד `Administrator`.
   - **בדיקת תקלת AI (אופציונלי):** ניתן לדמות אי־זמינות של שירות ה־AI ע"י שינוי `"SimulateFailure": true` בקובץ `appsettings.json` (החנות ממשיכה לפעול כרגיל; יש להחזיר ל־`false` בסיום הבדיקה).
