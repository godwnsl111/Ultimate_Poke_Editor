using PKHeX.Core;
using UltimateEditor;

static class Static9SeedTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("PASS SV STATIC: " + message);
    }

    static bool Replay(EncounterStatic9 encounter, PK9 pk, ulong seed)
    {
        var param = new GenerateParam9(pk.Species, pk.PersonalInfo.Gender, 0, 1, 0, 0,
            SizeType9.VALUE, 128, AbilityPermission.OnlyFirst, Shiny.Never);
        return Encounter9RNG.IsMatch(pk, param, seed) &&
            (byte)pk.TeraTypeOriginal == Tera9RNG.GetTeraType(seed, encounter.TeraType, pk.Species, pk.Form) &&
            !pk.IsShiny && pk.AbilityNumber == 1 && new LegalityAnalysis(pk).Valid;
    }

    private static Route[] Scripted(GameVersion version) => EncounterCatalog.Build(version).Selected
        .Where(r => r.Method == nameof(EncounterStatic9) && r.Species is 1024 or 1025).ToArray();

    private static bool MatchesScript(PKM pk) => !pk.IsShiny && pk.AbilityNumber == 1 &&
        new LegalityAnalysis(pk).Valid && pk.Species switch
        {
            1024 => pk.Nature == Nature.Hardy && pk.Gender == 0 && pk.MetLevel == 85 &&
                pk.IV_ATK == 15 && new[] { pk.IV_HP, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE }.All(iv => iv == 31),
            1025 => pk.Nature == Nature.Timid && pk.Gender == 2 && pk.MetLevel == 88 && pk.FlawlessIVCount >= 3,
            _ => false,
        };

    private static void CheckScripted(TrainerProfile trainer, GameVersion version)
    {
        var pair = Scripted(version);
        Check(pair.Length == 2, $"{version} both scripted encounters selected");
        foreach (var route in pair)
        {
            var encounter = (EncounterStatic9)EncounterCatalog.GetTemplate(route);
            var matching = new GenerationSettings(Nature: (int)encounter.Nature, HP: 31, Defense: 31, Speed: 31);
            foreach (var settings in new[] { new GenerationSettings(), matching })
            {
                var result = GenerationEngine.Generate(new(route, trainer, settings));
                var pk = new PK9(Convert.FromBase64String(result.Data));
                Check(settings.Matches(pk) && MatchesScript(pk), $"{version} {route.Species} scripted stats, filters={settings.IsSpecified}");
            }
            string conflict = "";
            try { GenerationEngine.Generate(new(route, trainer, new GenerationSettings(Nature: 3, Attack: 31))); }
            catch (ArgumentException ex) { conflict = ex.Message; }
            Check(conflict.Contains("고집") && (route.Species == 1024
                ? conflict.Contains("노력") && conflict.Contains("공격 IV 15") : conflict.Contains("겁쟁이")),
                $"{version} {route.Species} fixed stat conflict explained");
        }
    }

    private static void CheckPreview(SAV9SV save)
    {
        var pair = Scripted(save.Version);
        var snapshot = InjectionPlan.CloneSave(save);
        var options = pair.ToDictionary(r => r.Id, _ => new GenerationSettings());
        InjectionPlan Prepare(bool initial = false) => InjectionPlan.Prepare(save, save.Version, pair,
            new Dictionary<GameVersion, TrainerProfile>(), 0, snapshot: snapshot, generationSettings: options,
            allowUndatedPreview: initial, continueOnFailure: true);
        var session = new PreviewSearchSession(Prepare(true));
        Check(session.Confirm(options).Slots.Count == 2, $"{save.Version} initial preview with no filters");
        var date = new DateOnly(2025, 1, 12);
        var tera = pair.Single(r => r.Species == 1024);
        options[tera.Id] = new GenerationSettings(Attack: 31, MetDate: date);
        session.Accept(Prepare(), options);
        Check(session.Plan.Failures.Single().Message.Contains("공격 IV 15") &&
            session.Plan.Slots.Single().Pokemon.Species == 1025, "fixed attack conflict isolated");
        foreach (var r in pair) options[r.Id] = new GenerationSettings(MetDate: date);
        session.Accept(Prepare(), options);
        var plan = session.Confirm(options);
        plan.Commit(save);
        var parsed = SaveUtil.GetSaveFile(save.Write().ToArray())!;
        var stored = plan.Slots.Select(slot => parsed.GetBoxSlotAtIndex(slot.Box, slot.Slot)).ToArray();
        Check(stored.Length == 2 && stored.All(pk => MatchesScript(pk) && pk.ID32 == save.ID32 && pk.MetDate == date),
            $"{save.Version} both scripted captures after reset, common date and serialization");
        plan.Undo(save);
    }

    public static void Run(IEnumerable<string> paths)
    {
        var four = new GenerationSettings(HP: 31, Attack: 31, Defense: 31, Speed: 31);
        var five = four with { SpDefense = 31, Nature = 3 };
        var six = five with { SpAttack = 31, Gender = 1, Ability = 0 };
        foreach (var version in new[] { GameVersion.SL, GameVersion.VL })
        {
            var routes = EncounterCatalog.Build(version).Selected.Where(r => r.Method == nameof(EncounterStatic9) &&
                Static9SeedSearch.Supports((EncounterStatic9)EncounterCatalog.GetTemplate(r))).ToArray();
            Check(routes.Length == 25 && routes.Any(r => r.Species == 891), $"{version} 25 treat encounters including Kubfu");
            var trainer = new TrainerProfile(version.ToString(), "TEST", 12345, 54321, 0, 2);
            CheckScripted(trainer, version);
            foreach (var route in routes)
            {
                var result = GenerationEngine.Generate(new(route, trainer, five));
                var pk = new PK9(Convert.FromBase64String(result.Data));
                Check(result.Seed is ulong seed && Replay((EncounterStatic9)EncounterCatalog.GetTemplate(route), pk, seed)
                    && five.Matches(pk) && pk.TID16 == trainer.TID && pk.SID16 == trainer.SID, $"{version} {route.Species} 5V seed replay");
            }
            var kubfu = routes.Single(r => r.Species == 891);
            foreach (var invalid in new[] { four with { Shiny = 1 }, four with { Ability = 1 } })
            {
                bool rejected = false;
                try { GenerationEngine.Generate(new(kubfu, trainer, invalid)); }
                catch (ArgumentException) { rejected = true; }
                Check(rejected, $"{version} Kubfu lock retained");
            }
        }

        foreach (var path in paths)
        {
            var bytes = File.ReadAllBytes(path);
            var save = SaveUtil.GetSaveFile(bytes.ToArray()) as SAV9SV ?? throw new InvalidDataException("Expected SV save");
            var route = EncounterCatalog.Build(save.Version).Selected.Single(r => r.Species == 891 && r.Kind == RouteKind.Wild);
            var hash = InjectionPlan.Fingerprint(save);
            CheckPreview(save);
            foreach (var settings in new[] { four, five, six, four with { SpAttack = 0, SpDefense = 0, Nature = 10, Gender = 1 } })
            {
                var plan = InjectionPlan.Prepare(save, save.Version, [route], new Dictionary<GameVersion, TrainerProfile>(), 0,
                    generationSettings: new Dictionary<string, GenerationSettings> { [route.Id] = settings });
                plan.Commit(save);
                var slot = plan.Slots.Single();
                var parsed = SaveUtil.GetSaveFile(save.Write().ToArray())!;
                var pk = (PK9)parsed.GetBoxSlotAtIndex(slot.Box, slot.Slot);
                Check(slot.Seed is ulong seed && Replay((EncounterStatic9)EncounterCatalog.GetTemplate(route), pk, seed) &&
                    settings.Matches(pk) && pk.ID32 == save.ID32 && pk.MetLevel == 30 && pk.MetLocation == 48,
                    $"{save.Version} Kubfu {settings.IVs.Count(x => x == 31)}V {settings.IVs.Count(x => x == 0)}Z after serialization");
                plan.Undo(save);
            }
            Check(hash.SequenceEqual(InjectionPlan.Fingerprint(save)) && bytes.SequenceEqual(File.ReadAllBytes(path)), "undo and original file preserved");
        }
    }
}
