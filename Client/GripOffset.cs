using System;
using System.Collections.Generic;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Foregrips sit too far forward on the RSh-12, and on the UM3 while it is on a Glock 18C, so move them back
    internal static class GripOffset
    {
        // Metres
        private const float Um3Back = 0.0095f;
        private const float RshBack = 0.0600939f;

        private static readonly Dictionary<int, (Transform Grip, Vector3 Position)> _moved = new();

        internal static void PlaceNow(Gun gun)
        {
            if (!HasGrips(gun))
            {
                return;
            }

            foreach (var root in gun.Roots())
            {
                Move(root, gun.IsRsh, Back(gun), new HashSet<int>());
            }
        }

        internal static void PlaceAll()
        {
            var placed = new HashSet<int>();
            foreach (var gun in GunTracker.Guns)
            {
                if (!HasGrips(gun))
                {
                    continue;
                }

                foreach (var root in gun.Roots())
                {
                    Move(root, gun.IsRsh, Back(gun), placed);
                }
            }

            Restore(placed);
        }

        private static bool HasGrips(Gun gun) => gun.IsGlock || gun.IsRsh;

        private static float Back(Gun gun) => gun.IsRsh ? RshBack : Um3Back;

        private static bool Starts(Transform node, string text) =>
            node.name.StartsWith(text, StringComparison.OrdinalIgnoreCase);

        private static void Move(Transform node, bool movesGrips, float back, HashSet<int> placed)
        {
            for (var i = 0; i < node.childCount; i++)
            {
                var child = node.GetChild(i);
                if (!movesGrips || !Starts(child, "foregrip_"))
                {
                    Move(child, movesGrips || Starts(child, "mount_glock_um_tactical_um3"), back, placed);
                    continue;
                }

                var id = child.GetInstanceID();
                if (!_moved.TryGetValue(id, out var original))
                {
                    original = (child, child.localPosition);
                    _moved[id] = original;
                }

                // Every attachment model points its Z axis at the muzzle
                child.localPosition = original.Position + child.localRotation * Vector3.back * back;
                placed.Add(id);
            }
        }

        // The game reuses models, so put a grip back once it leaves the gun
        private static void Restore(HashSet<int> placed)
        {
            var gone = new List<int>();
            foreach (var pair in _moved)
            {
                if (placed.Contains(pair.Key))
                {
                    continue;
                }

                if (pair.Value.Grip != null)
                {
                    pair.Value.Grip.localPosition = pair.Value.Position;
                }

                gone.Add(pair.Key);
            }

            gone.ForEach(id => _moved.Remove(id));
        }
    }
}
