using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace WeaponTweaks;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.sirhroflstomp.weapontweaks";
    internal const string ModName = "WeaponTweaks";
    internal const string ModAuthor = "sirhroflstomp";

    public string Name { get; init; } = ModName;
    public string Author { get; init; } = ModAuthor;
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("1.0.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}

// Every option can be switched off in config.json
public record ModConfig
{
    public bool VelociraptorDustCovers { get; init; } = true;
    public bool Glock18Attachments { get; init; } = true;
    public bool Glock18Foregrips { get; init; } = true;
    public bool Aa12MuzzleDevices { get; init; } = true;
    public bool Mossberg590Muzzles { get; init; } = true;
    public bool M870BarrelMuzzles { get; init; } = true;
    public bool RshAndDesertEagleScopeMounts { get; init; } = true;
    public bool Rsh12MuzzlesAndForegrips { get; init; } = true;
    public bool Vpo101MuzzleDevices { get; init; } = true;
    public bool G36SixVentBottomRail { get; init; } = true;
    public bool MpSharedBarrels { get; init; } = true;
    public bool MpSharedStocks { get; init; } = true;
    public bool MpShortBarrels { get; init; } = true;
    public bool Mp153And155SharedForestocks { get; init; } = true;
    public bool Mp153UltimaParts { get; init; } = true;
    public bool Mp153Mp155SixRoundMagazine { get; init; } = true;
    public bool Mp5And5kSharedStocks { get; init; } = true;
    public bool Mp5kTriRailAndBarrelExtensions { get; init; } = true;
    public bool KobraEkp1s03SightShade { get; init; } = true;
    public bool PbTakesPmGrips { get; init; } = true;
    public bool UziProSmg114mmBarrels { get; init; } = true;
    public bool Vsk9a91SharedGripsAndStocks { get; init; } = true;
    public bool Suppressor9a91VssValMounts { get; init; } = true;
    public bool NineMmMuzzlesOn9a91AndVsk { get; init; } = true;
    public bool TtsHandguardSecondRail { get; init; } = true;
    public bool SaigaDustCovers { get; init; } = true;
    public bool SaigaBarrels { get; init; } = true;
    public bool CompactWeaponsInPistolSlot { get; init; } = true;
    public bool UltimaTopRailBlocksMp153Forestock { get; init; } = true;

    internal const string Mac10 = "07ee12f74a3bca828859a9a0"; // only there with Vini's MAC-10 installed

    // Item IDs. The list in config.json takes the place of this one
    public Dictionary<string, bool> CompactWeapons { get; init; } = new()
    {
        ["5d2f0d8048f0356c925bc3b0"] = true, // MP5K
        ["6680304edadb7aa61d00cef0"] = true, // UZI PRO Pistol
        ["668e71a8dadf42204c032ce1"] = true, // UZI PRO SMG
        ["5e00903ae9dc277128008b87"] = true, // MP9
        ["5de7bd7bfd6b4e6e2276dc25"] = true, // MP9-N
        ["5ba26383d4351e00334c93d9"] = true, // MP7A1
        ["5bd70322209c4d00d7167b8f"] = true, // MP7A2
        ["57f4c844245977379d5c14d1"] = true, // PP-9 Klin
        ["57d14d2524597714373db789"] = true, // PP-91 Kedr
        ["57f3c6bd24597738e730fa2f"] = true, // PP-91-01 Kedr-B
        ["62e14904c2699c0ec93adc47"] = true, // SR-2M Veresk
        ["5a38e6bac4a2826c6e06d79b"] = true, // TOZ-106
        ["5a7828548dc32e5a9c28b516"] = true, // M870
        ["5e848cc2988a8701445df1e8"] = true, // KS-23M
        ["54491c4f4bdc2db1078b4568"] = true, // MP-133
        ["56dee2bdd2720bc8328b4567"] = true, // MP-153
        ["606dae0ab0e443224b421bb7"] = true, // MP-155
        [Mac10] = true,
    };

    internal static ModConfig Load(Action<string> warn)
    {
        var folder = System.IO.Path.GetDirectoryName(typeof(ModConfig).Assembly.Location)!;
        var path = System.IO.Path.Combine(folder, "config.json");
        if (!File.Exists(path))
        {
            return new ModConfig();
        }

        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            };
            return JsonSerializer.Deserialize<ModConfig>(File.ReadAllText(path), options) ?? new ModConfig();
        }
        catch (Exception ex)
        {
            warn($"[WeaponTweaks] config.json could not be read, using defaults: {ex.Message}");
            return new ModConfig();
        }
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public class WeaponTweaksMod(ISptLogger<WeaponTweaksMod> logger, TemplateTable templateTable) : IOnLoad
{
    private static readonly MongoId Velociraptor = new("674d6121c09f69dfb201a888");
    private static readonly MongoId Akm = new("59d6088586f774275f37482f");
    private static readonly MongoId Ak74 = new("5bf3e03b0db834001d2c4a9c");

    private static readonly MongoId Glock17 = new("5a7ae0c351dfba0017554310");
    private static readonly MongoId Glock18C = new("5b1fa9b25acfc40018633c01");
    private static readonly MongoId Glock19X = new("63088377b5cd696784087147");
    private static readonly MongoId Glock18CSlide = new("5b1faa0f5acfc40dc528aeb5");

    private static readonly MongoId Mp133 = new("54491c4f4bdc2db1078b4568");
    private static readonly MongoId Mp153 = new("56dee2bdd2720bc8328b4567");
    private static readonly MongoId Mp155 = new("606dae0ab0e443224b421bb7");
    private static readonly MongoId Mp155SixRoundMagazine = new("6076c87f232e5a31c233d50e");
    private static readonly MongoId Mp153PolymerForestock = new("56deed6ed2720b4c698b4583");
    private static readonly MongoId UltimaTopRail = new("60785ce5132d4d12c81fd918");

    private static readonly HashSet<MongoId> UltimaParts =
    [
        new("606eef46232e5a31c233d500"), // pistol grip
        new("60785c0d232e5a31c233d51c"), // pistol grip rubber pad
        new("606eef756d0bd7580617baf8"), // stock
        new("606f263a8900dc2d9a55b68d"), // large recoil pad
        new("606f262c6d0bd7580617bafa"), // medium recoil pad
        new("606ef0812535c57a13424d20"), // thin recoil pad
        new("606ee5c81246154cad35d65e"), // forestock
        new("606f26752535c57a13424d22"), // underbarrel mount
        new("607ea812232e5a31c233d53c"), // short rail
        new("60785ce5132d4d12c81fd918"), // top rail
        new("606f2696f2cb2e02a42aceb1"), // thermal camera
    ];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var config = ModConfig.Load(text => logger.Warning(text));

        if (config.VelociraptorDustCovers) AddDustCovers(Velociraptor);
        if (config.SaigaDustCovers) AddSaigaDustCovers();
        if (config.Glock18Attachments) AddGlockAttachments();
        if (config.Glock18Foregrips) AddGlockForegrips();
        if (config.Aa12MuzzleDevices) AddAa12Muzzles();

        if (config.Mossberg590Muzzles) AddMossbergMuzzles();
        if (config.M870BarrelMuzzles) AddM870Muzzles();
        if (config.RshAndDesertEagleScopeMounts) AddPistolScopeMounts();
        if (config.Rsh12MuzzlesAndForegrips) AddRsh12MuzzlesAndForegrips();
        if (config.Vpo101MuzzleDevices) AddVpo101Muzzles();
        if (config.G36SixVentBottomRail) AddG36BottomRail();
        ShareMpParts(config);
        if (config.NineMmMuzzlesOn9a91AndVsk) Add9mmMuzzles();
        if (config.Vsk9a91SharedGripsAndStocks) ShareVsk9a91Parts();
        if (config.Suppressor9a91VssValMounts) Add9a91SuppressorMounts();
        if (config.PbTakesPmGrips) AddPmGripsToPb();
        if (config.KobraEkp1s03SightShade) AddKobraShade();
        if (config.Mp5And5kSharedStocks) ShareMp5Stocks();
        if (config.Mp5kTriRailAndBarrelExtensions) AddMp5kAttachments();

        if (config.UziProSmg114mmBarrels) AddUziProBarrels();
        if (config.TtsHandguardSecondRail) AddTtsSecondRail();

        if (config.CompactWeaponsInPistolSlot) AddCompactWeapons(config.CompactWeapons);

        // Last, so no other option clears it again
        if (config.UltimaTopRailBlocksMp153Forestock) AddConflict(UltimaTopRail, Mp153PolymerForestock);

        return Task.CompletedTask;
    }

    // The client keeps an M870, KS-23M or MP shotgun out while it is too long
    private void AddCompactWeapons(Dictionary<string, bool> weapons)
    {
        var inventory = new MongoId("55d7217a4bdc2d86028b456d"); // what a character wears
        var holster = SlotsOf(inventory).FirstOrDefault(slot => slot.Name == "Holster");
        if (holster is null)
        {
            logger.Warning("[WeaponTweaks] Pistol slot not found, no compact weapons added to it");
            return;
        }

        var filter = holster.Properties.Filters.First().Filter;
        var items = templateTable.Items.Keys.ToDictionary(id => id.ToString());
        foreach (var id in weapons.Where(pair => pair.Value).Select(pair => pair.Key.Trim().ToLowerInvariant()))
        {
            if (items.TryGetValue(id, out var weapon))
            {
                filter.Add(weapon);
            }
            else if (id != ModConfig.Mac10)
            {
                logger.Warning($"[WeaponTweaks] CompactWeapons in config.json: no item has the ID {id}");
            }
        }
    }

    private void AddDustCovers(MongoId gun)
    {
        // Whatever the AKM and AK-74 rifles accept in their dust cover slot
        var covers = new[] { Akm, Ak74 }
            .SelectMany(id => SlotsOf(id))
            .Where(s => s.Name == "mod_reciever") // BSG's spelling
            .SelectMany(Allowed)
            .ToHashSet();
        var slot = SlotsOf(gun).FirstOrDefault(s => s.Name == "mod_reciever");
        if (slot is null || covers.Count == 0)
        {
            logger.Warning($"[WeaponTweaks] Dust cover slot not found, {gun} not changed");
            return;
        }

        var filter = slot.Properties.Filters.First().Filter;
        foreach (var cover in covers)
        {
            filter.Add(cover);
            ClearConflict(gun, cover);
        }
    }

    private void AddSaigaDustCovers()
    {
        foreach (var gun in SaigaBarrels.Guns)
        {
            AddDustCovers(gun);

            // Some covers have a rail that reaches over the rear sight, as on the AKM
            var akmRearSight = new MongoId("59d650cf86f7741b846413a4");
            var slots = SlotsOf(gun).ToList();
            var longCovers = slots.Where(slot => slot.Name == "mod_reciever").SelectMany(Allowed)
                .Where(cover => templateTable.Items[cover].Properties.ConflictingItems?.Contains(akmRearSight) == true)
                .ToList();
            foreach (var sight in slots.Where(slot => slot.Name == "mod_sight_rear").SelectMany(Allowed).ToList())
            {
                longCovers.ForEach(cover => AddConflict(cover, sight));
            }
        }

        // The MTU002 L has its own rail over the dust cover
        var longHandguard = new MongoId("5827272a24597748c74bdeea");
        var railed = SaigaBarrels.Guns.SelectMany(SlotsOf).Where(slot => slot.Name == "mod_reciever").SelectMany(Allowed)
            .Distinct()
            .Where(cover => SlotsOf(cover).Any(slot => slot.Name == "mod_scope"))
            .ToList();
        railed.ForEach(cover => AddConflict(cover, longHandguard));
    }

    private void AddGlockAttachments()
    {
        // Weapon first, so every Glock slide is accepted, then the stock 18C slide's own slots
        MergeSlots(Glock18C, [Glock17, Glock19X]);

        var otherSlides = new[] { Glock17, Glock18C, Glock19X }
            .SelectMany(id => SlotsOf(id))
            .Where(slot => slot.Name == "mod_reciever")
            .SelectMany(Allowed)
            .Where(id => id != Glock18CSlide)
            .Distinct()
            .ToList();
        MergeSlots(Glock18CSlide, otherSlides);

        foreach (var part in SlotsOf(Glock18CSlide).SelectMany(Allowed).ToList())
        {
            ClearConflict(Glock18C, part);
        }
    }

    // One rail, so it holds a foregrip or a tactical device. Takes the grips the MP7A2 does.
    // The client keeps grips on the FD917 and UM3 to the 18C
    private void AddGlockForegrips()
    {
        var mp7 = new MongoId("5bd70322209c4d00d7167b8f");
        var grips = SlotsOf(mp7).Where(slot => slot.Name == "mod_foregrip").SelectMany(Allowed).ToHashSet();
        // Long, angled grips only have room on the FD917
        MongoId[] angled =
        [
            new("588226d124597767ad33f787"), // AFG black
            new("588226dd24597767ad33f789"), // AFG FDE
            new("588226e62459776e3e094af7"), // AFG forest green
            new("588226ef24597767af46e39c"), // AFG olive drab
            new("5b057b4f5acfc4771e1bd3e9"), // SE-5
            new("655df24fdf80b12750626d0a"), // SE-5 FDE
            new("5c791e872e2216001219c40a"), // SI Cobra
            new("655dccfdbdcc6b5df71382b6"), // SI Cobra FDE
        ];
        var fd917 = new MongoId("5a7ad74e51dfba0015068f45");
        MongoId[] owners =
        [
            Glock18C,
            fd917,
            new("5a7b4900e899ef197b331a2a"), // UM3 sight mount
        ];

        foreach (var owner in owners)
        {
            var rail = SlotsOf(owner).FirstOrDefault(slot => slot.Name == "mod_tactical");
            if (rail is null || grips.Count == 0)
            {
                logger.Warning($"[WeaponTweaks] Rail or foregrips not found, no foregrips added to {owner}");
                continue;
            }

            var filter = rail.Properties.Filters.First().Filter;
            foreach (var grip in grips.Where(grip => owner == fd917 || !angled.Contains(grip)))
            {
                filter.Add(grip);
                ClearConflict(owner, grip);
            }
        }
    }

    // Every M870 barrel takes what goes on the muzzle of the plain 508mm
    private void AddM870Muzzles()
    {
        var full = new MongoId("5a787f7ac5856700177af660");
        MongoId[] barrels =
        [
            new("5a787ebcc5856700142fdd98"), // 508mm with fixed sight
            new("5a787fdfc5856700142fdd9a"), // 325mm
            new("5a787f25c5856700186c4ab9"), // 355mm
            new("5a787fadc5856700155a6ca1"), // 660mm
        ];

        foreach (var barrel in barrels)
        {
            MergeSlots(barrel, [full], (slot, _) => slot == "mod_muzzle");
            if (SlotsOf(barrel).All(slot => slot.Name != "mod_muzzle"))
            {
                logger.Warning($"[WeaponTweaks] No muzzle slot could be added to M870 barrel {barrel}");
            }
        }

        // Salvo 12 suppressor and 10 shell magazine: the client allows these together on the 660mm only
        ClearConflict(new MongoId("5b363dd25acfc4001a598fd2"), new MongoId("5a78832ec5856700155a6ca3"));
    }

    // Rail mounts for magnified scopes on the RSh-12. A Desert Eagle keeps its own red dots, and takes scopes
    // only on the QD riser, which needs the front sight removed
    private void AddPistolScopeMounts()
    {
        var opticScope = new MongoId("55818ae44bdc2dde698b456c");
        var assaultScope = new MongoId("55818add4bdc2d5b648b456f");
        var specialScope = new MongoId("55818aeb4bdc2ddc698b456a"); // thermal and night vision
        bool IsScope(MongoId part) => templateTable.Items.TryGetValue(part, out var item) &&
                                      (item.Parent == opticScope || item.Parent == assaultScope || item.Parent == specialScope);

        var g36Rail = new MongoId("622b3d5cf9cfc87d675d2de9"); // an ordinary top rail that takes all of them
        var rsh12 = new MongoId("633ec7c2a6918cb895019c6c");
        MongoId[] desertEagles =
        [
            new("669fa39b48fc9f8db6035a0c"), // L6
            new("669fa3d876116c89840b1217"), // L6 tiger
            new("669fa3f88abd2662d80eee77"), // L5 .50
            new("669fa409933e898cce0c2166"), // L5 .357
            new("668fe5a998b5ad715703ddd6"), // Mk XIX
        ];

        var mounts = new Dictionary<MongoId, List<MongoId>>();
        foreach (var mount in SlotsOf(g36Rail).Where(slot => slot.Name == "mod_scope").SelectMany(Allowed))
        {
            var scopes = SlotsOf(mount).SelectMany(Allowed)
                .Where(part => templateTable.Items.TryGetValue(part, out var item) && item.Parent == opticScope)
                .ToList();
            if (scopes.Count > 0)
            {
                mounts[mount] = scopes;
            }
        }

        var rsh12Rail = SlotsOf(rsh12).FirstOrDefault(slot => slot.Name == "mod_scope");
        if (rsh12Rail is null || mounts.Count == 0)
        {
            logger.Warning("[WeaponTweaks] RSh-12 top rail or scope mounts not found");
        }
        else
        {
            var filter = rsh12Rail.Properties.Filters.First().Filter;
            foreach (var (mount, scopes) in mounts)
            {
                filter.Add(mount);
                ClearConflict(rsh12, mount);
                scopes.ForEach(scope => ClearConflict(rsh12, scope)); // the RSh-12 refuses two of them
            }
        }

        var riser = new MongoId("5c064c400db834001d23f468"); // LaRue LT101 QD
        var barrels = desertEagles.SelectMany(SlotsOf)
            .Where(slot => slot.Name == "mod_barrel")
            .SelectMany(Allowed)
            .Distinct();
        foreach (var barrel in barrels.ToList())
        {
            var rail = SlotsOf(barrel).FirstOrDefault(slot => slot.Name == "mod_scope");
            if (rail is null)
            {
                logger.Warning($"[WeaponTweaks] Top rail not found on Desert Eagle barrel {barrel}");
                continue;
            }

            var filter = rail.Properties.Filters.First().Filter;
            filter.RemoveWhere(part => IsScope(part) || SlotsOf(part).SelectMany(Allowed).Any(IsScope));
            filter.Add(riser);
            ClearConflict(barrel, riser);
            foreach (var sight in SlotsOf(barrel).Where(slot => slot.Name == "mod_sight_front").SelectMany(Allowed).ToList())
            {
                AddConflict(riser, sight);
            }
        }
    }

    // The RSh-12 takes the ASh-12's muzzle devices and foregrips. Its bottom rail holds a foregrip or a tactical device
    private void AddRsh12MuzzlesAndForegrips()
    {
        var rsh12 = new MongoId("633ec7c2a6918cb895019c6c");
        var ash12 = new MongoId("5cadfbf7ae92152ac412eeef");
        var foregrip = new MongoId("55818af64bdc2d5b648b4570");
        var heraCqr = new MongoId("5a7dbfc1159bd40016548fde"); // as much a stock as a grip

        MergeSlots(rsh12, [ash12], (slot, _) => slot == "mod_muzzle");
        if (SlotsOf(rsh12).All(slot => slot.Name != "mod_muzzle"))
        {
            logger.Warning("[WeaponTweaks] No muzzle slot could be added to the RSh-12");
        }

        var grips = SlotsOf(ash12).Where(slot => slot.Name == "mod_handguard").SelectMany(Allowed)
            .Where(part => part != heraCqr && templateTable.Items.TryGetValue(part, out var item) && item.Parent == foregrip)
            .ToList();
        var rail = SlotsOf(rsh12).FirstOrDefault(slot => slot.Name == "mod_tactical");
        if (rail is null || grips.Count == 0)
        {
            logger.Warning("[WeaponTweaks] RSh-12 bottom rail or foregrips not found");
            return;
        }

        var filter = rail.Properties.Filters.First().Filter;
        foreach (var grip in grips)
        {
            filter.Add(grip);
            ClearConflict(rsh12, grip);
        }
    }

    // Muzzle devices that go straight on the barrel of several 7.62x51 guns.
    // Those made for one gun, such as the M1A gas locks, would not look right
    private void AddVpo101Muzzles()
    {
        const int minimumGuns = 4;
        var vpo101 = new MongoId("5c501a4d2e221602b412b540");
        var muzzleSlot = SlotsOf(vpo101).FirstOrDefault(slot => slot.Name == "mod_muzzle");
        if (muzzleSlot is null)
        {
            logger.Warning("[WeaponTweaks] VPO-101 muzzle slot not found");
            return;
        }

        var uses = new Dictionary<MongoId, int>();
        var guns = templateTable.Items
            .Where(pair => pair.Value.Properties?.AmmoCaliber == "Caliber762x51" && pair.Key != vpo101)
            .Select(pair => pair.Key)
            .ToList();
        foreach (var gun in guns)
        {
            var found = new HashSet<MongoId>();
            var visited = new HashSet<MongoId>();
            var queue = new Queue<MongoId>([gun]);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (!visited.Add(id))
                {
                    continue;
                }

                foreach (var slot in SlotsOf(id))
                {
                    if (slot.Name?.StartsWith("mod_muzzle") == true)
                    {
                        found.UnionWith(Allowed(slot));
                    }
                    else if (slot.Name is "mod_barrel" or "mod_reciever")
                    {
                        foreach (var part in Allowed(slot))
                        {
                            queue.Enqueue(part);
                        }
                    }
                }
            }

            foreach (var device in found)
            {
                uses[device] = uses.GetValueOrDefault(device) + 1;
            }
        }

        var filter = muzzleSlot.Properties.Filters.First().Filter;
        foreach (var device in uses.Where(pair => pair.Value >= minimumGuns).Select(pair => pair.Key))
        {
            filter.Add(device);
            ClearConflict(vpo101, device);
        }
    }

    // The bottom rail from the 4-vent handguard. It takes the place of the bipod. The client adds the attachment point
    private void AddG36BottomRail()
    {
        var sixVent = new MongoId("6231654c71b5bc3baa1078e5");
        var fourVent = new MongoId("62386b7153757417e93a4e9f");
        var rail = new MongoId("62444cb99f47004c781903eb");
        var bipod = new MongoId("622b397c9a3d4327e41843b6");

        MergeSlots(sixVent, [fourVent], (slot, part) => slot == "mod_mount_000" && part == rail);
        if (!SlotsOf(sixVent).Any(slot => slot.Name == "mod_mount_000"))
        {
            logger.Warning("[WeaponTweaks] G36 bottom rail slot could not be added");
            return;
        }

        AddConflict(rail, bipod);
    }

    // The 590A1 barrel has no muzzle slot, so copy it from the barrels that take these. The client adds the attachment point
    private void AddMossbergMuzzles()
    {
        var barrel = new MongoId("5e87071478f43e51ca2de5e1");
        MongoId[] devices =
        [
            new("5b363dea5acfc4771e1c5e7e"), // Salvo 12 choke adapter (Remington)
            new("560838c94bdc2d77798b4569"), // Remington Tactical Choke
            new("5c0111ab0db834001966914d"), // ME Cylinder adapter
        ];

        var donors = devices.SelectMany(SlotsHolding)
            .Where(found => found.Slot.Name == "mod_muzzle")
            .Select(found => found.Owner)
            .Distinct()
            .ToList();
        MergeSlots(barrel, donors, (slot, part) => slot == "mod_muzzle" && devices.Contains(part));

        var added = SlotsOf(barrel).Where(slot => slot.Name == "mod_muzzle").SelectMany(Allowed).ToHashSet();
        if (!devices.All(added.Contains))
        {
            logger.Warning("[WeaponTweaks] Not every muzzle device could be added to the 590A1 barrel");
        }
    }

    private void ShareMpParts(ModConfig config)
    {
        MongoId[] family = [Mp133, Mp153, Mp155];
        foreach (var weapon in family)
        {
            var others = family.Where(other => other != weapon).ToList();
            if (config.MpSharedBarrels) MergeSlots(weapon, others, (slot, _) => slot == "mod_barrel");
            if (config.MpSharedStocks) MergeSlots(weapon, others, (slot, _) => slot == "mod_stock");
        }

        if (config.Mp153And155SharedForestocks)
        {
            MergeSlots(Mp153, [Mp155], (slot, _) => slot == "mod_handguard");
            MergeSlots(Mp155, [Mp153], (slot, _) => slot == "mod_handguard");
        }

        if (config.Mp153UltimaParts)
        {
            MergeSlots(Mp153, [Mp155], (_, part) => UltimaParts.Contains(part));
        }

        if (config.Mp153Mp155SixRoundMagazine)
        {
            MergeSlots(Mp153, [Mp155], (_, part) => part == Mp155SixRoundMagazine);
        }
    }

    private void AddAa12Muzzles()
    {
        MongoId[] aa12Barrels =
        [
            new("66ffac601f7492c901027bbb"), // 330mm
            new("670fd03dc424cf758f006946"), // 342mm threaded
            new("670fd0a8d8d4eae4790c8187"), // 417mm threaded
            new("670fced86a7e274b1a0964e8"), // 457mm
        ];

        var shotguns = templateTable.Items
            .Where(pair => pair.Value.Properties?.AmmoCaliber == "Caliber12g")
            .Select(pair => pair.Key)
            .ToList();

        // Walk every 12g shotgun through its barrels and muzzle parts, keeping what goes on a muzzle
        var muzzles = new HashSet<MongoId>();
        var visited = new HashSet<MongoId>();
        var queue = new Queue<MongoId>(shotguns);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!visited.Add(id))
            {
                continue;
            }

            foreach (var slot in SlotsOf(id))
            {
                var isMuzzle = slot.Name?.StartsWith("mod_muzzle") == true;
                if (!isMuzzle && slot.Name != "mod_barrel" && slot.Name != "mod_reciever")
                {
                    continue;
                }

                foreach (var part in Allowed(slot))
                {
                    if (isMuzzle)
                    {
                        muzzles.Add(part);
                    }

                    queue.Enqueue(part);
                }
            }
        }

        // Not offered directly on the AA-12
        muzzles.ExceptWith(
        [
            new MongoId("619d36da53b4d42ee724fae4"), // MTs-255-12 choke
            new MongoId("5b363dd25acfc4001a598fd2"), // Salvo 12 suppressor
            new MongoId("5b363e1b5acfc4771e1c5e80"), // Salvo 12 thread adapter (Saiga)
            new MongoId("59c0ec5b86f77435b128bfca"), // Hexagon 12K suppressor
            new MongoId("58272d7f2459774f6311ddfd"), // GK-02 muzzle brake
            new MongoId("59fb137a86f7740adb646af1"), // Monster Claw muzzle brake
        ]);

        // These two mount on the AA-12 only through their adapter
        RequireAdapter(muzzles, "5b363dea5acfc4771e1c5e7e", "5b363dd25acfc4001a598fd2"); // Salvo 12 choke adapter (Remington)
        RequireAdapter(muzzles, "5c0111ab0db834001966914d", "59fb137a86f7740adb646af1"); // ME Cylinder adapter, Monster Claw

        var aa12 = shotguns
            .Where(id => SlotsOf(id).SelectMany(Allowed).Any(aa12Barrels.Contains))
            .ToList();

        foreach (var barrel in aa12Barrels)
        {
            foreach (var slot in SlotsOf(barrel).Where(s => s.Name?.StartsWith("mod_muzzle") == true))
            {
                var filter = slot.Properties.Filters.First().Filter;
                foreach (var muzzle in muzzles)
                {
                    filter.Add(muzzle);
                    ClearConflict(barrel, muzzle);
                    aa12.ForEach(weapon => ClearConflict(weapon, muzzle));
                }
            }
        }
    }

    private void RequireAdapter(HashSet<MongoId> muzzles, string adapterId, string deviceId)
    {
        var adapter = new MongoId(adapterId);
        var device = new MongoId(deviceId);
        var slots = SlotsOf(adapter).Where(s => s.Name?.StartsWith("mod_muzzle") == true).ToList();
        if (slots.Count == 0)
        {
            logger.Warning($"[WeaponTweaks] Adapter {adapterId} has no muzzle slot");
            return;
        }

        muzzles.Add(adapter);
        foreach (var slot in slots)
        {
            slot.Properties.Filters.First().Filter.Add(device);
            ClearConflict(adapter, device);
        }
    }

    private static readonly MongoId Mp5 = new("5926bb2186f7744b1c6c6e60");
    private static readonly MongoId Mp5k = new("5d2f0d8048f0356c925bc3b0");
    private static readonly MongoId Mp5Receiver = new("5926c0df86f77462f647f764");
    private static readonly MongoId Mp5kReceiver = new("5d2f261548f03576f500e7b7");

    private void ShareMp5Stocks()
    {
        // Stock slots can sit on the gun or on its receiver
        MongoId[] mp5Items = [Mp5, Mp5Receiver, .. SlotsOf(Mp5).Where(s => s.Name == "mod_reciever").SelectMany(Allowed)];
        MongoId[] mp5kItems = [Mp5k, Mp5kReceiver, .. SlotsOf(Mp5k).Where(s => s.Name == "mod_reciever").SelectMany(Allowed)];
        var hosts = mp5Items.Concat(mp5kItems).Distinct().ToList();

        var stockSlots = hosts
            .SelectMany(id => SlotsOf(id))
            .Where(s => s.Name?.StartsWith("mod_stock") == true)
            .ToList();
        var stocks = stockSlots.SelectMany(Allowed).Distinct().ToList();
        if (stocks.Count == 0)
        {
            logger.Warning("[WeaponTweaks] No MP5 or MP5K stocks found");
            return;
        }

        foreach (var slot in stockSlots)
        {
            var filter = slot.Properties.Filters.First().Filter;
            stocks.ForEach(stock => filter.Add(stock));
        }

        foreach (var host in hosts)
        {
            stocks.ForEach(stock => ClearConflict(host, stock));
        }
    }

    private void AddMp5kAttachments()
    {
        MergeSlots(Mp5kReceiver, [Mp5Receiver], (_, part) => part == new MongoId("5a966ec8a2750c00171b3f36")); // tri-rail

        MongoId[] extensions =
        [
            new("5926e16e86f7742f5a0f7ecb"), // 3-lug adapter
            new("5c0000c00db834001a6697fc"), // Navy style 3-lug adapter
        ];

        // Copy the slot the full size MP5 uses for these, wherever it is
        var mp5Parts = SlotsOf(Mp5).SelectMany(Allowed).ToList();
        var source = new[] { Mp5, Mp5Receiver }
            .Concat(mp5Parts)
            .SelectMany(id => SlotsOf(id))
            .FirstOrDefault(s => Allowed(s).Any(extensions.Contains));
        if (source is null || !templateTable.Items.TryGetValue(Mp5kReceiver, out var receiver))
        {
            logger.Warning("[WeaponTweaks] MP5 barrel extension slot not found, MP5K not changed");
            return;
        }

        var slots = SlotsOf(Mp5kReceiver).ToList();
        var slot = slots.FirstOrDefault(s => s.Name == source.Name);
        if (slot is null)
        {
            slot = source with
            {
                Id = SlotId(Mp5kReceiver, source.Name),
                Parent = Mp5kReceiver,
                Required = false,
                Properties = source.Properties with
                {
                    Filters = [source.Properties.Filters.First() with { Filter = [] }],
                },
            };
            slots.Add(slot);
            receiver.Properties.Slots = slots;
        }

        var filter = slot.Properties.Filters.First().Filter;
        filter.Clear(); // the two adapters and nothing else
        foreach (var part in extensions.Where(templateTable.Items.ContainsKey))
        {
            filter.Add(part);
            ClearConflict(Mp5k, part);
            ClearConflict(Mp5kReceiver, part);
            foreach (var handguard in SlotsOf(Mp5k).Where(s => s.Name == "mod_handguard").SelectMany(Allowed).ToList())
            {
                ClearConflict(handguard, part);
            }
        }
    }

    // The UZI PRO SMG takes the 114mm barrels of the pistol. The threaded one holds a suppressor,
    // which leaves no room for the SMG's rail adapter
    private void AddUziProBarrels()
    {
        var pistol = new MongoId("6680304edadb7aa61d00cef0");
        var smg = new MongoId("668e71a8dadf42204c032ce1");
        var railAdapter = new MongoId("668ea3f68117e4968b0cff4a");
        var suppressor = new MongoId("550aa4cd4bdc2dd8348b456c");
        var threaded = new MongoId("668031705014e211b4078046");
        MongoId[] barrels = [threaded, new("66866fe776d1a87cd80fd388")];

        MergeSlots(smg, [pistol], (slot, part) => slot == "mod_barrel" && barrels.Contains(part));
        if (!barrels.All(SlotsOf(smg).SelectMany(Allowed).Contains))
        {
            logger.Warning("[WeaponTweaks] The 114mm barrels could not be added to the UZI PRO SMG");
        }

        bool IsSuppressor(MongoId part) => templateTable.Items.TryGetValue(part, out var item) && item.Parent == suppressor;

        // Some suppressors go on through a mount, which is in the way as well
        var visited = new HashSet<MongoId>();
        var queue = new Queue<MongoId>([threaded]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!visited.Add(id))
            {
                continue;
            }

            var parts = SlotsOf(id).SelectMany(Allowed).ToList();
            if (id != threaded && (IsSuppressor(id) || parts.Any(IsSuppressor)))
            {
                AddConflict(railAdapter, id);
            }

            parts.ForEach(queue.Enqueue);
        }
    }

    private void AddKobraShade()
    {
        var ekp802 = new MongoId("5947db3f86f77447880cf76f");
        var ekp1s03 = new MongoId("6544d4187c5457729210d277");
        var shade = new MongoId("591c4e1186f77410354b316e");
        MergeSlots(ekp1s03, [ekp802], (_, part) => part == shade);
    }

    // The PB takes PM grips. The PM does not take the PB's grip.
    private void AddPmGripsToPb()
    {
        var pb = new MongoId("56e0598dd2720bb5668b45a6");
        var pbGrip = new MongoId("56e05a6ed2720bd0748b4567");
        MongoId[] pms = [new("5448bd6b4bdc2dfc2f8b4569"), new("579204f224597773d619e051")]; // PM, PM (t)

        static bool IsGrip(Slot slot) => slot.Name?.Contains("pistol", StringComparison.OrdinalIgnoreCase) == true;

        var grips = pms.SelectMany(id => SlotsOf(id)).Where(IsGrip).SelectMany(Allowed)
            .Where(grip => grip != pbGrip).Distinct().ToList();
        var pbSlots = SlotsOf(pb).Where(IsGrip).ToList();
        if (grips.Count == 0 || pbSlots.Count == 0)
        {
            logger.Warning("[WeaponTweaks] PM or PB grip slot not found");
            return;
        }

        foreach (var slot in pbSlots)
        {
            var filter = slot.Properties.Filters.First().Filter;
            grips.ForEach(grip => filter.Add(grip));
        }

        grips.ForEach(grip => ClearConflict(pb, grip));
    }

    private void ShareVsk9a91Parts()
    {
        var a91 = new MongoId("644674a13d52156624001fbc");
        var vsk = new MongoId("645e0c6b3b381ede770e1cc9");
        var a91Grip = new MongoId("6450f21a3d52156624001fcf");
        var a91Stock = new MongoId("6451167ad4928d46d30be3fd");
        var vskStock = new MongoId("6452519e3d52156624001fd5"); // includes its grip

        var gripSlots = SlotsHolding(a91Grip);
        var stockSlots = SlotsHolding(a91Stock);
        if (gripSlots.Count == 0 || stockSlots.Count == 0 ||
            !templateTable.Items.TryGetValue(vsk, out var vskItem) || !templateTable.Items.TryGetValue(a91, out var a91Item))
        {
            logger.Warning("[WeaponTweaks] 9A-91 grip or stock slot not found, 9A-91 and VSK-94 not changed");
            return;
        }

        // 9A-91: the VSK-94 stock goes where the pistol grip goes
        foreach (var (owner, slot) in gripSlots)
        {
            slot.Properties.Filters.First().Filter.Add(vskStock);
            ClearConflict(owner, vskStock);
        }

        // VSK-94: a grip slot for the 9A-91 grip
        MergeSlots(vsk, [gripSlots[0].Owner], (_, part) => part == a91Grip);

        // VSK-94: the 9A-91 stock shares the existing stock slot
        foreach (var slot in SlotsOf(vsk).Where(x => Allowed(x).Contains(vskStock)))
        {
            slot.Properties.Filters.First().Filter.Add(a91Stock);
            slot.Required = false; // the grip slot may be used instead
        }

        foreach (var slot in SlotsOf(vsk).Where(x => Allowed(x).Contains(a91Grip)))
        {
            slot.Required = false;
        }

        ClearConflict(vsk, a91Stock);
        ClearConflict(vsk, a91Grip);
        ClearConflict(a91, vskStock);

        // Fold the same way the 9A-91 does
        if (a91Item.Properties.Foldable == true)
        {
            vskItem.Properties.Foldable = true;
            vskItem.Properties.FoldedSlot = SlotsOf(vsk).FirstOrDefault(x => Allowed(x).Contains(a91Stock))?.Name;
            vskItem.Properties.SizeReduceRight = a91Item.Properties.SizeReduceRight;
        }

        AddConflict(vskStock, a91Stock);
        AddConflict(vskStock, a91Grip);
    }

    private List<(MongoId Owner, Slot Slot)> SlotsHolding(MongoId part) =>
        templateTable.Items.Keys
            .SelectMany(id => SlotsOf(id).Where(slot => Allowed(slot).Contains(part)).Select(slot => (id, slot)))
            .ToList();

    private void Add9a91SuppressorMounts()
    {
        var suppressor = new MongoId("64527a3a7da7133e5a09ca99");
        var mount6p29m = new MongoId("59eb7ebe86f7740b373438ce");
        var mountCombo = new MongoId("5a9fc7e6a2750c0032157184");
        // Use the slot the suppressor already has, preferring one for mounts
        var slot = SlotsOf(suppressor)
            .OrderByDescending(s => s.Name?.Contains("mount", StringComparison.OrdinalIgnoreCase) == true)
            .FirstOrDefault();
        if (slot is null)
        {
            logger.Warning("[WeaponTweaks] The 9A-91 suppressor has no slot for the mounts");
            return;
        }

        var filter = slot.Properties.Filters.First().Filter;
        foreach (var mount in new[] { mount6p29m, mountCombo })
        {
            filter.Add(mount);
            ClearConflict(suppressor, mount);
        }
    }

    // A second slot for the 2.5 inch rail on the 9A-91 TTS handguard. The client places it on the other side
    private void AddTtsSecondRail()
    {
        const string newName = "mod_mount_007";
        var handguard = new MongoId("688b79b5eb234c75d900e050");
        if (!templateTable.Items.TryGetValue(handguard, out var item))
        {
            logger.Warning("[WeaponTweaks] TTS handguard not found");
            return;
        }

        var slots = SlotsOf(handguard).ToList();
        // The other mounting slot is the top rail, which takes sights. The 2.5 inch rail does not
        var rails = slots
            .Where(s => s.Name?.StartsWith("mod_foregrip") != true && s.Name != newName)
            .Where(s => !Allowed(s).Any(part => SlotsOf(part).Any(x => x.Name?.StartsWith("mod_scope") == true)))
            .ToList();
        if (rails.Count != 1 || slots.Any(s => s.Name == newName))
        {
            logger.Warning("[WeaponTweaks] TTS 2.5 inch rail slot not identified. Slots: " +
                           string.Join(", ", slots.Select(s => s.Name)));
            return;
        }

        var source = rails[0];
        var filter = source.Properties.Filters.First();
        slots.Add(source with
        {
            Name = newName,
            Id = SlotId(handguard, newName),
            Parent = handguard,
            Required = false,
            Properties = source.Properties with { Filters = [filter with { Filter = [.. filter.Filter] }] },
        });
        item.Properties.Slots = slots;
    }

    private void Add9mmMuzzles()
    {
        // Everything any 9x19 gun can mount on a muzzle, directly or through another part
        var muzzles = new HashSet<MongoId>
        {
            new("5b3a16655acfc40016387a2a"), // Yankee Hill Annihilator
        };
        var visited = new HashSet<MongoId>();
        var queue = new Queue<MongoId>(templateTable.Items
            .Where(pair => pair.Value.Properties?.AmmoCaliber == "Caliber9x19PARA")
            .Select(pair => pair.Key));
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!visited.Add(id))
            {
                continue;
            }

            foreach (var slot in SlotsOf(id))
            {
                var isMuzzle = slot.Name?.StartsWith("mod_muzzle") == true;
                if (!isMuzzle && slot.Name is not ("mod_barrel" or "mod_reciever"))
                {
                    continue;
                }

                foreach (var part in Allowed(slot))
                {
                    if (isMuzzle)
                    {
                        muzzles.Add(part);
                    }

                    queue.Enqueue(part);
                }
            }
        }

        // 9x19 parts that do not suit these guns
        muzzles.ExceptWith(
        [
            new MongoId("5cf6935bd7f00c06585fb791"), // TACCOM Carbine Brake
            new MongoId("58949dea86f77409483e16a8"), // MPX A2 flash hider
            new MongoId("5c6beec32e221601da3578f2"), // P226 TJ's Custom compensator
            new MongoId("587de5ba2459771c0f1e8a58"), // P226 thread protector
            new MongoId("5926e16e86f7742f5a0f7ecb"), // MP5 3-lug adapter
            new MongoId("5c0000c00db834001a6697fc"), // MP5 Navy 3-lug adapter
            new MongoId("5c07c5ed0db834001b73571c"), // MP5 Noveske-style muzzle brake
            new MongoId("615d8df08004cc50514c3236"), // MP5 B&T QD muzzle brake
            new MongoId("5926d33d86f77410de68ebc0"), // MP5SD suppressor
            new MongoId("5de8f237bbaf010b10528a70"), // MP9 suppressor mount
            new MongoId("5de8f2d5b74cd90030650c72"), // MP9 suppressor
            new MongoId("58aeac1b86f77457c419f475"), // MPX-SD suppressor
            new MongoId("676149d8e889e1972605d6be"), // MPX Ronin 12 inch suppressor
            new MongoId("676149c5062e6212f5058c36"), // MPX Ronin 8 inch suppressor
            new MongoId("6699370c57df3e2b4e0a0dab"), // UZI barrel shroud
            new MongoId("6698c9aa36ba38d29101770f"), // UZI barrel nut
            new MongoId("6698c9ba29e062525d0ad8b1"), // UZI 3-lug barrel nut
            new MongoId("6698c9c636ba38d291017711"), // UZI thread protector
            new MongoId("66993733f74fef4dfd0b04ff"), // UZI suppressor
            new MongoId("668670e3fb75ee4a5e02eb16"), // UZI PRO barrel nut
            new MongoId("668670f52a2296a8d909963c"), // UZI PRO thread protector
            new MongoId("5a70366c8dc32e001207fb06"), // Glock Double Diamond flash hider
            new MongoId("5a6b592c8dc32e00094b97bf"), // Glock Double Diamond thread protector
            new MongoId("5a7ad0c451dfba0013379712"), // Glock CARVER 4 port compensator
            new MongoId("5a7037338dc32e000d46d257"), // Glock CARVER 3 port compensator
            new MongoId("5a7ad1fb51dfba0013379715"), // Glock Lone Wolf LWD-COMP9
            new MongoId("5a705e128dc32e000d46d258"), // Glock AlphaWolf compensator
            new MongoId("5a6b585a8dc32e5a9c28b4f1"), // Glock AlphaWolf thread protector
            new MongoId("5a7b32a2e899ef00135e345a"), // Glock G4 SlideComp
            new MongoId("5a6b59a08dc32e000b452fb7"), // Glock SAI thread protector
            new MongoId("5cadc390ae921500126a77f1"), // M9A3 thread protector
            new MongoId("5fbbc3324e8a554c40648348"), // Vector flash hider
            new MongoId("5fbbc34106bde7524f03cbe9"), // Vector thread protector
            new MongoId("5c7955c22e221644f31bfd5e"), // Gemtech ONE, which goes on through its mount
            new MongoId("602a97060ddce744014caf6f"), // PL-15 suppressor
        ]);

        MongoId[] guns = [new("644674a13d52156624001fbc"), new("645e0c6b3b381ede770e1cc9")]; // 9A-91, VSK-94
        foreach (var gun in guns)
        {
            // The muzzle slot may sit on the gun or on its barrel
            var hosts = SlotsOf(gun).Where(x => x.Name == "mod_barrel").SelectMany(Allowed).Prepend(gun).ToList();
            var slots = hosts.SelectMany(id => SlotsOf(id))
                .Where(x => x.Name?.StartsWith("mod_muzzle") == true)
                .ToList();
            if (slots.Count == 0)
            {
                logger.Warning($"[WeaponTweaks] No muzzle slot found on {gun}");
                continue;
            }

            foreach (var slot in slots)
            {
                var filter = slot.Properties.Filters.First().Filter;
                foreach (var muzzle in muzzles.Where(templateTable.Items.ContainsKey))
                {
                    filter.Add(muzzle);
                    hosts.ForEach(host => ClearConflict(host, muzzle));
                }
            }
        }
    }

    // Copies what the donors accept into the target, slot by slot, adding missing slots
    private void MergeSlots(MongoId targetId, IEnumerable<MongoId> donorIds, Func<string?, MongoId, bool>? include = null)
    {
        if (!templateTable.Items.TryGetValue(targetId, out var target))
        {
            logger.Warning($"[WeaponTweaks] Item {targetId} not found");
            return;
        }

        var slots = SlotsOf(targetId).ToList();

        foreach (var donorSlot in donorIds.SelectMany(id => SlotsOf(id)).ToList())
        {
            var parts = Allowed(donorSlot)
                .Where(part => include is null || include(donorSlot.Name, part))
                .ToList();
            if (parts.Count == 0)
            {
                continue;
            }

            var slot = slots.FirstOrDefault(s => s.Name == donorSlot.Name);
            if (slot is null)
            {
                var source = donorSlot.Properties.Filters.First();
                slot = donorSlot with
                {
                    Id = SlotId(targetId, donorSlot.Name),
                    Parent = targetId,
                    Required = false,
                    Properties = donorSlot.Properties with
                    {
                        Filters = [source with { Filter = [] }],
                    },
                };
                slots.Add(slot);
            }

            var filter = slot.Properties.Filters.First().Filter;
            foreach (var part in parts)
            {
                filter.Add(part);
                ClearConflict(targetId, part);
            }
        }

        target.Properties.Slots = slots;
    }

    private void AddConflict(MongoId a, MongoId b)
    {
        if (!templateTable.Items.TryGetValue(a, out var first) || !templateTable.Items.TryGetValue(b, out var second))
        {
            logger.Warning("[WeaponTweaks] Conflict items not found");
            return;
        }

        (first.Properties.ConflictingItems ??= []).Add(b);
        (second.Properties.ConflictingItems ??= []).Add(a);
    }

    private IEnumerable<Slot> SlotsOf(MongoId id) =>
        templateTable.Items.TryGetValue(id, out var item) ? item.Properties.Slots ?? [] : [];

    private static IEnumerable<MongoId> Allowed(Slot slot) =>
        slot.Properties.Filters.SelectMany(f => f.Filter);

    private void ClearConflict(MongoId a, MongoId b)
    {
        if (templateTable.Items.TryGetValue(a, out var first))
        {
            first.Properties.ConflictingItems?.Remove(b);
        }

        if (templateTable.Items.TryGetValue(b, out var second))
        {
            second.Properties.ConflictingItems?.Remove(a);
        }
    }

    // Same ID on every server start
    private static MongoId SlotId(MongoId parent, string? name) =>
        new(Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{parent}{name}")))[..24].ToLowerInvariant());
}
