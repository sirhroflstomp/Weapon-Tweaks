using System;
using System.Collections.Generic;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Moves PM grips while they are on a PB. The PB's own grip and grips on a PM are left alone.
    internal static class PbGripOffset
    {
        private const float Width = 1.2065728f;

        private static readonly Vector3 Offset = new(0f, -0.00093896716f, -0.0042253523f);

        private static readonly Dictionary<int, (Transform Grip, Vector3 Position, Vector3 Scale)> _moved = new();

        internal static void PlaceNow(Gun gun)
        {
            if (!gun.IsPb)
            {
                return;
            }

            foreach (var root in gun.Roots())
            {
                Move(root, new HashSet<int>());
            }
        }

        internal static void PlaceAll()
        {
            var onPb = new HashSet<int>();
            foreach (var gun in GunTracker.Guns)
            {
                if (!gun.IsPb)
                {
                    continue;
                }

                foreach (var root in gun.Roots())
                {
                    Move(root, onPb);
                }
            }

            Restore(onPb);
        }

        private static void Move(Transform node, HashSet<int> onPb)
        {
            var gripBone = node.name.StartsWith("mod_pistol", StringComparison.OrdinalIgnoreCase);
            for (var i = 0; i < node.childCount; i++)
            {
                var child = node.GetChild(i);
                if (!gripBone || !child.name.StartsWith("pistolgrip_", StringComparison.OrdinalIgnoreCase) ||
                    child.name.StartsWith("pistolgrip_pb", StringComparison.OrdinalIgnoreCase))
                {
                    Move(child, onPb);
                    continue;
                }

                var id = child.GetInstanceID();
                if (!_moved.TryGetValue(id, out var original))
                {
                    original = (child, child.localPosition, child.localScale);
                    _moved[id] = original;
                }

                child.localPosition = original.Position + Offset;
                child.localScale = new Vector3(original.Scale.x * Width, original.Scale.y, original.Scale.z);
                onPb.Add(id);
            }
        }

        // The game reuses models, so put a grip back once it leaves the PB
        private static void Restore(HashSet<int> onPb)
        {
            var gone = new List<int>();
            foreach (var pair in _moved)
            {
                if (onPb.Contains(pair.Key))
                {
                    continue;
                }

                var grip = pair.Value.Grip;
                if (grip != null)
                {
                    grip.localPosition = pair.Value.Position;
                    grip.localScale = pair.Value.Scale;
                }

                gone.Add(pair.Key);
            }

            gone.ForEach(id => _moved.Remove(id));
        }
    }
}
