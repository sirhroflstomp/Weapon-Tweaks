using System;
using System.Collections.Generic;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Resizes the 6P29M while it is on a 9A-91 or VSK-94
    internal static class Mount6p29mAdjust
    {
        private static readonly Vector3 Size = new(1.05f, 1.05f, 1f);

        private static readonly Dictionary<int, (Transform Part, Vector3 Position, Quaternion Rotation, Vector3 Scale)> _changed = new();

        internal static void PlaceNow(Gun gun)
        {
            if (!gun.Is9a91)
            {
                return;
            }

            foreach (var root in gun.Roots())
            {
                Search(root, new HashSet<int>());
            }
        }

        internal static void PlaceAll()
        {
            var seen = new HashSet<int>();
            foreach (var gun in GunTracker.Guns)
            {
                if (!gun.Is9a91)
                {
                    continue;
                }

                foreach (var root in gun.Roots())
                {
                    Search(root, seen);
                }
            }

            Restore(seen);
        }

        private static bool Has(Transform node, string text) =>
            node.name.Contains(text, StringComparison.OrdinalIgnoreCase);

        private static void Search(Transform node, HashSet<int> seen)
        {
            for (var i = 0; i < node.childCount; i++)
            {
                var child = node.GetChild(i);
                if (Has(child, "6p29"))
                {
                    Apply(child, seen);
                }
                else
                {
                    Search(child, seen);
                }
            }
        }

        private static void Apply(Transform part, HashSet<int> seen)
        {
            var id = part.GetInstanceID();
            if (!_changed.TryGetValue(id, out var original))
            {
                original = (part, part.localPosition, part.localRotation, part.localScale);
                _changed[id] = original;
            }

            part.localScale = Vector3.Scale(original.Scale, Size);
            seen.Add(id);
        }

        // The game reuses models, so put a mount back once it leaves the 9A-91
        private static void Restore(HashSet<int> seen)
        {
            var gone = new List<int>();
            foreach (var pair in _changed)
            {
                if (seen.Contains(pair.Key))
                {
                    continue;
                }

                var part = pair.Value.Part;
                if (part != null)
                {
                    part.localPosition = pair.Value.Position;
                    part.localRotation = pair.Value.Rotation;
                    part.localScale = pair.Value.Scale;
                }

                gone.Add(pair.Key);
            }

            gone.ForEach(id => _changed.Remove(id));
        }
    }
}
