using System.Numerics;
using PKHeX.Core;

namespace UltimateEditor;

// The SV treat encounters have one PID roll and no forced IVs. Each of
// the six consecutive draws uses the low five bits of xoroshiro128+.
// (a + b) mod 32 == 31 iff (a xor b) mod 32 == 31. Those XOR bits are
// affine functions of the initial seed, even though the sum is not.
internal static class Static9SeedSearch
{
    public static bool Supports(EncounterStatic9 encounter) => encounter is
        { FixedBall: Ball.None, IsEgg: false, FlawlessIVCount: 0, IVs.IsSpecified: false,
          Shiny: Shiny.Never, Ability: AbilityPermission.OnlyFirst, Size: 128, Nature: Nature.Random };

    private static uint Projection(ulong seed)
    {
        var rng = new Xoroshiro128Plus(seed);
        // EC, fake trainer ID, PID. Ignore rare rejected draws in the
        // projection only. PKHeX replays the actual draws for every candidate.
        rng.Next();
        rng.Next();
        rng.Next();
        uint bits = 0;
        for (int i = 0; i < 6; i++)
        {
            var (a, b) = rng.GetState();
            bits |= (uint)((a ^ b) & 31) << (5 * i);
            rng.Next();
        }
        return bits;
    }

    public static ulong Apply(EncounterStatic9 encounter, PK9 pk, GenerationSettings settings)
    {
        var ivs = settings.IVs; // HP, Atk, Def, SpA, SpD, Spe, same as encounter draws
        uint mask = 0;
        for (int i = 0; i < ivs.Length; i++)
            if (ivs[i] == 31) mask |= 31u << (5 * i);

        // Binary elimination. Store the input delta that produces each pivot
        // so we can correct the requested bits of an arbitrary random seed.
        Span<uint> pivots = stackalloc uint[30];
        Span<ulong> deltas = stackalloc ulong[30];
        pivots.Clear();
        uint origin = Projection(0);
        for (int i = 0; i < 64; i++)
        {
            ulong delta = 1UL << i;
            uint diff = (Projection(delta) ^ origin) & mask;
            while (diff != 0)
            {
                int bit = BitOperations.TrailingZeroCount(diff);
                if (pivots[bit] == 0)
                {
                    pivots[bit] = diff;
                    deltas[bit] = delta;
                    break;
                }
                diff ^= pivots[bit];
                delta ^= deltas[bit];
            }
        }

        var param = new GenerateParam9(encounter.Species, pk.PersonalInfo.Gender, 0, 1, 0, 0,
            encounter.ScaleType, encounter.Size, encounter.Ability, encounter.Shiny);
        var criteria = settings.Criteria;
        var random = new Xoroshiro128Plus(((ulong)Util.Rand32() << 32) | Util.Rand32());
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed.TotalSeconds < settings.TimeoutSeconds)
        {
            ulong seed = random.Next();
            uint missing = ~Projection(seed) & mask;
            while (missing != 0)
            {
                int bit = BitOperations.TrailingZeroCount(missing);
                if (pivots[bit] == 0)
                    throw new ArgumentException("지정한 V 위치 조합의 SV 시드를 역산할 수 없습니다.");
                missing ^= pivots[bit];
                seed ^= deltas[bit];
            }

            // PKHeX generates every correlated field. Do not edit IVs or PID.
            if (!Encounter9RNG.GenerateData(pk, param, criteria, seed)) continue;
            pk.TeraTypeOriginal = (MoveType)Tera9RNG.GetTeraType(seed, encounter.TeraType, encounter.Species, encounter.Form);
            if (!settings.Matches(pk) || !Encounter9RNG.IsMatch(pk, param, seed)) continue;
            pk.ResetPartyStats();
            return seed;
        }
        throw new TimeoutException("검색 시간 안에 지정 조건을 모두 만족하는 SV 고정 포획 시드를 찾지 못했습니다.");
    }
}
