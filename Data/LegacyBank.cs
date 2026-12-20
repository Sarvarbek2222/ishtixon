using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

/// <summary>
/// Savollar bazasi almashtirilganda eski javoblar "eski Id + 1 000 000" ko'rinishida qoldirilgan,
/// eski savollar esa Questions_old_bank / Options_old_bank jadvallarida saqlanadi.
/// Bu sinf eski javobni yangi bazadagi AYNAN SHU savolga (matni, variantlari va to'g'ri javobi bir xil, va faqat bitta)
/// bog'laydi. Bazaga hech narsa yozilmaydi. Eski jadvallar bo'lmasa — bo'sh natija.
/// </summary>
public static class LegacyBank
{
    public const int Offset = 1_000_000;
    private const string CacheKey = "legacy-bank-map";

    /// <summary>Kalit — javobdagi eski Id (≥ Offset), qiymat — hozirgi bazadagi savol Id si.</summary>
    public static async Task<IReadOnlyDictionary<int, int>> MapAsync(AppDbContext db, IMemoryCache cache)
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyDictionary<int, int>? map) && map != null) return map;

        var result = new Dictionary<int, int>();
        if (await ExistsAsync(db))
        {
            var current = await SignaturesAsync(db, "Questions", "Options");
            var bySignature = current.GroupBy(x => x.Value).Where(g => g.Count() == 1)
                .ToDictionary(g => g.Key, g => g.First().Key);
            foreach (var (oldId, signature) in await SignaturesAsync(db, "Questions_old_bank", "Options_old_bank"))
                if (bySignature.TryGetValue(signature, out var newId))
                    result[oldId + Offset] = newId;
        }
        cache.Set(CacheKey, (IReadOnlyDictionary<int, int>)result, TimeSpan.FromMinutes(10));
        return result;
    }

    /// <summary>Eski urinish tafsiloti uchun: eski bazadagi savollar (variantlari bilan), javobdagi Id bo'yicha.</summary>
    public static async Task<List<Question>> QuestionsAsync(AppDbContext db, IEnumerable<int> answerIds)
    {
        var ids = answerIds.Where(i => i >= Offset).Select(i => i - Offset).Distinct().ToList();
        if (ids.Count == 0 || !await ExistsAsync(db)) return new();
        var list = string.Join(",", ids); // faqat int qiymatlar

        var questions = new Dictionary<int, Question>();
        await ReadAsync(db, $"SELECT Id, QuestionUZ, QuestionRU, QuestionUZK, Topic FROM Questions_old_bank WHERE Id IN ({list})", r =>
            questions[r.GetInt32(0)] = new Question
            {
                Id = r.GetInt32(0) + Offset,
                QuestionUZ = Text(r, 1) ?? "",
                QuestionRU = Text(r, 2),
                QuestionUZK = Text(r, 3),
                Topic = Text(r, 4),
                Options = new List<Option>(),
            });
        await ReadAsync(db, $"SELECT Id, QuestionId, OptionUZ, OptionRU, OptionUZK, IsCorrect FROM Options_old_bank WHERE QuestionId IN ({list})", r =>
        {
            if (questions.TryGetValue(r.GetInt32(1), out var q))
                q.Options.Add(new Option
                {
                    Id = r.GetInt32(0),
                    QuestionId = q.Id,
                    OptionUZ = Text(r, 2) ?? "",
                    OptionRU = Text(r, 3),
                    OptionUZK = Text(r, 4),
                    IsCorrect = Convert.ToBoolean(r.GetValue(5)),
                });
        });
        return questions.Values.ToList();
    }

    private static string? Text(DbDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static async Task<bool> ExistsAsync(AppDbContext db)
    {
        long count = 0;
        await ReadAsync(db, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('Questions_old_bank', 'Options_old_bank')",
            r => count = Convert.ToInt64(r.GetValue(0)));
        return count == 2;
    }

    /// <summary>Savol Id → imzo: matn + (variant matni, to'g'riligi) lar, tartibdan qat'i nazar.</summary>
    private static async Task<Dictionary<int, string>> SignaturesAsync(AppDbContext db, string questions, string options)
    {
        var parts = new Dictionary<int, (string Text, List<string> Options)>();
        await ReadAsync(db, $"SELECT q.Id, q.QuestionUZ, o.OptionUZ, o.IsCorrect FROM `{questions}` q JOIN `{options}` o ON o.QuestionId = q.Id", r =>
        {
            var id = r.GetInt32(0);
            if (!parts.TryGetValue(id, out var p)) parts[id] = p = ((Text(r, 1) ?? "").Trim(), new List<string>());
            p.Options.Add((Text(r, 2) ?? "").Trim() + (Convert.ToBoolean(r.GetValue(3)) ? "\u00011" : "\u00010"));
        });
        return parts.ToDictionary(x => x.Key, x => x.Value.Text + "\u0002" + string.Join("\u0002", x.Value.Options.OrderBy(o => o, StringComparer.Ordinal)));
    }

    private static async Task ReadAsync(AppDbContext db, string sql, Action<DbDataReader> row)
    {
        var conn = db.Database.GetDbConnection();
        var opened = conn.State != ConnectionState.Open;
        if (opened) await db.Database.OpenConnectionAsync();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) row(reader);
        }
        finally
        {
            if (opened) await db.Database.CloseConnectionAsync();
        }
    }
}
