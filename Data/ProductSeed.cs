using Microsoft.EntityFrameworkCore;
using OriyaCakes.Models;

namespace OriyaCakes.Data
{
    // קובץ זה מאכלס את מסד הנתונים ב-27 מוצרי הקונדיטוריה האמיתיים (על פני 4 הקטגוריות) רק אם אינם קיימים עדיין, בלי למחוק או לדרוס נתונים קיימים
    public static class ProductSeed
    {
        public static async Task SeedAsync(ApplicationDbContext context)
        {
            var existingCategoryIds = await context.Categories
                .AsNoTracking()
                .Select(c => c.Id)
                .ToListAsync();

            if (!existingCategoryIds.Contains(1) ||
                !existingCategoryIds.Contains(2) ||
                !existingCategoryIds.Contains(3) ||
                !existingCategoryIds.Contains(4))
            {
                return;
            }

            var existingNames = (await context.Products
                .AsNoTracking()
                .Select(p => p.Name)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var existingImages = (await context.Products
                .AsNoTracking()
                .Select(p => p.Image)
                .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var now = DateTime.UtcNow;
            var saleStart = now.AddDays(-1);
            var saleEnd = now.AddDays(5); // משך מבצע של 6 ימים (עומד במגבלת מקסימום 7 ימים)

            var products = new List<Product>
            {
                // קטגוריה 1: עוגות מעוצבות
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת פרפרים ופנינים",
                    Description = "עוגת טורט וניל רכה בשילוב קרם וניל חלבי וריבת חלב, מעוטרת בפרפרים אכילים משוקולד, פנינים וכיתוב אישי לבחירה.",
                    Image = "images/products/decorated/cake1.png",
                    Price = 290m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 16 ס\"מ\nמתאים ל: כ-10–12 סועדים\nמילוי: טורט וניל, קרם וניל חלבי וריבת חלב\nעיצוב: פרפרי שוקולד אכילים וכיתוב לבחירה")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת 2 קומות ברבי",
                    Description = "עוגת חגיגה מרשימה בת שתי קומות בעיצוב ברבי ורוד עם פפיון מבצק סוכר, שכבות טורט שוקולד עשיר וקרם נוטלה חלבי.",
                    Image = "images/products/decorated/cake2.png",
                    Price = 520m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: 2 קומות — קוטר 22 ס\"מ + קוטר 16 ס\"מ\nמתאים ל: כ-25–30 סועדים\nמילוי: שכבות טורט שוקולד וקרם נוטלה חלבי")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת ברול סטארס",
                    Description = "עוגה גבוהה בעיצוב Brawl Stars עם 4 שכבות טורט וניל וקרם שוקולד עשיר, עיטור קקטוסים ודמויות.",
                    Image = "images/products/decorated/cake3.png",
                    Price = 310m,
                    DiscountPrice = 275m,
                    DiscountStartDate = saleStart,
                    DiscountEndDate = saleEnd,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 16 ס\"מ, גבוהה (4 שכבות)\nמתאים ל: כ-12–14 סועדים\nמילוי: 4 שכבות טורט וניל וקרם שוקולד")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת מלך האריות",
                    Description = "עוגת יום הולדת גבוהה במיוחד בעיצוב מלך האריות, מורכבת משכבות טורט שוקולד וקרם פרווה עשיר.",
                    Image = "images/products/decorated/cake4.png",
                    Price = 300m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 14 ס\"מ, גבוהה במיוחד\nמתאים ל: כ-10–12 סועדים\nמילוי: שכבות טורט שוקולד וקרם פרווה")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת מיני מאוס ללא גלוטן",
                    Description = "עוגת מיני מאוס קלאסית ללא גלוטן עם שכבות טורט וניל, ריבת חלב וקצפת חלבית, אוזניים ופפיון מנוקד מבצק סוכר.",
                    Image = "images/products/decorated/cake5.png",
                    Price = 330m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: true,
                        "גודל / תכולה: קוטר 16 ס\"מ\nמתאים ל: כ-10–12 סועדים\nמילוי: שכבות טורט וניל, ריבת חלב וקצפת חלבית\nעיצוב: קישוטי בצק סוכר בעבודת יד")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת \"Happy New Nose\"",
                    Description = "עוגת החלמה ייחודית והומוריסטית לניתוח אף, בציפוי קרם חלק ונקי וקישוטי פלסטר ותחבושת מבצק סוכר.",
                    Image = "images/products/decorated/cake6.png",
                    Price = 280m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 16 ס\"מ\nמתאים ל: כ-10–12 סועדים\nעיצוב: קישוטי בצק סוכר מותאמים להחלמה מניתוח אף")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת דובדבנים וינטג' נמוכה",
                    Description = "עוגת שוקולד וקרם וניל ללא גלוטן בעיצוב וינטג' עדין עם זילופי קצפת ודובדבנים אדומים.",
                    Image = "images/products/decorated/cake7.png",
                    Price = 260m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: true,
                        "גודל / תכולה: קוטר 16 ס\"מ, נמוכה\nמתאים ל: כ-8–10 סועדים\nמילוי: עוגת שוקולד וקרם וניל")
                },
                new Product
                {
                    CategoryId = 1,
                    Name = "עוגת וינטג' טורקיז עם סרטים",
                    Description = "עוגת וינטג' אלגנטית של שכבות שוקולד וקרם נוגט פרווה עם זילופים, פנינים וסרטי סטן.",
                    Image = "images/products/decorated/cake8.png",
                    Price = 320m,
                    StockQuantity = 0,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 16 ס\"מ\nמתאים ל: כ-10–12 סועדים\nמילוי: שכבות שוקולד וקרם נוגט פרווה")
                },

                // קטגוריה 2: עוגות מוס
                new Product
                {
                    CategoryId = 2,
                    Name = "מוס טריקולד פררו והיפו",
                    Description = "עוגת מוס שלוש שכבות של שוקולד לבן, חלב ומריר בציפוי גנאש מריר, פררו רושה, קינדר היפו, קראנצ'ים וכיתוב אישי.",
                    Image = "images/products/mousse/cake9.png",
                    Price = 240m,
                    StockQuantity = 4,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 20 ס\"מ\nמתאים ל: כ-12–14 סועדים\nשכבות: מוס שוקולד מריר, חלב ולבן עם גנאש שוקולד")
                },
                new Product
                {
                    CategoryId = 2,
                    Name = "מוס טריקולד ומקופלת",
                    Description = "עוגת מוס טריקולד קלאסית על בסיס שוקולד, בציפוי גלסאז' שוקולד מבריק, פניני קראנץ' ושברי מקופלת.",
                    Image = "images/products/mousse/cake10.png",
                    Price = 220m,
                    DiscountPrice = 189m,
                    DiscountStartDate = saleStart,
                    DiscountEndDate = saleEnd,
                    StockQuantity = 5,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 20 ס\"מ\nמתאים ל: כ-12–14 סועדים\nשכבות: מוס שלושת השוקולדים וגלסאז' שוקולד")
                },
                new Product
                {
                    CategoryId = 2,
                    Name = "מוס וניל, קרמל ורפאלו",
                    Description = "עוגת מוס וניל ושוקולד לבן על תחתית פריכה, בציפוי קרמל זהוב, כדורי רפאלו, מקרון ופרלינים.",
                    Image = "images/products/mousse/cake11.png",
                    Price = 235m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 20 ס\"מ\nמתאים ל: כ-12–14 סועדים\nעיטור: כדורי רפאלו, פרלינים, מקרון וסרט סטן")
                },
                new Product
                {
                    CategoryId = 2,
                    Name = "מוס פיסטוק ושוקולד לבן",
                    Description = "עוגת מוס פיסטוק קטיפתי ושוקולד לבן בעיצוב נקי ויוקרתי עם זילופי שמנת ועלי זהב אכילים.",
                    Image = "images/products/mousse/cake12.png",
                    Price = 245m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 20 ס\"מ\nמתאים ל: כ-12–14 סועדים\nטעמים: מוס פיסטוק ושוקולד לבן")
                },
                new Product
                {
                    CategoryId = 2,
                    Name = "מוס גיוס קל - שוקולד לבן וקינדר",
                    Description = "עוגת מוס וניל ושוקולד לבן בציפוי ירוק זית, סמל צה\"ל ומבחר שוקולדים לבנים: קינדר בואנו לבן, היפו לבן וכדורי רפאלו.",
                    Image = "images/products/mousse/cake13.png",
                    Price = 245m,
                    StockQuantity = 2,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קוטר 20 ס\"מ\nמתאים ל: כ-12–14 סועדים\nהתאמה: עיצוב גיוס / סיום מסלול")
                },

                // קטגוריה 4: עוגות ועוגיות - לכבוד שבת קודש
                new Product
                {
                    CategoryId = 4,
                    Name = "מארז עוגיות מגולגלות שוקולד",
                    Description = "קופסה עגולה ומלאה בעוגיות מגולגלות מבצק פריך במילוי שוקולד עשיר ובפידור אבקת סוכר.",
                    Image = "images/products/shabbat/cake14.png",
                    Price = 55m,
                    StockQuantity = 8,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: קופסה עגולה (כ-350 גרם)\nמתאים ל: כ-6–8 סועדים")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "עוגת מילפיי (נפוליאון) של שבת",
                    Description = "פס מילפיי קלאסי עם 3 שכבות בצק עלים מקורמל פריך וזילופי קרם פטיסייר וניל קטיפתי.",
                    Image = "images/products/shabbat/cake15.png",
                    Price = 115m,
                    StockQuantity = 4,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: פס מוארך (3 שכבות)\nמתאים ל: כ-8–10 סועדים")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "עוגת סנט הונורה קלאסית",
                    Description = "עוגת קונדיטוריה חגיגית על בסיס בצק פריך, זילופי קרם וניל ומעגל פחזניות מזוגגות בקרמל זהוב.",
                    Image = "images/products/shabbat/cake16.png",
                    Price = 145m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: עוגה עגולה בקוטר 20 ס\"מ\nמתאים ל: כ-10–12 סועדים")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "פס עוגת שוקולד גנאש וקראנץ'",
                    Description = "פס אחד בתבנית זהב של עוגת שוקולד עסיסית לכבוד שבת, מצופה גנאש מריר עשיר ופניני קראנץ' שוקולד.",
                    Image = "images/products/shabbat/cake17.png",
                    Price = 62m,
                    StockQuantity = 6,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: יחידה אחת (פס אינגליש קייק בתבנית זהב)\nמתאים ל: כ-8–10 פרוסות")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "מארז פחזניות וניל (16 יח')",
                    Description = "קופסה של 16 פחזניות זהובות מבצק רבוך, ממולאות בקרם פטיסייר וניל ומפודרות באבקת סוכר.",
                    Image = "images/products/shabbat/cake18.png",
                    Price = 95m,
                    DiscountPrice = 79m,
                    DiscountStartDate = saleStart,
                    DiscountEndDate = saleEnd,
                    StockQuantity = 5,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: 16 יחידות במארז\nמתאים ל: כ-8–12 סועדים")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "מארז עוגיות אלפחורס",
                    Description = "קופסה עגולה של עוגיות אלפחורס נימוחות במילוי ריבת חלב עשירה וגלגול בקוקוס.",
                    Image = "images/products/shabbat/cake19.png",
                    Price = 65m,
                    StockQuantity = 7,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קופסה עגולה (כ-12 יחידות)\nמתאים ל: כ-6–10 סועדים")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "פס עוגת וניל-דבש בזילוף שמנת",
                    Description = "פס אחד בתבנית זהב של עוגה בחושה רכה ועשירה לכבוד שבת עם זילופי קצפת חגיגיים.",
                    Image = "images/products/shabbat/cake20.png",
                    Price = 64m,
                    StockQuantity = 6,
                    Specifications = Product.FormatSpecifications(
                        isDairy: false,
                        isGlutenFree: false,
                        "גודל / תכולה: יחידה אחת (פס אינגליש קייק בתבנית זהב)\nמתאים ל: כ-8–10 פרוסות")
                },
                new Product
                {
                    CategoryId = 4,
                    Name = "עוגת טירמיסו שבתית",
                    Description = "עוגת טירמיסו בקופסה עגולה עם שכבות בישקוטי, קרם מסקרפונה אוורירי ופידור קקאו איכותי.",
                    Image = "images/products/shabbat/cake21.png",
                    Price = 110m,
                    StockQuantity = 0,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: קופסה עגולה קוטר 18 ס\"מ\nמתאים ל: כ-8–10 סועדים")
                },

                // קטגוריה 3: מארזי קינוחים
                new Product
                {
                    CategoryId = 3,
                    Name = "מארז קינוחי בוטיק \"Love\"",
                    Description = "מארז קינוחים מעוצב בקופסת חלון לבנה הכולל מוס שוקולד עם כיתוב Love, מיני מילפיי, בראוניז גנאש ו-4 פחזניות וניל.",
                    Image = "images/products/boxes/cake22.png",
                    Price = 145m,
                    StockQuantity = 4,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: מארז רביעיית קינוחי בוטיק (7 יחידות)\nמתאים ל: כ-2–4 סועדים")
                },
                new Product
                {
                    CategoryId = 3,
                    Name = "מארז אירוח חגיגי מתוק",
                    Description = "מארז עשיר לאירוח ולמתנה: עוגת מוס שכבות שוקולד ווניל עגולה, מילפיי אישי, פחזניות בזילוף שוקולד ועוגיות אלפחורס.",
                    Image = "images/products/boxes/cake23.png",
                    Price = 195m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: מארז משולב של מוס, מילפיי, פחזניות ואלפחורס\nמתאים ל: כ-6–8 סועדים")
                },
                new Product
                {
                    CategoryId = 3,
                    Name = "מארז קינוחים קלאסי מפנק",
                    Description = "מארז מתוק ומאוזן הכולל קינוח קרם וקראמבל, מילפיי פריך, 4 פחזניות וניל, אלפחורס וכדורי שוקולד בקוקוס.",
                    Image = "images/products/boxes/cake24.png",
                    Price = 175m,
                    StockQuantity = 4,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: מארז 4 קינוחים אישיים ומאפים\nמתאים ל: כ-4–6 סועדים")
                },
                new Product
                {
                    CategoryId = 3,
                    Name = "מגש 20 כוסות מוס אישיות",
                    Description = "מגש אירוח מרשים של 20 כוסות מוס אישיות במבחר טעמים: לוטוס, פיסטוק וקדאיף, ריבת חלב ואלפחורס, ווניל-קראנץ'.",
                    Image = "images/products/boxes/cake25.png",
                    Price = 220m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: 20 כוסות קינוח אישיות\nמתאים ל: כ-15–20 סועדים")
                },
                new Product
                {
                    CategoryId = 3,
                    Name = "מארז 5 טעמי עוגיות בוטיק",
                    Description = "מארז חלוקה מהודר של 5 סוגי עוגיות אהובים: ביסקוטי שקדים, מגולגלות שוקולד, עוגיות ריבה פרח, שוקולד צ'יפס ואלפחורס.",
                    Image = "images/products/boxes/cake26.png",
                    Price = 125m,
                    StockQuantity = 5,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: מארז 5 תאים (כ-700 גרם)\nמתאים ל: כ-10–14 סועדים")
                },
                new Product
                {
                    CategoryId = 3,
                    Name = "מגש ענק של עוגיות אמסטרדם מושחתות",
                    Description = "מגש מסיבה של כ-29 עוגיות אמסטרדם עבות וממולאות במגוון ציפויים: עדשים, קינדר, לוטוס, קורנפלקס, פיסטוק, פירות יער ושוקולד.",
                    Image = "images/products/boxes/cake27.png",
                    Price = 260m,
                    StockQuantity = 3,
                    Specifications = Product.FormatSpecifications(
                        isDairy: true,
                        isGlutenFree: false,
                        "גודל / תכולה: מגש גדול (~29 עוגיות)\nמתאים ל: כ-18–25 סועדים")
                }
            };

            var toAdd = products
                .Where(p => !existingNames.Contains(p.Name) && !existingImages.Contains(p.Image))
                .ToList();

            if (toAdd.Count > 0)
            {
                await context.Products.AddRangeAsync(toAdd);
                await context.SaveChangesAsync();
            }
        }
    }
}
