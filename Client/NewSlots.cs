using System;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Gives guns the attachment points for slots they never had, before the game looks for them
    public class NewSlotPatch : ModulePatch
    {
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(WeaponPrefab).GetMethod(nameof(WeaponPrefab.CreateObjectInstance),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        [PatchPrefix]
        private static void Prefix(WeaponPrefab __instance)
        {
            Add(__instance, false);
        }

        [PatchPostfix]
        private static void Postfix(WeaponPrefab __instance)
        {
            Add(__instance, true);
        }

        private static void Add(WeaponPrefab prefab, bool created)
        {
            try
            {
                var name = prefab.gameObject.name;
                Action<GameObject> addSlot;
                if (name.Contains(GunTracker.Saiga, StringComparison.OrdinalIgnoreCase))
                {
                    addSlot = SaigaBarrel.AddSlotBone;
                }
                else if (name.Contains(RshMuzzle.Gun, StringComparison.OrdinalIgnoreCase))
                {
                    addSlot = RshMuzzle.AddSlotBone;
                }
                else
                {
                    return;
                }

                if (created)
                {
                    addSlot(prefab._objectInstance);
                    return;
                }

                addSlot(prefab._weaponObject);
                addSlot(prefab._weaponObjectSimple);
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"New slots: {ex}");
                }
            }
        }
    }
}
