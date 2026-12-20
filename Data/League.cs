/// <summary>
/// Haftalik guruhlar (oxirgi 7 kun): ishlagan savollari soni va to'g'ri javoblar ulushiga qarab —
/// "Yaxshi o'zlashtirayotganlar", "O'rtacha", "Sharmandalar doskasi" (kam ishlagan yoki ko'p xato qilgan).
/// Qoida AvtoPravaSam dasturidagi bilan bir xil. Nofaol (kira olmaydigan) hisoblar ro'yxatga kirmaydi.
/// </summary>
public static class League
{
    /// <summary>Haftalik me'yor: kuniga shuncha savol (to'liq hafta — 140 ta).</summary>
    public const int DailyTarget = 20;

    public const string Good = "good", Average = "average", Shame = "shame";

    public static LeagueData Build(IEnumerable<UserStats> students, Dictionary<int, (int Answered, int Correct)> week, DateTime now)
    {
        var rows = new List<LeagueRow>();
        foreach (var s in students.Where(s => s.User.IsActive))
        {
            var (a7, c7) = week.GetValueOrDefault(s.User.Id);
            // Yangi qo'shilgan o'quvchidan to'liq haftalik me'yor talab qilinmaydi
            var days = Math.Clamp((now - s.User.CreatedAt).TotalDays, 1, 7);
            var target = (int)Math.Round(DailyTarget * days);
            var acc = a7 > 0 ? (double)c7 / a7 : 0;

            string tier, reason;
            if (a7 < target * 0.25) { tier = Shame; reason = "few"; }
            else if (acc < 0.6) { tier = Shame; reason = "errors"; }
            else if (a7 >= target * 0.75 && acc >= 0.85) { tier = Good; reason = "good"; }
            else { tier = Average; reason = a7 < target * 0.75 ? "moreVolume" : "moreAccuracy"; }

            var score = (int)Math.Round(100 * acc * Math.Min(1, (double)a7 / Math.Max(1, target)));
            rows.Add(new LeagueRow(s.User.Id, s.User.FullName ?? s.User.Username, a7,
                (int)Math.Round(acc * 100), target, score, tier, reason));
        }
        return new LeagueData(rows);
    }
}

/// <param name="Week">Oxirgi 7 kunda ishlangan savollar.</param>
/// <param name="WeekAccuracy">Oxirgi 7 kundagi to'g'ri javoblar foizi.</param>
/// <param name="Target">Haftalik me'yor (yangi o'quvchi uchun kamroq).</param>
/// <param name="WeekScore">Hafta bahosi 0–100: to'g'rilik × me'yor bajarilishi.</param>
/// <param name="Reason">Guruh sababi: few, errors, good, moreVolume, moreAccuracy.</param>
public record LeagueRow(int UserId, string Name, int Week, int WeekAccuracy, int Target, int WeekScore, string Tier, string Reason);

public record LeagueData(List<LeagueRow> Rows)
{
    /// <summary>Guruh a'zolari: haftalik bahosi bo'yicha (sharmandalar — eng yomoni yuqorida).</summary>
    public List<LeagueRow> Tier(string tier) => tier == League.Shame
        ? Rows.Where(r => r.Tier == tier).OrderBy(r => r.WeekScore).ThenBy(r => r.Week).ThenBy(r => r.Name).ToList()
        : Rows.Where(r => r.Tier == tier).OrderByDescending(r => r.WeekScore).ThenByDescending(r => r.Week).ThenBy(r => r.Name).ToList();
}
