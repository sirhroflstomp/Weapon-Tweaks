using System;
using EFT.InventoryLogic;

namespace WeaponTweaks.Client
{
    // The MP-133, MP-153 and MP-155 with a 355mm barrel
    internal static class MpRules
    {
        internal const string Mp133 = "54491c4f4bdc2db1078b4568";
        internal const string Mp153 = "56dee2bdd2720bc8328b4567";
        internal const string Mp155 = "606dae0ab0e443224b421bb7";
        private const string GripAdapter = "5bfe7fb30db8340018089fed"; // Taktika Tula 12003
        private const string FourShell = "56deee15d2720bee328b4567";

        // Every magazine but the 4-shell one reaches past the muzzle, where a suppressor would run into it.
        // Looks at the gun as it would be with the part fitted
        internal static bool Blocks(Item gun, string id, Item item)
        {
            var isBarrel = id == "mod_barrel";
            var isMagazine = id == "mod_magazine";
            if (!isBarrel && !isMagazine && id != "mod_muzzle")
            {
                return false;
            }

            var barrel = isBarrel ? item : M870Rules.Part(gun, "mod_barrel");
            if (!IsShort(barrel) || !M870Rules.HasSuppressor(isMagazine ? barrel : item))
            {
                return false;
            }

            var magazine = isMagazine ? item : M870Rules.Part(gun, "mod_magazine");
            return magazine != null && !IsFourShell(magazine);
        }

        internal static bool FitsPistolSlot(Item gun)
        {
            var grip = M870Rules.Part(gun, "mod_stock");
            return IsShort(M870Rules.Part(gun, "mod_barrel")) && IsFourShell(M870Rules.Part(gun, "mod_magazine")) && grip != null && !HasStock(grip) &&
                   (grip.StringTemplateId != GripAdapter || M870Rules.Part(grip, "mod_stock") != null);
        }

        internal static bool IsShort(Item barrel) => barrel?.StringTemplateId is MpBarrel.Plain or MpBarrel.Ribbed;

        internal static bool IsFourShell(Item magazine) => magazine?.StringTemplateId == FourShell;

        // A pistol grip does not make the gun any longer, but it can carry a stock that does
        internal static bool HasStock(Item part)
        {
            if (part.Template.ExtraSizeRight > 0)
            {
                return true;
            }

            var compound = part.TryCast<CompoundItem>();
            if (compound == null)
            {
                return false;
            }

            foreach (var slot in compound.Slots)
            {
                var fitted = slot.ContainedItem;
                if (fitted != null && slot.ID.StartsWith("mod_stock", StringComparison.Ordinal) && HasStock(fitted))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
