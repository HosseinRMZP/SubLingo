namespace SubLingo.Services;

public sealed class SmartDictionary
{
    private static readonly IReadOnlyDictionary<string, string> Meanings =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["folks"] = "مردم؛ دوستان؛ بچه‌ها",
            ["mate"] = "رفیق؛ دوست",
            ["oi"] = "هی!؛ آهای!",
            ["reckon"] = "فکر کردن؛ گمان کردن",
            ["cheers"] = "ممنون؛ به‌سلامتی",
            ["bloody"] = "لعنتی؛ خیلی (عامیانه)",
            ["proper"] = "درست‌وحسابی؛ واقعی",
            ["awkward"] = "معذب‌کننده؛ ناجور",
            ["gorgeous"] = "بسیار زیبا؛ فوق‌العاده",
            ["stubborn"] = "لجباز؛ یک‌دنده",
            ["ridiculous"] = "مسخره؛ غیرمنطقی",
            ["desperate"] = "مستأصل؛ ناامیدانه محتاج",
            ["eventually"] = "سرانجام؛ بالاخره",
            ["apparently"] = "ظاهراً؛ گویا",
            ["reluctant"] = "بی‌میل؛ مردد",
            ["confront"] = "روبه‌رو شدن؛ مقابله کردن",
            ["overwhelmed"] = "شدیداً تحت‌تأثیر یا فشار قرارگرفته",
            ["horrible"] = "وحشتناک؛ بسیار بد",
            ["mistake"] = "اشتباه",
            ["unpack"] = "باز کردن بسته؛ بیرون آوردن وسایل",
            ["football"] = "فوتبال",
            ["level"] = "سطح؛ مرحله",
            ["terrified"] = "وحشت‌زده",
            ["embarrassed"] = "خجالت‌زده؛ شرمنده",
            ["confused"] = "گیج؛ سردرگم",
            ["exhausted"] = "کاملاً خسته",
            ["impressive"] = "تأثیرگذار؛ چشمگیر",
            ["suspicious"] = "مشکوک؛ بدگمان",
            ["fortunate"] = "خوش‌شانس؛ مساعد",
            ["unfortunate"] = "بدشانس؛ تأسف‌بار",
            ["reasonable"] = "معقول؛ منطقی",
            ["obvious"] = "واضح؛ آشکار",
            ["entire"] = "تمام؛ کل",
            ["purpose"] = "هدف؛ منظور",
            ["evidence"] = "مدرک؛ شواهد",
            ["approach"] = "رویکرد؛ نزدیک شدن",
            ["attempt"] = "تلاش؛ اقدام کردن",
            ["recognize"] = "شناختن؛ تشخیص دادن",
            ["realize"] = "متوجه شدن؛ درک کردن",
            ["pretend"] = "تظاهر کردن؛ وانمود کردن",
            ["convince"] = "متقاعد کردن",
            ["deserve"] = "سزاوار بودن",
            ["avoid"] = "اجتناب کردن؛ دوری کردن",
            ["afford"] = "از عهدهٔ هزینه برآمدن",
            ["require"] = "لازم داشتن؛ ملزم کردن",
            ["involve"] = "دربرگرفتن؛ درگیر کردن",
            ["suggest"] = "پیشنهاد کردن؛ نشان دادن",
            ["suppose"] = "فرض کردن؛ گمان کردن",
            ["manage"] = "موفق شدن؛ مدیریت کردن",
            ["matter"] = "اهمیت داشتن؛ موضوع",
            ["figure out"] = "فهمیدن؛ راه‌حل را پیدا کردن",
            ["find out"] = "فهمیدن؛ باخبر شدن",
            ["give up"] = "تسلیم شدن؛ کنار گذاشتن",
            ["look after"] = "مراقبت کردن از",
            ["look forward to"] = "مشتاقانه منتظر بودن",
            ["get along"] = "کنار آمدن؛ رابطهٔ خوبی داشتن",
            ["run into"] = "تصادفی برخورد کردن؛ دچار شدن",
            ["turn out"] = "از آب درآمدن؛ مشخص شدن",
            ["come across"] = "اتفاقی پیدا یا ملاقات کردن",
            ["make up"] = "ساختن؛ آشتی کردن؛ از خود درآوردن",
            ["carry on"] = "ادامه دادن",
            ["end up"] = "در نهایت به وضعی رسیدن",
            ["point out"] = "اشاره کردن؛ گوشزد کردن",
            ["take for granted"] = "بدیهی فرض کردن؛ قدر ندانستن",
            ["cannot wait to"] = "برای کاری لحظه‌شماری کردن",
            ["make a mistake"] = "اشتباه کردن",
            ["made a mistake"] = "اشتباه کرد"
        };

    public bool TryGetMeaning(string text, out string meaning)
    {
        var normalized = Normalize(text);
        if (Meanings.TryGetValue(normalized, out meaning!)) return true;
        foreach (var lemma in Lemmas(normalized))
            if (Meanings.TryGetValue(lemma, out meaning!)) return true;
        meaning = string.Empty;
        return false;
    }

    public static string Normalize(string text) => text.Trim().ToLowerInvariant().Replace('’', '\'');

    private static IEnumerable<string> Lemmas(string word)
    {
        if (word.EndsWith("ies", StringComparison.Ordinal) && word.Length > 4) yield return word[..^3] + "y";
        if (word.EndsWith("es", StringComparison.Ordinal) && word.Length > 4) yield return word[..^2];
        if (word.EndsWith('s') && word.Length > 3) yield return word[..^1];
        if (word.EndsWith("ied", StringComparison.Ordinal) && word.Length > 4) yield return word[..^3] + "y";
        if (word.EndsWith("ed", StringComparison.Ordinal) && word.Length > 4)
        {
            yield return word[..^2];
            yield return word[..^1];
        }
        if (word.EndsWith("ing", StringComparison.Ordinal) && word.Length > 5)
        {
            yield return word[..^3];
            yield return word[..^3] + "e";
        }
    }
}
