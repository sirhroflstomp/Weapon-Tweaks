using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace WeaponTweaks;

// MP-133 barrels as short as the M870's 355mm one, with and without a rib, for the MP-133, MP-153 and MP-155
[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class MpBarrels(ISptLogger<MpBarrels> logger, TemplateTable templateTable, CustomBarrels barrels) : IOnLoad
{
    // The client shortens the 510mm models for these
    internal static readonly MongoId Plain = new("6b0f3c51a7d24e8f90c1b355");
    internal static readonly MongoId Ribbed = new("6b0f3c51a7d24e8f90c1b356");

    private static readonly MongoId Plain510 = new("55d4491a4bdc2d882f8b456e");
    private static readonly MongoId Ribbed510 = new("560835c74bdc2dc8488b456f");
    private static readonly MongoId Jaeger = new("5c0647fdd443bc2504c2d371");

    private static readonly MongoId[] Guns =
    [
        new("54491c4f4bdc2db1078b4568"), // MP-133
        new("56dee2bdd2720bc8328b4567"), // MP-153
        new("606dae0ab0e443224b421bb7"), // MP-155
    ];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        // The items always exist, so a profile that owns one still loads with the option off
        var created = Create(Plain, Plain510, "barrel_mr133_355mm", "MP-133 12ga 355mm barrel", "MP133 355mm",
            "A shortened 355mm barrel for MP-133 12 gauge shotguns.", 3900, 0.6, -2);
        created &= Create(Ribbed, Ribbed510, "barrel_mr133_355mm_plank", "MP-133 12ga 355mm barrel with rib", "MP133 355mm rib",
            "A shortened 355mm barrel with a wide upper rib for MP-133 12 gauge shotguns.", 3950, 0.65, 0);
        if (!created || !ModConfig.Load(text => logger.Warning(text)).MpShortBarrels)
        {
            return Task.CompletedTask;
        }

        foreach (var gun in Guns)
        {
            var slot = templateTable.Items[gun].Properties.Slots?.FirstOrDefault(slot => slot.Name == "mod_barrel");
            if (slot is null)
            {
                logger.Error($"[WeaponTweaks] No barrel slot found on {gun}, the 355mm barrels do not fit it");
                continue;
            }

            slot.Properties.Filters.First().Filter.UnionWith([Plain, Ribbed]);
        }

        barrels.Sell(Plain, Jaeger, 5100);
        barrels.Sell(Ribbed, Jaeger, 5200);
        return Task.CompletedTask;
    }

    private bool Create(MongoId id, MongoId source, string name, string fullName, string shortName, string description,
        double price, double weight, double ergonomics)
    {
        var slots = templateTable.Items[source].Properties.Slots ?? [];
        return barrels.Create(id, source, name, fullName, shortName, description, price, new TemplateItemProperties
        {
            // Close to the M870's 355mm barrel, as the 510mm ones are to its 508mm
            Weight = weight,
            Ergonomics = ergonomics,
            Recoil = -1,
            Velocity = 3.4,
            CenterOfImpact = 0.66,
            ShotgunDispersion = 1.6,
            DeviationMax = 9,
            DeviationCurve = 3,
            DurabilityBurnModificator = 0.86,
            HeatFactor = 0.96,
            CoolFactor = 1.02,
            Width = 2,
            ExtraSizeLeft = 0,
            Slots = [.. slots.Select(slot => slot with { Id = CustomBarrels.StableId($"{id}{slot.Name}"), Parent = id })],
        });
    }
}
