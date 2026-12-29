using EFT.InventoryLogic;

namespace WeaponTweaks.Client
{
    // The Salvo 12 and Hexagon 12K suppressors would run into the longer magazines on the shorter M870 barrels
    internal static class M870Rules
    {
        internal const string Gun = "5a7828548dc32e5a9c28b516";
        private const string Barrel325 = "5a787fdfc5856700142fdd9a";
        private const string Barrel355 = "5a787f25c5856700186c4ab9";
        private const string Barrel660 = "5a787fadc5856700155a6ca1";
        private const string SevenShell = "5a78830bc5856700137e4c90";
        private const string TenShell = "5a78832ec5856700155a6ca3";
        private const string Salvo = "5b363dd25acfc4001a598fd2";
        private const string Hexagon = "59c0ec5b86f77435b128bfca";

        // Looks at the gun as it would be with the part fitted
        internal static bool Blocks(Item gun, string id, Item item)
        {
            var isBarrel = id == "mod_barrel";
            var isMagazine = id == "mod_magazine";
            if (!isBarrel && !isMagazine && id != "mod_muzzle")
            {
                return false;
            }

            if (isMagazine ? !IsLong(item.StringTemplateId) : !HasSuppressor(item))
            {
                return false;
            }

            var barrel = isBarrel ? item : Part(gun, "mod_barrel");
            var magazine = (isMagazine ? item : Part(gun, "mod_magazine"))?.StringTemplateId;
            if (barrel == null || !IsLong(magazine) || (isMagazine && !HasSuppressor(barrel)))
            {
                return false;
            }

            // The game never allowed the 10 shell magazine with the Salvo 12, so only the 660mm gets it
            return magazine == TenShell
                ? barrel.StringTemplateId != Barrel660
                : barrel.StringTemplateId is Barrel325 or Barrel355;
        }

        private static bool IsLong(string magazine) => magazine is SevenShell or TenShell;

        internal static Item Part(Item item, string slotId)
        {
            var compound = item.TryCast<CompoundItem>();
            if (compound == null)
            {
                return null;
            }

            foreach (var slot in compound.Slots)
            {
                if (slot.ID == slotId)
                {
                    return slot.ContainedItem;
                }
            }

            return null;
        }

        internal static bool HasSuppressor(Item item)
        {
            if (item.StringTemplateId is Salvo or Hexagon)
            {
                return true;
            }

            var compound = item.TryCast<CompoundItem>();
            if (compound == null)
            {
                return false;
            }

            foreach (var slot in compound.Slots)
            {
                var part = slot.ContainedItem;
                if (part != null && HasSuppressor(part))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
