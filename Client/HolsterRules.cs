using System;
using EFT.InventoryLogic;

namespace WeaponTweaks.Client
{
    // The server lets some compact weapons in the pistol slot. The M870, KS-23M and MP shotguns only belong there while they are short
    internal static class HolsterRules
    {
        internal const string Holster = "Holster";
        internal const string Ks23 = "5e848cc2988a8701445df1e8";
        private const string Ks23ShortBarrel = "5e848d1c264f7c180b5e35a9"; // 510mm
        private const string Ks23LongBarrel = "5e848d2eea0a7c419c2f9bfd"; // 700mm
        private const string Ks23Grip = "5e848d99865c0f329958c83b";
        private const string Ks23Stock = "5e848db4681bea2ada00daa9"; // wooden

        // In inventory squares. The M870 is 3 long with a short barrel, a pistol grip and the 4-shell magazine
        private const int M870Length = 3;

        internal static bool TooLong(Item gun) => gun.StringTemplateId switch
        {
            M870Rules.Gun => Length(gun, null, null) > M870Length,
            Ks23 => M870Rules.Part(gun, "mod_barrel")?.StringTemplateId != Ks23ShortBarrel ||
                    M870Rules.Part(gun, "mod_stock")?.StringTemplateId != Ks23Grip,
            MpRules.Mp133 or MpRules.Mp153 or MpRules.Mp155 => !MpRules.FitsPistolSlot(gun),
            _ => false,
        };

        // Nor can it be made longer while it is there
        internal static bool Blocks(Item gun, string template, Slot slot, string id, Item item)
        {
            if (id is not ("mod_barrel" or "mod_magazine") && !id.StartsWith("mod_stock", StringComparison.Ordinal))
            {
                return false;
            }

            if (gun.CurrentAddress?.Container?.TryCast<Slot>()?.ID != Holster)
            {
                return false;
            }

            return template switch
            {
                M870Rules.Gun => Length(gun, slot, item) > M870Length,
                Ks23 => item.StringTemplateId is Ks23LongBarrel or Ks23Stock,
                _ => id switch
                {
                    "mod_barrel" => !MpRules.IsShort(item),
                    "mod_magazine" => !MpRules.IsFourShell(item),
                    _ => MpRules.HasStock(item),
                },
            };
        }

        // Inventory width of the gun without anything on the muzzle, as it would be with the new part fitted
        private static int Length(Item gun, Slot changed, Item newPart)
        {
            var left = 0;
            var right = 0;
            var forced = 0;
            Measure(gun, changed, newPart, ref left, ref right, ref forced);
            return gun.Template.Width + left + right + forced;
        }

        private static void Measure(Item item, Slot changed, Item newPart, ref int left, ref int right, ref int forced)
        {
            var compound = item.TryCast<CompoundItem>();
            if (compound == null)
            {
                return;
            }

            foreach (var slot in compound.Slots)
            {
                var part = changed != null && slot.Pointer == changed.Pointer ? newPart : slot.ContainedItem;
                if (part == null || slot.ID.StartsWith("mod_muzzle", StringComparison.Ordinal))
                {
                    continue;
                }

                var partLeft = part.Template.ExtraSizeLeft;
                var partRight = part.Template.ExtraSizeRight;
                if (part.Template.ExtraSizeForceAdd)
                {
                    forced += partLeft + partRight;
                }
                else
                {
                    left = Math.Max(left, partLeft);
                    right = Math.Max(right, partRight);
                }

                Measure(part, changed, newPart, ref left, ref right, ref forced);
            }
        }
    }
}
