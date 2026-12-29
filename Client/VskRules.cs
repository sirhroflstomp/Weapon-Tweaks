using System;
using System.Linq;
using System.Reflection;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Patching;

namespace WeaponTweaks.Client
{
    // What the VSK-94 needs when it carries the 9A-91 stock
    internal static class VskRules
    {
        internal const string Vsk = "645e0c6b3b381ede770e1cc9";
        internal const string VskBarrel = "645123013d52156624001fd1";
        private const string VskStock = "6452519e3d52156624001fd5"; // includes its grip

        private static bool _reported;

        internal static bool Has(Item gun, string template)
        {
            var compound = gun.TryCast<CompoundItem>();
            if (compound == null)
            {
                return false;
            }

            foreach (var slot in compound.Slots)
            {
                if (slot.ContainedItem?.StringTemplateId == template)
                {
                    return true;
                }
            }

            return false;
        }

        // The game refuses to equip a gun with an empty required slot,
        // so the pistol grip is required unless the VSK-94's own stock is on
        internal static void UpdateGrip(CompoundItem gun)
        {
            try
            {
                if (gun == null || gun.StringTemplateId != Vsk)
                {
                    return;
                }

                var needed = !Has(gun, VskStock);
                foreach (var slot in gun.Slots)
                {
                    if (slot.ID == "mod_pistol_grip" && slot.Required != needed)
                    {
                        slot.Required = needed;
                    }
                }
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        internal static void Report(Exception ex)
        {
            if (!_reported)
            {
                _reported = true;
                Plugin.Logger.LogError($"VSK-94 rules: {ex}");
            }
        }
    }

    // No folding with the VSK-94 barrel. A gun that is already folded can still be unfolded
    public class VskFoldPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(ItemManipulator).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .First(method => method.Name == nameof(ItemManipulator.CanFold) && method.GetParameters().Length == 2);

        [PatchPostfix]
        private static void Postfix(Item __0, ref bool __result)
        {
            try
            {
                if (__result && __0 != null && __0.StringTemplateId == VskRules.Vsk &&
                    __0.TryCast<Weapon>()?.Folded == false && VskRules.Has(__0, VskRules.VskBarrel))
                {
                    __result = false;
                }
            }
            catch (Exception ex)
            {
                VskRules.Report(ex);
            }
        }
    }

    public class VskMissingPartsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(CompoundItem).GetProperty(nameof(CompoundItem.MissingVitalParts))?.GetGetMethod();

        [PatchPrefix]
        private static void Prefix(CompoundItem __instance) => VskRules.UpdateGrip(__instance);
    }

    public class VskRequiredPartsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(CompoundItem).GetProperty(nameof(CompoundItem.VitalParts))?.GetGetMethod();

        [PatchPrefix]
        private static void Prefix(CompoundItem __instance) => VskRules.UpdateGrip(__instance);
    }

    public class VskEquipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(Inventory).GetMethod(nameof(Inventory.HasMissingVitalParts), BindingFlags.Static | BindingFlags.Public);

        [PatchPrefix]
        private static void Prefix(CompoundItem __0) => VskRules.UpdateGrip(__0);
    }
}
