using PKHeX.Core;

namespace UltimateEditor;

internal static class BoxSlotScanner
{
    public static IReadOnlyList<int> Find(SaveFile save, int startBox)
    {
        if (save.BoxCount <= 0 || save.BoxSlotCount <= 0) throw new InvalidOperationException("박스 저장 공간이 없습니다.");
        if ((uint)startBox >= save.BoxCount) throw new ArgumentOutOfRangeException(nameof(startBox));

        // Offsets are relative to each format's own box buffer.
        ReadOnlySpan<byte> storage = save switch
        {
            SAV5 or SAV6 or SAV7 or SAV7b or SAV8BS => save.Data,
            SAV8SWSH swsh => swsh.BoxInfo.Data,
            SAV8LA pla => pla.BoxInfo.Data,
            SAV9SV sv => sv.BoxInfo.Data,
            SAV9ZA za => za.BoxInfo.Data,
            _ => default,
        };
        var result = new List<int>();
        if (storage.IsEmpty)
        {
            // The older games keep unpacked boxes in separate buffers.
            var blank = save.BlankPKM;
            // SAV1 normalizes the box level to 1 even when deleting a slot.
            if (blank is PK1 gb) gb.Stat_LevelBox = gb.CurrentLevel;
            for (int i = save.NextOpenBoxSlot(); i >= 0; i = save.NextOpenBoxSlot(i))
                if (!Protected(save, i) && IsLegacyBlank(save.GetBoxSlotAtIndex(i), blank))
                    result.Add(i);
            if (startBox == 0) return result;
            int start = startBox * save.BoxSlotCount;
            return result.Where(i => i >= start).Concat(result.Where(i => i < start)).ToArray();
        }

        var patterns = BlankPayloads(save);
        // ZA has a separate 0x40-byte footer, even for empty slots. PLA
        // pastures only store the 360-byte body. Never span adjacent slots.
        int size = patterns[0].Length;
        for (int i = 0; i < save.SlotCount; i++)
        {
            int index = (startBox * save.BoxSlotCount + i) % save.SlotCount;
            if (Protected(save, index)) continue;
            var raw = storage.Slice(save.GetBoxSlotOffset(index), size);
            if (IsBlank(raw, patterns)) result.Add(index);
        }
        return result;
    }

    private static bool Protected(SaveFile save, int index) =>
        save.IsBoxSlotLocked(index) || save.IsBoxSlotOverwriteProtected(index);

    private static bool IsLegacyBlank(PKM pk, PKM blank)
    {
        if (pk.Species != 0 || pk.IsEgg) return false;
        if (pk is PK1 or PK2)
        {
            // The GB list size includes the header and two separate names.
            return ZeroOrEqual(pk.Data, blank.Data) &&
                   ZeroOrEqual(pk.NicknameTrash, blank.NicknameTrash) &&
                   ZeroOrEqual(pk.OriginalTrainerTrash, blank.OriginalTrainerTrash);
        }
        return ZeroOrEqual(pk.Data[..pk.SIZE_STORED], blank.Data[..blank.SIZE_STORED]);
    }

    private static bool ZeroOrEqual(ReadOnlySpan<byte> data, ReadOnlySpan<byte> blank) =>
        data.IndexOfAnyExcept((byte)0) < 0 || data.SequenceEqual(blank);

    private static bool IsBlank(ReadOnlySpan<byte> raw, List<byte[]> patterns)
    {
        if (raw.IndexOfAnyExcept((byte)0) < 0) return true;
        foreach (var pattern in patterns)
            if (raw.SequenceEqual(pattern)) return true;
        return false;
    }

    private static byte[] Encode(PKM pk, bool verbatim = false)
    {
        bool party = pk is PB7 or PK8 or PB8 or PK9 or PA9;
        var bytes = new byte[party ? pk.SIZE_PARTY : pk.SIZE_STORED];
        if (!verbatim) pk.RefreshChecksum();
        if (party) pk.WriteEncryptedDataPartyRaw(bytes);
        else pk.WriteEncryptedDataStoredRaw(bytes);
        return bytes;
    }

    // Compare complete, known records. Species 0, an egg name,
    // or a plausible header on its own must never authorize overwriting data.
    private static List<byte[]> BlankPayloads(SaveFile save)
    {
        var pk = save.BlankPKM;
        // 26.12.02 can write BlankPKM verbatim or refresh its checksum first.
        // Accept only the exact blank for each path, never arbitrary bad checksums.
        var patterns = new List<byte[]> { Encode(pk, verbatim: true), Encode(pk) };
        pk.Data.Clear();
        if (pk is PK8 or PA8 or PB8 or PK9 or PA9)
            patterns.Add(Encode(pk)); // encrypted zero, without constructor defaults

        switch (pk)
        {
            case PB8:
                // BDSP also has empty records with only the body encrypted
                // and a completely zero-filled party tail.
                var bodyOnly = new byte[pk.SIZE_PARTY];
                pk.WriteEncryptedDataStored(bodyOnly.AsSpan(0, pk.SIZE_STORED));
                patterns.Add(bodyOnly);
                return patterns;
            case PK5:
                pk.Gender = 2;
                break;
            case PK6 or PK7:
                var origin = (IRegionOrigin)pk;
                ((IRegionOriginReadOnly)save).CopyRegionOrigin(origin);
                pk.Language = save.Language;
                pk.Nickname = SpeciesName.GetSpeciesNameGeneration(0, pk.Language, pk.Format);
                patterns.Add(Encode(pk));
                // Some 3DS saves retain initialized Japanese slots alongside
                // their local ones. Match that exact regional template too.
                pk.Data.Clear();
                pk.Language = (int)LanguageID.Japanese;
                pk.Nickname = SpeciesName.GetSpeciesNameGeneration(0, pk.Language, pk.Format);
                origin.SetRegionOrigin(new GeoRegion3DS(0, 1, 2));
                break;
            case PK8 or PA8:
                pk.Language = save.Language;
                pk.Nickname = SpeciesName.GetSpeciesNameGeneration(0, pk.Language, 8);
                pk.ResetPartyStats();
                break;
            case PK9 sv:
                sv.TeraTypeOriginal = sv.TeraTypeOverride = (MoveType)TeraTypeUtil.OverrideNone;
                sv.ResetPartyStats();
                break;
            case PA9 or PB7:
                pk.ResetPartyStats();
                break;
            default:
                return patterns;
        }
        patterns.Add(Encode(pk));
        return patterns;
    }
}
