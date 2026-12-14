using PKHeX.Core;
using UltimateEditor;
using System.Security.Cryptography;

static class SlotAudit
{
    public static void Run(IEnumerable<string> files)
    {
        int failures = 0, copies = 0;
        var seen = new HashSet<string>();
        foreach (var version in GameProfile.Supported)
        {
            try
            {
                var save = BlankSaveFile.Get(version, "TEST", version == GameVersion.BU ? LanguageID.Japanese : LanguageID.English);
                CheckSlots(save);
                CheckInitialized(save);
                Console.WriteLine($"PASS synthetic {version} {save.SlotCount} slots");
            }
            catch (Exception ex) { Console.WriteLine($"FAIL synthetic {version}: {ex.Message}"); failures++; }
        }
        foreach (var path in files)
        {
            string label = Path.GetFileName(path);
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (!seen.Add(Convert.ToHexString(SHA256.HashData(bytes)))) { copies++; continue; }
                var source = SaveUtil.GetSaveFile(bytes.ToArray()) ?? throw new InvalidDataException("unrecognized save");
                var work = InjectionPlan.CloneSave(source);
                int count = CheckSlots(work);
                if (count != 0 && source is SAV9SV or SAV9ZA or SAV8SWSH or SAV8LA)
                    SwitchSlotTests.RunSave(path);
                Require(bytes.SequenceEqual(File.ReadAllBytes(path)), "source file changed");
                Console.WriteLine($"PASS file {label} {source.Version} usable={count}/{source.SlotCount}");
            }
            catch (Exception ex) { Console.WriteLine($"FAIL file {label}: {ex.Message}"); failures++; }
        }
        Console.WriteLine($"Slot audit: {GameProfile.Supported.Length} synthetic versions, {seen.Count} distinct files, {copies} identical copies, {failures} failures");
        if (failures != 0) Environment.ExitCode = 1;
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    // The independent reference is the list visible as vacant and unprotected
    // in PKHeX. A mismatch warrants investigation, never automatic reuse.
    private static int CheckSlots(SaveFile save)
    {
        var expected = Enumerable.Range(0, save.SlotCount).Where(i =>
            !save.IsBoxSlotLocked(i) && !save.IsBoxSlotOverwriteProtected(i) &&
            save.GetBoxSlotAtIndex(i) is { Species: 0, IsEgg: false }).ToArray();
        var slots = InjectionPlan.EmptySlots(save, 0);
        Require(slots.SequenceEqual(expected), $"usable={slots.Count}, visible={expected.Length}, unexpected={slots.Except(expected).Count()}");
        var lastBox = save.BoxCount - 1;
        var tail = expected.Where(i => i / save.BoxSlotCount == lastBox);
        var rest = expected.Where(i => i / save.BoxSlotCount != lastBox);
        Require(InjectionPlan.EmptySlots(save, lastBox).SequenceEqual(tail.Concat(rest)), "box wrap changed list");
        Require(InjectionPlan.EmptySlots(save, 0).SequenceEqual(expected), "repeated scan changed list");
        if (expected.Length == 0) return 0;
        // The caller passes a disposable fixture or an independent clone.
        int index = expected[0];
        var pk = save.BlankPKM;
        pk.Species = 25;
        save.SetBoxSlotAtIndex(pk, index, EntityImportSettings.None);
        Require(InjectionPlan.EmptySlots(save, 0).SequenceEqual(expected.Skip(1)), "occupied slot or adjacent slot changed");
        if (save.Generation >= 2)
        {
            pk.IsEgg = true;
            save.SetBoxSlotAtIndex(pk, index, EntityImportSettings.None);
            Require(!InjectionPlan.EmptySlots(save, 0).Contains(index), "egg reported empty");
        }
        save.SetBoxSlotAtIndex(save.BlankPKM, index, EntityImportSettings.None);
        Require(InjectionPlan.EmptySlots(save, 0).SequenceEqual(expected), "PKHeX deletion did not restore empty slot");
        save.SetBoxSlotAtIndex(save.BlankPKM, index, EntityImportSettings.SlotTransition);
        Require(InjectionPlan.EmptySlots(save, 0).SequenceEqual(expected), "conditioned deletion did not restore empty slot");
        return expected.Length;
    }

    private static void CheckInitialized(SaveFile save)
    {
        if (save.Generation < 5) return;
        var pk = save.BlankPKM;
        pk.Data.Clear();
        switch (pk)
        {
            case PK5: pk.Gender = 2; break;
            case PK6 or PK7:
                ((IRegionOriginReadOnly)save).CopyRegionOrigin((IRegionOrigin)pk);
                pk.Language = 2;
                pk.Nickname = "Egg";
                break;
            case PK9 or PA9:
                if (pk is PK9 sv) sv.TeraTypeOriginal = sv.TeraTypeOverride = (MoveType)19;
                pk.Stat_Level = 1;
                pk.Stat_HPCurrent = pk.Stat_HPMax = 11;
                pk.Stat_ATK = pk.Stat_DEF = pk.Stat_SPE = pk.Stat_SPA = pk.Stat_SPD = 5;
                break;
            case PB8:
                var data = save.Data.Slice(save.GetBoxSlotOffset(2), save.SIZE_BOXSLOT);
                data.Clear();
                pk.WriteEncryptedDataStored(data[..pk.SIZE_STORED]);
                Require(InjectionPlan.EmptySlots(save, 0).Contains(2), "body-only blank");
                data[^1] = 1;
                Require(!InjectionPlan.EmptySlots(save, 0).Contains(2), "unexpected party tail accepted");
                return;
            default: return; // Other Switch variants covered by SwitchSlotTests.
        }
        pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, 2, EntityImportSettings.Verbatim);
        Require(InjectionPlan.EmptySlots(save, 0).Contains(2), "initialized blank missed");
        pk.PID = 1;
        pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, 2, EntityImportSettings.None);
        Require(!InjectionPlan.EmptySlots(save, 0).Contains(2), "unexpected PID accepted");
    }
}
