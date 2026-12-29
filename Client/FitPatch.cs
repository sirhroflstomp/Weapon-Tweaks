using System;
using System.Linq;
using System.Reflection;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Patching;

namespace WeaponTweaks.Client
{
    // Refuses parts that the item data alone cannot. The 9A-91 and VSK-94 rules are here, the others in their own files.
    // Those two take one foregrip, wherever it is. Tactical devices in a foregrip slot do not count
    public class FitPatch : ModulePatch
    {
        private const string A91 = "644674a13d52156624001fbc";
        internal static bool OneOnly;
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(Slot).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .First(method => method.Name == "CheckCompatibility" && method.GetParameters().Length == 1);

        [PatchPostfix]
        private static void Postfix(Slot __instance, Item __0, ref bool __result) =>
            Check(__instance, __0, ref __result);

        // Runs for every fit check in the game, so anything that cannot matter leaves early
        internal static void Check(Slot slot, Item item, ref bool allowed)
        {
            if (!allowed || item == null)
            {
                return;
            }

            try
            {
                var id = slot.ID;
                if (id == null || (id != "Holster" && !id.StartsWith("mod_", StringComparison.Ordinal)))
                {
                    return;
                }

                // Ammo, armour plates and so on
                var owner = item.TryCast<CompoundItem>() == null ? null : slot.ParentItem;
                if (owner == null)
                {
                    return;
                }

                if (id == HolsterRules.Holster)
                {
                    allowed = !HolsterRules.TooLong(item);
                    return;
                }

                // Few guns have rules, so find the gun first and only look through the part when it matters
                var gun = Root(owner);
                var template = gun.StringTemplateId;
                var blocked = template switch
                {
                    M870Rules.Gun => M870Rules.Blocks(gun, id, item) || HolsterRules.Blocks(gun, template, slot, id, item),
                    HolsterRules.Ks23 => HolsterRules.Blocks(gun, template, slot, id, item),
                    MpRules.Mp133 or MpRules.Mp153 or MpRules.Mp155 =>
                        MpRules.Blocks(gun, id, item) || HolsterRules.Blocks(gun, template, slot, id, item),
                    SaigaBarrel.Gun or SaigaRules.Fa or SaigaRules.FaRedline => SaigaRules.Blocks(gun, id, item),
                    A91 or VskRules.Vsk => BlocksOn9a91(gun, template, slot, id, item),
                    _ => false,
                };

                allowed = !blocked && !GlockGripRules.Blocks(gun, template, owner, id, item);
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Fit rules: {ex}");
                }
            }
        }

        private static bool BlocksOn9a91(Item gun, string template, Slot slot, string id, Item item)
        {
            // The VSK-94 does not fold with its own barrel, so unfold it before fitting that
            if (template == VskRules.Vsk && id == "mod_barrel" && item.StringTemplateId == VskRules.VskBarrel &&
                gun.TryCast<Weapon>()?.Folded == true)
            {
                return true;
            }

            // Leave out the part being moved and the part it replaces
            var grips = OneOnly ? Grips(item, IntPtr.Zero, IntPtr.Zero) : 0;
            return grips > 0 && grips + Grips(gun, item.Pointer, slot.ContainedItem?.Pointer ?? IntPtr.Zero) > 1;
        }

        // The gun the part is on, or the outermost part if it is not on a gun
        internal static Item Root(Item item)
        {
            for (var depth = 0; depth < 10 && item.TryCast<Weapon>() == null; depth++)
            {
                var parent = item.CurrentAddress?.Container?.TryCast<Slot>()?.ParentItem;
                if (parent == null)
                {
                    break;
                }

                item = parent;
            }

            return item;
        }

        // Foregrips in this part and everything on it
        private static int Grips(Item item, IntPtr moved, IntPtr replaced)
        {
            var count = item.TryCast<Foregrip>() != null ? 1 : 0;
            var compound = item.TryCast<CompoundItem>();
            if (compound == null)
            {
                return count;
            }

            foreach (var slot in compound.Slots)
            {
                var part = slot.ContainedItem;
                if (part != null && part.Pointer != moved && part.Pointer != replaced)
                {
                    count += Grips(part, moved, replaced);
                }
            }

            return count;
        }
    }

    // The game inlines the simpler check, so most fits are decided here
    public class FitConditionsPatch : ModulePatch
    {
        private static bool _busy;
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(Slot).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .First(method => method.Name == "CheckConditions" && method.GetParameters().Length == 3);

        // Rather than building the game's error result, offer the gun itself in place of the part:
        // it can never fit, so the game refuses it the usual way
        [PatchPrefix]
        private static void Prefix(Slot __instance, ref Item __0)
        {
            if (_busy || __0 == null)
            {
                return;
            }

            _busy = true;
            try
            {
                var allowed = true;
                FitPatch.Check(__instance, __0, ref allowed);
                if (!allowed)
                {
                    var owner = __instance.ParentItem;
                    if (owner != null)
                    {
                        __0 = FitPatch.Root(owner);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Fit rules: {ex}");
                }
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
