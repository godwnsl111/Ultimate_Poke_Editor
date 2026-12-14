using PKHeX.Core;
using UltimateEditor;

static class SwitchSlotTests
{
    static void Check(bool value, string message)
    { if (!value) throw new Exception(message); Console.WriteLine("PASS SWITCH SLOTS: " + message); }

    static SaveFile Parse(GameVersion version, byte[] data) => version switch
    {
        GameVersion.SW or GameVersion.SH => new SAV8SWSH(data),
        GameVersion.PLA => new SAV8LA(data),
        GameVersion.SL or GameVersion.VL => new SAV9SV(data),
        GameVersion.ZA => new SAV9ZA(data),
        _ => throw new ArgumentOutOfRangeException(nameof(version)),
    };

    static Span<byte> Storage(SaveFile save) => save switch
    {
        SAV8SWSH swsh => swsh.BoxInfo.Data,
        SAV8LA pla => pla.BoxInfo.Data,
        SAV9SV sv => sv.BoxInfo.Data,
        SAV9ZA za => za.BoxInfo.Data,
        _ => throw new ArgumentOutOfRangeException(nameof(save)),
    };

    public static void RunSave(string path)
    {
        var file = File.ReadAllBytes(path);
        var source = SaveUtil.GetSaveFile(file.ToArray());
        if (source is not (SAV8SWSH or SAV8LA or SAV9SV or SAV9ZA)) throw new InvalidDataException("Unsupported Switch save");
        var work = InjectionPlan.CloneSave(source);
        var empty = InjectionPlan.EmptySlots(work, 0);
        int visible = Enumerable.Range(0, source.SlotCount).Count(i => !source.IsBoxSlotLocked(i) &&
            !source.IsBoxSlotOverwriteProtected(i) && source.GetBoxSlotAtIndex(i) is { Species: 0, IsEgg: false });
        Check(empty.Count > 0 && empty.Count == visible, $"{work.Version} usable slots {empty.Count}/{visible} visible empty");
        var before = InjectionPlan.Fingerprint(work);
        var catalog = EncounterCatalog.Build(work.Version).Selected;
        int[] gifts = source switch { SAV9SV => [906, 909, 912], SAV9ZA => [1, 4, 7], SAV8LA => [155], _ => [810] };
        var routes = gifts.Take(empty.Count).Select(id => catalog.First(r => r.Species == id && r.Kind == RouteKind.Gift)).ToList();
        if (source is SAV8LA && empty.Count > 1)
            routes.Add(catalog.First(r => r.Species == 399 && r.Kind == RouteKind.Wild));
        var plan = InjectionPlan.Prepare(work, work.Version, routes, new Dictionary<GameVersion, TrainerProfile>(), 0);
        Check(before.SequenceEqual(InjectionPlan.Fingerprint(work)), "preview leaves clone untouched");
        plan.Commit(work);
        var parsed = SaveUtil.GetSaveFile(work.Write().ToArray()) ?? throw new InvalidDataException("Reparse failed");
        for (int i = 0; i < routes.Count; i++)
        {
            var pk = parsed.GetBoxSlotAtIndex(empty[i]);
            Check(pk.Species == routes[i].Species && new LegalityAnalysis(pk).Valid, $"{routes[i].Kind} survives commit and reparse");
        }
        Check(InjectionPlan.EmptySlots(parsed, 0).SequenceEqual(empty.Skip(routes.Count)), "only requested slots consumed");
        for (int i = 0; i < source.SlotCount; i++)
        {
            int offset = source.GetBoxSlotOffset(i);
            if (!empty.Take(routes.Count).Contains(i) && !Storage(source).Slice(offset, source.SIZE_BOXSLOT).SequenceEqual(Storage(parsed).Slice(offset, source.SIZE_BOXSLOT)))
                throw new Exception($"Unexpected change at slot {i}");
        }
        if (source is SAV9SV or SAV9ZA && empty.Count > routes.Count)
        {
            var second = InjectionPlan.Prepare(parsed, parsed.Version, [routes[0]], new Dictionary<GameVersion, TrainerProfile>(), 0);
            second.Commit(parsed);
            Check(InjectionPlan.EmptySlots(parsed, 0).SequenceEqual(empty.Skip(routes.Count + 1)), "next batch after reopening");
            second.Undo(parsed);
            Check(InjectionPlan.EmptySlots(parsed, 0).SequenceEqual(empty.Skip(routes.Count)), "second batch undo");
        }
        plan.Undo(work);
        Check(before.SequenceEqual(InjectionPlan.Fingerprint(work)) && file.SequenceEqual(File.ReadAllBytes(path)),
            "untouched slots preserved, undo restores clone, original file unchanged");
    }

