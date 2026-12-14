using PKHeX.Core;

namespace UltimateEditor;

// These stats are assigned by the encounter script after the RNG draws.
// Keep the same stat order as GenerationSettings, including Speed last.
internal static class Static9Constraints
{
    private static int[] IVs(EncounterStatic9 encounter)
    {
        var iv = encounter.IVs;
        return [iv.HP, iv.ATK, iv.DEF, iv.SPA, iv.SPD, iv.SPE];
    }

    private static string NatureName(Nature nature) => GameInfo.GetStrings("ko").natures[(int)nature];

    public static string Describe(EncounterStatic9 encounter)
    {
        var parts = new List<string>();
        if (encounter.Nature != Nature.Random)
            parts.Add($"성격 {NatureName(encounter.Nature)} 고정");
        if (encounter.IVs.IsSpecified)
            parts.Add($"IV {string.Join("/", IVs(encounter))} 고정");
        else
            parts.Add(encounter.FlawlessIVCount == 0 ? "V 보장 없음" : $"최소 {encounter.FlawlessIVCount}V 보장");
        if (encounter.Shiny == Shiny.Never) parts.Add("이로치 불가");
        return string.Join(" · ", parts);
    }

    public static EncounterCriteria Criteria(EncounterStatic9 encounter, GenerationSettings settings)
    {
        var criteria = settings.Criteria;
        var conflicts = new List<string>();
        if (encounter.Nature != Nature.Random)
        {
            if (settings.Nature >= 0 && settings.Nature != (int)encounter.Nature)
                conflicts.Add($"성격 {NatureName(encounter.Nature)} 고정 (요청 {NatureName((Nature)settings.Nature)})");
            criteria = criteria with { Nature = Nature.Random };
        }
        if (encounter.IVs.IsSpecified)
        {
            string[] stats = ["HP", "공격", "방어", "특공", "특방", "스피드"];
            var fixedIVs = IVs(encounter);
            var requested = settings.IVs;
            for (int i = 0; i < requested.Length; i++)
                if (requested[i] >= 0 && requested[i] != fixedIVs[i])
                    conflicts.Add($"{stats[i]} IV {fixedIVs[i]} 고정 (요청 {requested[i]})");
            criteria = criteria.WithoutIVs();
        }
        else if (settings.IVs.Count(v => v is -1 or 31) < encounter.FlawlessIVCount)
            conflicts.Add($"최소 {encounter.FlawlessIVCount}V 보장 (V가 가능한 항목 부족)");
        int ability = encounter.Ability switch
        {
            AbilityPermission.OnlyFirst => 0, AbilityPermission.OnlySecond => 1,
            AbilityPermission.OnlyHidden => 2, _ => -1,
        };
        if (ability >= 0 && settings.Ability >= 0 && ability != settings.Ability)
            conflicts.Add($"특성 번호 {1 << ability} 고정 (요청 {1 << settings.Ability})");
        if (conflicts.Count > 0)
            throw new ArgumentException(string.Join(", ", conflicts) + ". 해당 항목을 무관으로 바꾸거나 고정값에 맞춰 주세요.");
        // The caller checks the original request against the final PK9.
        return criteria;
    }
}
