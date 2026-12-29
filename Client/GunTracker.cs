using System;
using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Attributes;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // A loaded model of one of the guns whose parts this mod moves
    internal class Gun
    {
        internal WeaponPrefab Prefab;
        internal int Id;
        internal bool IsVsk;
        internal bool IsPb;
        internal bool IsGlock;
        internal bool IsRsh;
        internal bool IsSaiga;
        internal bool Is9a91; // or VSK-94
        internal Transform ShortBarrel; // the gun model, while a Saiga has the short barrel
        internal readonly List<(Transform Bone, bool FromAk)> Covers = new(); // the dust cover point of a Saiga
        internal readonly VskStockPosition.Fold StockFold = new();
        internal Weapon Item;
        private int _parts;

        // The model leaves the prefab's own hierarchy while the gun is held, so look in both
        internal IEnumerable<Transform> Roots()
        {
            var root = Prefab.transform;
            yield return root;

            var model = Prefab._objectInstance;
            if (model != null && !model.transform.IsChildOf(root))
            {
                yield return model.transform;
            }
        }

        // Attaching or removing a part changes how many objects the model has
        internal bool PartsChanged()
        {
            var root = Prefab.transform;
            var parts = root.hierarchyCount;
            var model = Prefab._objectInstance;
            if (model != null && !model.transform.IsChildOf(root))
            {
                parts = parts * 31 + model.transform.hierarchyCount;
            }

            if (parts == _parts)
            {
                return false;
            }

            _parts = parts;
            return true;
        }

        internal void Recheck() => _parts = 0;
    }

    // The only part of the mod that runs every frame, and only while one of these guns is loaded.
    // Moves parts in the same frame the game attaches them, so they never show in the wrong place first
    public class PartWatcher : MonoBehaviour
    {
        // In case one part was swapped for another with the same number of objects
        private const float RecheckTime = 2f;

        private static PartWatcher _instance;
        private readonly HashSet<string> _reported = new();
        private float _next;

        public PartWatcher(IntPtr pointer) : base(pointer)
        {
        }

        private void Awake()
        {
            _instance = this;
            enabled = GunTracker.Guns.Count > 0;
        }

        internal static void Wake()
        {
            if (_instance != null && !_instance.enabled)
            {
                _instance.enabled = true;
            }
        }

        private void LateUpdate()
        {
            var guns = GunTracker.Guns;
            var changed = false;
            for (var i = guns.Count - 1; i >= 0; i--)
            {
                var gun = guns[i];
                if (gun.Prefab == null)
                {
                    guns.RemoveAt(i);
                    changed = true;
                }
                else if (gun.PartsChanged())
                {
                    changed = true;
                    Run("Saiga barrel", SaigaBarrel.PlaceNow, gun);
                }
            }

            // These also put parts back once they leave the gun
            if (changed || Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + RecheckTime;
                Run("6P29M", Mount6p29mAdjust.PlaceAll);
                Run("PB grip", PbGripOffset.PlaceAll);
                Run("Foregrip position", GripOffset.PlaceAll);
            }

            // The animations move these back every frame
            Run("VSK-94 stock", VskStockPosition.PlaceAll);
            foreach (var gun in guns)
            {
                if (gun.IsSaiga)
                {
                    Run("Saiga parts", SaigaBarrel.Hold, gun);
                }
            }

            if (guns.Count == 0)
            {
                enabled = false;
            }
        }

        // One gun going wrong should not stop the others
        [HideFromIl2Cpp]
        private void Run(string what, Action place)
        {
            try
            {
                place();
            }
            catch (Exception ex)
            {
                Report(what, ex);
            }
        }

        [HideFromIl2Cpp]
        private void Run(string what, Action<Gun> place, Gun gun)
        {
            try
            {
                place(gun);
            }
            catch (Exception ex)
            {
                Report(what, ex);
            }
        }

        [HideFromIl2Cpp]
        private void Report(string what, Exception ex)
        {
            if (_reported.Add(what))
            {
                Plugin.Logger.LogError($"{what}: {ex}");
            }
        }
    }

    // Remembers these guns as the game creates them, so nothing has to search every loaded object
    internal static class GunTracker
    {
        internal const string Saiga = "saiga12k";
        internal static readonly List<Gun> Guns = new();

        internal static Gun Track(WeaponPrefab prefab)
        {
            var name = prefab.gameObject.name;
            var vsk = name.Contains("vsk94", StringComparison.OrdinalIgnoreCase);
            var pb = name.Contains("tochmash_pb_", StringComparison.OrdinalIgnoreCase);
            var glock = name.Contains("glock_18c", StringComparison.OrdinalIgnoreCase);
            var saiga = name.Contains(Saiga, StringComparison.OrdinalIgnoreCase);
            var rsh = name.Contains(RshMuzzle.Gun, StringComparison.OrdinalIgnoreCase);
            var a91 = vsk || name.Contains("9a91", StringComparison.OrdinalIgnoreCase);
            if (!a91 && !pb && !glock && !saiga && !rsh)
            {
                return null;
            }

            var id = prefab.GetInstanceID();
            var gun = Guns.Find(known => known.Id == id);
            if (gun == null)
            {
                gun = new Gun { Prefab = prefab, Id = id, IsVsk = vsk, IsPb = pb, IsGlock = glock, IsRsh = rsh, IsSaiga = saiga, Is9a91 = a91 };
                Guns.Add(gun);
            }

            gun.Recheck();
            PartWatcher.Wake();
            return gun;
        }
    }

    public class GunEnabledPatch : ModulePatch
    {
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(WeaponPrefab).GetMethod(nameof(WeaponPrefab.OnEnable),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        [PatchPostfix]
        private static void Postfix(WeaponPrefab __instance)
        {
            try
            {
                GunTracker.Track(__instance);
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Gun tracking: {ex}");
                }
            }
        }
    }

    // Tells which item a gun model belongs to
    public class GunItemPatch : ModulePatch
    {
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(WeaponPrefab).GetMethod(nameof(WeaponPrefab.InitHotObjects),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        [PatchPostfix]
        private static void Postfix(WeaponPrefab __instance, Weapon __0)
        {
            try
            {
                var gun = GunTracker.Track(__instance);
                if (gun != null)
                {
                    gun.Item = __0;
                }
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Gun tracking: {ex}");
                }
            }
        }
    }
}
