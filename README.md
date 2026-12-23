# OriyaCakes — אתר מסחר אלקטרוני לקונדיטוריית בוטיק

פרויקט אקדמי במסגרת לימודי הנדסת תוכנה (תקשורת מחשבים / פיתוח Full Stack).  
המערכת היא חנות מקוונת בעברית (RTL) לקונדיטוריית בוטיק, הכוללת קטלוג מוצרים, סינון מתקדם, סל קניות, תהליך רכישה מאובטח, פאנל ניהול ועוזרת קניות מבוססת AI.

## טכנולוגיות מרכזיות
- **ASP.NET Core 8.0 MVC** (C#, Razor Views)
- **Entity Framework Core** + **SQL Server Express** (`OriyaCakesDB`)
- **ASP.NET Core Identity** (תפקידי `Administrator` ו־`Customer`)
- **HTML5 / CSS3 / Bootstrap 5** + קוד לקוח מותאם ב־JavaScript
- **חיבור ל־AI חיצוני (Groq API)** בצד השרת דרך `HttpClient`

## פיצ'רים עיקריים שמומשו
- **קטלוג וחיפוש:** 4 קטגוריות, סינון לפי כשרות (חלבי/פרווה), ללא גלוטן, טווח מחירים, מבצעים, במלאי ומיון (כולל לפי פופולריות מכירות).
- **מבצעים מוגבלים בזמן:** אילוצים בצד השרת ובמסד הנתונים (עד 7 ימים, מחיר מבצע תקין ופעיל רק בטווח התאריכים).
- **סל קניות והזמנות:** תמיכה באורחים (`Session`) ובמשתמשים מחוברים (`DB`) עם מיזוג אוטומטי בהתחברות, `Buy Now`, תשלום מדומה (אישור/דחייה), `CheckoutToken` למניעת כפילות, טרנזקציה אטומית להפחתת מלאי ושמירת Snapshots היסטוריים ב־`OrderItems`.
- **פאנל ניהול (`Administrator`):** ניהול מוצרים, מלאי, מבצעים, העלאת תמונות, הסתרה זמנית (`IsHidden`), הסרה לוגית (`IsDeleted`), ניהול קטגוריות ועדכון סטטוס הזמנות.
- **עוזרת קניות AI:** תקשורת מאובטחת מול השרת (`/AiAssistant/Ask`) עם `AntiForgeryToken`, פלט `json_schema` מובנה ואימות כל המלצת מוצר ישירות מול מסד הנתונים.

## הרצה מקומית (Visual Studio 2022)
1. פתחי את קובץ הפתרון `OriyaCakes.sln`.
2. ודאי ש־SQL Server Express פועל והריצי ב־Package Manager Console:
   ```powershell
   Update-Database
   ```
3. הגדירי מפתחות סודיים מקומית דרך **Manage User Secrets** (קליק ימני על `OriyaCakes`):
   ```json
   {
     "AdminEmail": "your-admin-email@example.com",
     "AiAssistant": {
       "ApiKey": "your-groq-api-key"
     }
   }
   ```
4. הריצי את הפרויקט בלחיצה על `F5`.
