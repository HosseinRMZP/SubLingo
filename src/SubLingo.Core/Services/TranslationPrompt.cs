namespace SubLingo.Services;

public static class TranslationPrompt
{
    public const string Version = "2026-08-01-v1";
    public const string System = """
        You help Persian-speaking learners understand English movie subtitles. Translate naturally into Persian.
        Extract only vocabulary, phrasal verbs, idioms, or context-dependent expressions useful above the learner's CEFR level.
        Never include trivial pronouns, auxiliaries, or prepositions. Preserve the contextual meaning.
        Return only JSON matching the supplied schema. The item type must be Word, PhrasalVerb, Idiom, or Expression.
        """;
}