    public static void Run(params GameVersion[] versions)
    {
        foreach (var version in versions)
        {
            var language = version is GameVersion.SW or GameVersion.SH or GameVersion.PLA ? LanguageID.Korean : LanguageID.English;
            var fixture = BlankSaveFile.Get(version, "TEST", language);
            // BlankBlocks contains size-only (None) entries, not serializable
            // game block types. Give those synthetic blocks explicit types.
            var blocks = ((ISCBlockArray)fixture).AllBlocks.Select(b => b.Type != SCTypeCode.None ? b.Clone() :
                (SCBlock)Activator.CreateInstance(typeof(SCBlock), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, new object[] { b.Key, b.Data.Length == 0 ? SCTypeCode.Bool1 : SCTypeCode.Object, new Memory<byte>(b.Data.ToArray()) }, null)!).ToArray();
            var fixtureData = SwishCrypto.Encrypt(blocks);
            SaveFile save = Parse(version, fixtureData);
            Span<byte> storage = Storage(save);
            storage.Clear();
            if (version == GameVersion.ZA)
            {
                for (int i = 0; i < save.SlotCount; i++)
                    storage[save.GetBoxSlotOffset(i) + save.SIZE_PARTY] = 1;
                storage[save.GetBoxSlotOffset(0) + save.SIZE_BOXSLOT - 1] = 0xA5;
                storage[save.GetBoxSlotOffset(1) + save.SIZE_BOXSLOT - 1] = 0xA5;
            }
            var available = Enumerable.Range(0, save.SlotCount).Where(i => !save.IsBoxSlotLocked(i) && !save.IsBoxSlotOverwriteProtected(i)).ToArray();
            var slots = InjectionPlan.EmptySlots(save, 0);
            Check(available.Length > 0 && slots.SequenceEqual(available), $"{version} raw-zero slots excluding protected: {slots.Count}/{available.Length}");
            if (save is SAV8SWSH)
            {
                // Recreate the initialized slots observed in a Korean Shield save.
                var initialized = new PK8(new byte[save.SIZE_PARTY])
                {
                    Nickname = "알", Language = save.Language, Stat_Level = 1, Stat_HPCurrent = 11, Stat_HPMax = 11,
                    Stat_ATK = 5, Stat_DEF = 5, Stat_SPE = 5, Stat_SPA = 5, Stat_SPD = 5,
                };
                for (int i = 0; i < save.SlotCount; i++)
                    initialized.WriteEncryptedDataParty(storage.Slice(save.GetBoxSlotOffset(i), save.SIZE_PARTY));
                Check(initialized.Checksum == 50527 && InjectionPlan.EmptySlots(save, 0).SequenceEqual(available),
                    version + " localized blanks recognized except team-protected slots");
                initialized.IsEgg = true;
                initialized.WriteEncryptedDataParty(storage.Slice(save.GetBoxSlotOffset(1), save.SIZE_PARTY));
                initialized.IsEgg = false;
                initialized.PID = 1;
                initialized.WriteEncryptedDataParty(storage.Slice(save.GetBoxSlotOffset(2), save.SIZE_PARTY));
                storage[save.GetBoxSlotOffset(3) + save.SIZE_PARTY - 1] ^= 1;
                Check(InjectionPlan.EmptySlots(save, 0).SequenceEqual(available.Except([1, 2, 3])),
                    version + " localized records with egg flag, PID or unexpected party data preserved");
                foreach (int index in available)
                    save.SetBoxSlotAtIndex(save.BlankPKM, index, EntityImportSettings.None);
                var written = InjectionPlan.EmptySlots(InjectionPlan.CloneSave(save), 0);
                Check(written.SequenceEqual(available), $"{version} PKHeX-written blanks after clone: {written.Count}/{available.Length}");
                storage.Clear();
                PokeCrypto.Encrypt8(storage.Slice(save.GetBoxSlotOffset(5), save.SIZE_PARTY));
                Check(InjectionPlan.EmptySlots(save, 0).Contains(5), version + " encrypted zero-filled PK8 recognized");
            }
            if (save is SAV8LA)
            {
                // Two exact blank encodings observed together in Korean PLA pastures.
                var initialized = new PA8(new byte[save.SIZE_PARTY]) { Nickname = "알", Language = save.Language, Stat_HPCurrent = 1 };
                initialized.RefreshChecksum();
                for (int i = 0; i < save.SlotCount; i++)
                    save.SetBoxSlotAtIndex(i % 2 == 0 ? save.BlankPKM : initialized, i, EntityImportSettings.None);
                Check(initialized.Checksum == 50517 && InjectionPlan.EmptySlots(InjectionPlan.CloneSave(save), 0).SequenceEqual(available),
                    "PLA mixed localized and PKHeX blanks including the last pasture slot");
                initialized.PID = 1;
                save.SetBoxSlotAtIndex(initialized, 1, EntityImportSettings.None);
                Check(!InjectionPlan.EmptySlots(save, 0).Contains(1), "PLA nonzero PID preserved even with species zero");
                storage.Clear();
                PokeCrypto.Encrypt8A(storage.Slice(save.GetBoxSlotOffset(5), save.SIZE_STORED));
                Check(InjectionPlan.EmptySlots(save, 0).Contains(5), "PLA encrypted zero-filled body recognized");
            }
            save.SetBoxSlotAtIndex(save.BlankPKM, 1, EntityImportSettings.None);
            Check(InjectionPlan.EmptySlots(save, 0).Contains(1), version + " encrypted blank record recognized");
            storage[save.GetBoxSlotOffset(2) + Math.Min(save.SIZE_BOXSLOT, save.SIZE_PARTY) - 1] = 1;
            Check(!InjectionPlan.EmptySlots(save, 0).Contains(2), version + " unexplained bytes preserved");
            var existing = save.BlankPKM;
            existing.Species = 25; existing.EncryptionConstant = 0x12345678; existing.RefreshChecksum();
            save.SetBoxSlotAtIndex(existing, 3, EntityImportSettings.None);
            Check(!InjectionPlan.EmptySlots(save, 0).Contains(3), version + " occupied record preserved");
            existing.IsEgg = true;
            existing.RefreshChecksum();
            save.SetBoxSlotAtIndex(existing, 4, EntityImportSettings.None);
            Check(!InjectionPlan.EmptySlots(save, 0).Contains(4), version + " egg preserved");
            var tail = InjectionPlan.EmptySlots(save, save.BoxCount - 1);
            Check(tail[0] / save.BoxSlotCount == save.BoxCount - 1 && tail.Contains(1), version + " box scan wraps correctly");

            var before = InjectionPlan.Fingerprint(save);
            var route = EncounterCatalog.Build(version).Selected.First(r => r.Kind == RouteKind.Gift && r.Form == 0);
            var pk = EncounterCatalog.GetTemplate(route).ConvertToPKM(new SimpleTrainerInfo(save, version));
            pk.RefreshChecksum();
            Check(new LegalityAnalysis(pk).Valid, version + " generated entity is legal");
            var clone = InjectionPlan.CloneSave(save);
            int destination = InjectionPlan.EmptySlots(clone, 0)[0];
            clone.SetBoxSlotAtIndex(pk, destination, EntityImportSettings.None);
            if (version == GameVersion.ZA)
            {
                ReadOnlySpan<byte> updated = ((SAV9ZA)clone).BoxInfo.Data;
                int footer = save.GetBoxSlotOffset(destination) + save.SIZE_PARTY;
                Check(storage.Slice(footer, save.SIZE_BOXSLOT - save.SIZE_PARTY).SequenceEqual(updated.Slice(footer, save.SIZE_BOXSLOT - save.SIZE_PARTY)),
                    "ZA insertion preserves destination slot footer metadata");
            }
            // Blank SC fixtures omit optional blocks that SaveUtil's real-save
            // length detector expects; reparse them with their concrete format.
            var bytes = clone.Write().ToArray();
            SaveFile parsed = Parse(version, bytes);
            Check(parsed.GetBoxSlotAtIndex(destination).Species == pk.Species && new LegalityAnalysis(parsed.GetBoxSlotAtIndex(destination)).Valid,
                version + " generated entity survives serialized box roundtrip");
            ReadOnlySpan<byte> after = Storage(parsed);
            for (int i = 0; i < save.SlotCount; i++)
                if (i != destination && !storage.Slice(save.GetBoxSlotOffset(i), save.SIZE_BOXSLOT).SequenceEqual(after.Slice(save.GetBoxSlotOffset(i), save.SIZE_BOXSLOT)))
                    throw new Exception(version + " untouched slot changed");
            Check(before.SequenceEqual(InjectionPlan.Fingerprint(save)), version + " all untouched slots and live input preserved");
            storage.Fill(1);
            Check(InjectionPlan.EmptySlots(save, 0).Count == 0, version + " full or corrupt records never treated as empty");
        }
    }
}
