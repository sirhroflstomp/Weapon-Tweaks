using System;
using EFT.InventoryLogic;

namespace WeaponTweaks.Client
{
    // The FD917 and UM3 fit several pistols, but only hold a foregrip on the Glock 18C
    internal static class GlockGripRules
    {
        private const string Glock18C = "5b1fa9b25acfc40018633c01";
        private const string Fd917 = "5a7ad74e51dfba0015068f45";
        private const string Um3 = "5a7b4900e899ef197b331a2a";

        internal static bool Blocks(Item gun, string template, Item owner, string id, Item item)
        {
            if (template == Glock18C)
            {
                return false;
            }

            var gripOnMount = owner.Pointer != gun.Pointer && IsMount(owner)
                ? item.TryCast<Foregrip>() != null
                : CanHoldMount(id) && HasGripOnMount(item);

            // Loose mounts are fine, they are checked again when they go on a gun
            return gripOnMount && gun.TryCast<Weapon>() != null;
        }

        // The mounts go straight on a pistol, on a rail or on the PM's tactical grip
        private static bool CanHoldMount(string id) =>
            id.StartsWith("mod_tactical", StringComparison.Ordinal) ||
            id.StartsWith("mod_mount", StringComparison.Ordinal) ||
            id.StartsWith("mod_pistol", StringComparison.Ordinal);

        private static bool IsMount(Item item) => item.StringTemplateId is Fd917 or Um3;

        private static bool HasGripOnMount(Item item)
        {
            var compound = item.TryCast<CompoundItem>();
            if (compound == null)
            {
                return false;
            }

            var mount = IsMount(item);
            foreach (var slot in compound.Slots)
            {
                var part = slot.ContainedItem;
                if (part != null && ((mount && part.TryCast<Foregrip>() != null) || HasGripOnMount(part)))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
