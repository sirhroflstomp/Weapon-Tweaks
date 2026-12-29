using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace WeaponTweaks;

// A barrel slot for the Saiga-12, with its 430mm barrel and a shorter one.
// New items have to exist before profiles load, so this runs earlier than the rest of the mod
[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class SaigaBarrels(
    ISptLogger<SaigaBarrels> logger,
    TemplateTable templateTable,
    GlobalTable globals,
    TradersTable traders,
    BotTable bots,
    LocationTable locations,
    CustomBarrels barrels) : IOnLoad
{
    private const string SlotName = "mod_barrel";
    private const double FullWeight = 0.9;
    private const int BareLength = 2; // inventory squares, the 430mm barrel adds two, the 315mm barrel and the stock one

    internal static readonly MongoId FullBarrel = new("6b0f3c51a7d24e8f90c1b430");
    internal static readonly MongoId ShortBarrel = new("6b0f3c51a7d24e8f90c1b315");

    internal static readonly MongoId[] Guns =
    [
        new("576165642459773c7a400233"), // Saiga-12K
        new("674fe9a75e51f1c47c04ec23"), // Saiga-12K FA
        new("6981d72ed009ad83920da43a"), // Saiga-12K FA (Redline)
    ];

    // What used to be fitted to the gun and now goes on the barrel, with the name of its slot there
    private static readonly Dictionary<string, string> BarrelParts = new()
    {
        ["mod_muzzle"] = "mod_muzzle",
        ["mod_mount_001"] = "mod_mount", // UTG barrel mount, there is only room for it on the 430mm
    };

    private static readonly MongoId M870 = new("5a7828548dc32e5a9c28b516");
    private static readonly MongoId Mechanic = new("5a7c2eca46aef81a7ca2145d");

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        // The items always exist, so a profile that owns one still loads with the option off.
        // The client recognises the short barrel by its model
        var created = barrels.Create(FullBarrel, new MongoId("670fd0a8d8d4eae4790c8187"), "barrel_saiga12_izhmash_430mm_12g",
            "SOK-12 12ga 430mm barrel", "SOK12 430mm", "The standard 430mm barrel of the SOK-12 shotgun.", 4200,
            new TemplateItemProperties
            {
                // Everything the gun itself has, so this barrel does not change how it shoots
                Weight = FullWeight,
                Ergonomics = 0,
                Recoil = 0,
                Velocity = 0,
                CenterOfImpact = 0.6,
                ShotgunDispersion = 1,
                DeviationMax = 10,
                DeviationCurve = 2.5,
                DurabilityBurnModificator = 1,
                HeatFactor = 1,
                CoolFactor = 1,
                ExtraSizeLeft = 2,
                Slots = [],
                ConflictingItems = [],
            });
        created &= barrels.Create(ShortBarrel, new MongoId("670fd03dc424cf758f006946"), "barrel_saiga12_izhmash_315mm_12g",
            "SOK-12 12ga 315mm short barrel", "SOK12 315mm",
            "A shortened 315mm barrel for the SOK-12 shotgun.", 5600,
            new TemplateItemProperties
            {
                Weight = 0.65,
                Ergonomics = 4,
                Recoil = 3,
                Velocity = -2.2,
                CenterOfImpact = 0.68,
                ShotgunDispersion = 1.15,
                DeviationMax = 9,
                DeviationCurve = 3,
                DurabilityBurnModificator = 0.9,
                HeatFactor = 1.04,
                CoolFactor = 1.04,
                ExtraSizeLeft = 1,
                Slots = [],
                ConflictingItems = [],
            });

        if (!created || !ModConfig.Load(text => logger.Warning(text)).SaigaBarrels)
        {
            return Task.CompletedTask;
        }

        if (AddSlots())
        {
            FitDefaultBarrel();
            barrels.Sell(FullBarrel, Mechanic, 5250);
            barrels.Sell(ShortBarrel, Mechanic, 7000);
        }

        return Task.CompletedTask;
    }

    private bool AddSlots()
    {
        var source = templateTable.Items[M870].Properties.Slots?.FirstOrDefault(slot => slot.Name == SlotName);
        if (source is null)
        {
            logger.Error("[WeaponTweaks] M870 barrel slot not found, no barrel slot added to the Saiga-12");
            return false;
        }

        foreach (var gun in Guns)
        {
            var properties = templateTable.Items[gun].Properties;
            var slots = properties.Slots?.ToList() ?? [];
            foreach (var slot in slots.Where(slot => BarrelParts.ContainsKey(slot.Name ?? "")))
            {
                AddToBarrel(FullBarrel, slot);
                if (slot.Name == "mod_muzzle")
                {
                    AddToBarrel(ShortBarrel, slot);
                }
            }

            properties.Slots =
            [
                .. slots.Where(slot => !BarrelParts.ContainsKey(slot.Name ?? "")),
                source with
                {
                    Id = CustomBarrels.StableId($"{gun}{SlotName}"),
                    Parent = gun,
                    Required = true,
                    Properties = source.Properties with
                    {
                        Filters = [source.Properties.Filters.First() with { Filter = [FullBarrel, ShortBarrel] }],
                    },
                },
            ];
            properties.Weight -= FullWeight; // now part of the barrel
            properties.Width = BareLength;
        }

        return true;
    }

    // The three guns take the same parts, so the first one's slots do for all
    private void AddToBarrel(MongoId barrel, Slot slot)
    {
        var properties = templateTable.Items[barrel].Properties;
        var name = BarrelParts[slot.Name!];
        if (properties.Slots?.Any(existing => existing.Name == name) == true)
        {
            return;
        }

        properties.Slots =
        [
            .. properties.Slots ?? [],
            slot with { Id = CustomBarrels.StableId($"{barrel}{name}"), Name = name, Parent = barrel },
        ];
    }

    // Everything that comes with a complete gun
    private void FitDefaultBarrel()
    {
        foreach (var preset in globals.ItemPresets.Values)
        {
            Fit(preset.Items);
        }

        foreach (var trader in traders.Values)
        {
            Fit(trader.Assort?.Items);
        }

        foreach (var quest in templateTable.Quests.Values)
        {
            FitRewards(quest.Rewards?.Values.SelectMany(rewards => rewards));
        }

        foreach (var achievement in templateTable.Achievements)
        {
            FitRewards(achievement.Rewards);
        }

        // Loaded when a raid starts
        foreach (var property in typeof(LocationTable).GetProperties())
        {
            if (property.PropertyType == typeof(Location))
            {
                (property.GetValue(locations) as Location)?.LooseLoot?.AddTransformer(FitLoot);
            }
        }

        foreach (var inventory in bots.Types.Values.SelectMany(Inventories))
        {
            foreach (var gun in Guns)
            {
                if (inventory?.WeaponBuilds?.TryGetValue(gun, out var builds) == true)
                {
                    builds.ForEach(build => Fit(build.Items));
                }

                if (inventory?.Mods?.TryGetValue(gun, out var mods) == true)
                {
                    mods.TryAdd(SlotName, [FullBarrel]);
                    foreach (var (from, to) in BarrelParts)
                    {
                        if (mods.Remove(from, out var parts))
                        {
                            inventory.Mods.TryAdd(FullBarrel, []);
                            inventory.Mods[FullBarrel].TryAdd(to, []);
                            inventory.Mods[FullBarrel][to].UnionWith(parts);
                        }
                    }
                }

                if (inventory?.ModWeights?.TryGetValue(gun, out var weights) == true)
                {
                    weights.TryAdd(SlotName, new BotModSlotWeights
                    {
                        Empty = 0,
                        Items = new Dictionary<MongoId, double> { [FullBarrel] = 1 },
                    });
                    foreach (var (from, to) in BarrelParts)
                    {
                        if (weights.Remove(from, out var parts))
                        {
                            inventory.ModWeights.TryAdd(FullBarrel, []);
                            inventory.ModWeights[FullBarrel].TryAdd(to, parts);
                        }
                    }
                }
            }
        }
    }

    // Some bots have other loadouts for the harder raids
    private static IEnumerable<BotTypeInventory?> Inventories(BotType? bot) =>
        [bot?.BotInventory, .. bot?.DifficultyVariants?.Values.Select(variant => variant?.BotInventory) ?? []];

    private static void FitRewards(IEnumerable<Reward>? rewards)
    {
        foreach (var reward in rewards ?? [])
        {
            Fit(reward.Items);
        }
    }

    private static LooseLoot? FitLoot(LooseLoot? loot)
    {
        foreach (var template in (loot?.Spawnpoints ?? []).Select(point => point.Template))
        {
            var guns = template?.Items?.Where(item => Guns.Contains(item.Template)).ToList();
            if (guns is { Count: > 0 })
            {
                foreach (var part in template!.Items!)
                {
                    if (guns.Any(gun => gun.Id.ToString() == part.ParentId) && BarrelParts.TryGetValue(part.SlotId ?? "", out var slot))
                    {
                        part.ParentId = CustomBarrels.StableId($"{part.ParentId}{SlotName}");
                        part.SlotId = slot;
                    }
                }

                template.Items =
                [
                    .. template.Items,
                    .. guns.Select(gun => new SptLootItem
                    {
                        Id = CustomBarrels.StableId(gun.Id + SlotName),
                        Template = FullBarrel,
                        ParentId = gun.Id,
                        SlotId = SlotName,
                    }),
                ];
            }
        }

        return loot;
    }

    private static void Fit(List<Item>? items) => Fit(items, true);

    // Also moves what was on the gun itself over to its barrel. Returns how many guns changed
    internal static int Fit(List<Item>? items, bool addMissing)
    {
        var changed = 0;
        foreach (var gun in items?.Where(item => Guns.Contains(item.Template)).ToList() ?? [])
        {
            string parent = gun.Id;
            var parts = items!.Where(item => item.ParentId == parent && BarrelParts.ContainsKey(item.SlotId ?? "")).ToList();
            var barrel = items!.FirstOrDefault(item => item.ParentId == parent && item.SlotId == SlotName);
            if (parts.Count == 0 && (barrel is not null || !addMissing))
            {
                continue;
            }

            if (barrel is null)
            {
                barrel = new Item
                {
                    Id = CustomBarrels.StableId(parent + SlotName),
                    Template = FullBarrel,
                    ParentId = parent,
                    SlotId = SlotName,
                };
                items!.Add(barrel);
            }

            foreach (var part in parts)
            {
                part.SlotId = BarrelParts[part.SlotId!];
                part.ParentId = barrel.Id;
            }

            changed++;
        }

        return changed;
    }
}

