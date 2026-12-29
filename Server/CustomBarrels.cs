using System.Security.Cryptography;
using System.Text;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace WeaponTweaks;

// Creates and sells the barrels this mod adds
[Injectable]
public class CustomBarrels(ISptLogger<CustomBarrels> logger, TradersTable traders, CustomItemService customItems)
{
    private static readonly MongoId Roubles = new("5449016a4bdc2d6f028b456f");

    internal bool Create(MongoId id, MongoId clone, string name, string fullName, string shortName, string description,
        double price, TemplateItemProperties properties)
    {
        var result = customItems.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = clone,
            NewId = id,
            ParentId = new MongoId("555ef6e44bdc2de9068b457e"), // barrels
            NewItemName = name,
            OverrideProperties = properties,
            AddToHandbook = true,
            HandbookParentId = "5b5f75c686f774094242f19f", // barrels
            HandbookPriceRoubles = price,
            AddToFleaPriceDb = true,
            FleaPriceRoubles = price * 2,
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["en"] = new() { Name = fullName, ShortName = shortName, Description = description },
            },
        }, typeof(CustomBarrels).Assembly);
        if (result.Success)
        {
            return true;
        }

        logger.Error($"[WeaponTweaks] {fullName} could not be created: {string.Join(", ", result.Errors ?? [])}");
        return false;
    }

    internal void Sell(MongoId barrel, MongoId trader, double price)
    {
        if (!traders.TryGetValue(trader, out var seller) || seller.Assort is null)
        {
            logger.Warning($"[WeaponTweaks] Trader {trader} not found, barrel {barrel} is not sold");
            return;
        }

        var offer = StableId($"{trader}{barrel}");
        seller.Assort.Items.Add(new Item
        {
            Id = offer,
            Template = barrel,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd
            {
                StackObjectsCount = 1000,
                UnlimitedCount = true,
                BuyRestrictionMax = 5,
                BuyRestrictionCurrent = 0,
            },
        });
        seller.Assort.BarterScheme[offer] = [[new BarterScheme { Type = "ItemRequirement", Count = price, Template = Roubles }]];
        seller.Assort.LoyalLevelItems[offer] = 1;
    }

    // Same ID on every server start
    internal static MongoId StableId(string text) =>
        new(Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(text)))[..24].ToLowerInvariant());
}
