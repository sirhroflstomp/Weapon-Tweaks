using EFT.InventoryLogic;

namespace WeaponTweaks.Client
{
    // The Type-340 and Hedon S handguards reach past the 315mm barrel, which leaves no room for a suppressor
    internal static class SaigaRules
    {
        private const string Type340 = "6086b5731246154cad35d6c7";
        private const string HedonS = "6981f97f1d2e2070560b7277";

        internal const string Fa = "674fe9a75e51f1c47c04ec23";
        internal const string FaRedline = "6981d72ed009ad83920da43a";

        // Looks at the gun as it would be with the part fitted
        internal static bool Blocks(Item gun, string id, Item item)
        {
            var isBarrel = id == "mod_barrel";
            var isHandguard = id == "mod_handguard";
            if (!isBarrel && !isHandguard && id != "mod_muzzle")
            {
                return false;
            }

            if (isHandguard ? !IsLong(item) : !M870Rules.HasSuppressor(item))
            {
                return false;
            }

            var barrel = isBarrel ? item : M870Rules.Part(gun, "mod_barrel");
            return barrel?.StringTemplateId == SaigaBarrel.ShortItem &&
                   (isHandguard ? M870Rules.HasSuppressor(barrel) : IsLong(M870Rules.Part(gun, "mod_handguard")));
        }

        private static bool IsLong(Item handguard) => handguard?.StringTemplateId is Type340 or HedonS;
    }
}