// Saigas from before the mod have no barrel, and their muzzle device is on the gun, where the game can no longer find it.
// Barrels are only given out the first time, so a Saiga that is stripped later stays that way
[Injectable]
public class SaigaProfileFix(ISptLogger<SaigaProfileFix> logger) : SaveLoadRouter
{
    protected override List<HandledRoute> GetHandledRoutes() => [new("weapontweaks-saiga", false)];

    protected override SptProfile HandleLoadInternal(SptProfile profile)
    {
        if (!ModConfig.Load(_ => { }).SaigaBarrels)
        {
            return profile;
        }

        var lists = new List<List<Item>?>
        {
            profile.CharacterData?.PmcData?.Inventory?.Items,
            profile.CharacterData?.ScavData?.Inventory?.Items,
        };
        lists.AddRange(profile.UserBuildData?.WeaponBuilds?.Select(build => build.Items) ?? []);
        lists.AddRange(profile.UserBuildData?.EquipmentBuilds?.Select(build => build.Items) ?? []);
        lists.AddRange(profile.InsuranceList?.Select(insurance => insurance.Items) ?? []);
        lists.AddRange(profile.DialogueRecords?.Values.SelectMany(dialogue => dialogue.Messages ?? [])
            .Select(message => message.Items?.Data) ?? []);

        // The server notes its mods in the profile when the player logs in
        var firstTime = profile.SptData?.Mods?.Any(mod =>
            mod.Name == ModMetadata.ModName && mod.Author == ModMetadata.ModAuthor) != true;
        var changed = lists.Sum(items => SaigaBarrels.Fit(items, firstTime));
        if (changed > 0)
        {
            logger.Info($"[WeaponTweaks] Fitted the 430mm barrel to {changed} Saiga-12 in a profile");
        }

        return profile;
    }
}
