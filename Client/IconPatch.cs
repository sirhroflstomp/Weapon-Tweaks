using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Item pictures are taken as soon as the model loads, so move the parts just before that
    public abstract class IconPatch : ModulePatch
    {
        private static bool _reported;

        protected static MethodBase Method(string name) =>
            typeof(ItemIconCreator).GetMethod(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        protected static void PlaceParts(GameObject model)
        {
            try
            {
                var prefab = model == null ? null : model.GetComponentInChildren<WeaponPrefab>(true);
                var gun = prefab == null ? null : GunTracker.Track(prefab);
                if (gun == null)
                {
                    return;
                }

                VskStockPosition.PlaceNow(gun);
                Mount6p29mAdjust.PlaceNow(gun);
                PbGripOffset.PlaceNow(gun);
                GripOffset.PlaceNow(gun);
                SaigaBarrel.PlaceNow(gun);
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Item picture: {ex}");
                }
            }
        }
    }

    public class IconPivotPatch : IconPatch
    {
        protected override MethodBase GetTargetMethod() => Method(nameof(ItemIconCreator.PoseModelByPivot));

        [PatchPrefix]
        private static void Prefix(GameObject __0) => PlaceParts(__0);
    }

    public class IconBoundsPatch : IconPatch
    {
        protected override MethodBase GetTargetMethod() => Method(nameof(ItemIconCreator.PoseModelByBounds));

        [PatchPrefix]
        private static void Prefix(GameObject __0) => PlaceParts(__0);
    }
}
