using System;
using System.Collections.Generic;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Places the 9A-91 stock on the VSK-94 and folds it.
    // The VSK-94 already plays the 9A-91 fold animation, but its skeleton has no bones for this stock,
    // so the stock's part of the animation is played here from the same keyframes
    internal static class VskStockPosition
    {
        private const string Hinge = "stock_axis";
        private const float FoldLength = 2.4333324f;
        private const float UnfoldLength = 2.7666664f;
        private const float SettleTime = 0.4f;

        // From the VSK-94's stock point to where the 9A-91 stock is hinged
        private static readonly Vector3 Offset = new(0f, 0.0600939f, 0.03004695f);

        // Seconds, degrees. From 9a91_stock_fold and 9a91_stock_unfold
        private static readonly (float Time, float Angle)[] FoldStock =
        {
            (0.608f, 0f), (0.669f, 5.03f), (0.730f, 23.32f), (0.791f, 49.86f), (0.852f, 83.73f), (0.912f, 121.61f),
            (0.973f, 153.57f), (1.034f, 180.69f), (1.460f, 182.41f), (1.521f, 185f),
        };

        private static readonly (float Time, float Angle)[] FoldHinge =
        {
            (0.487f, 0f), (0.547f, 0.58f), (0.608f, 2.72f), (0.669f, 2.84f), (0.730f, 8.47f), (0.791f, 21.60f),
            (0.852f, 37.90f), (0.912f, 53.32f), (0.973f, 66.40f), (1.034f, 77.81f), (1.095f, 74.46f), (1.156f, 75.25f),
            (1.217f, 78.51f), (1.277f, 80f), (1.460f, 80f), (1.521f, 74.25f), (1.582f, 79.02f), (1.642f, 80f),
        };

        private static readonly (float Time, float Angle)[] UnfoldStock =
        {
            (0.484f, 185f), (0.553f, 182.04f), (0.622f, 179.18f), (0.692f, 177.62f), (0.761f, 171.68f), (0.830f, 169.01f),
            (0.899f, 165.13f), (0.968f, 154.98f), (1.037f, 128.38f), (1.107f, 97.68f), (1.176f, 66.48f), (1.245f, 61.18f),
            (1.383f, 61.18f), (1.452f, 45.14f), (1.522f, 6.36f), (1.591f, 0f),
        };

        private static readonly (float Time, float Angle)[] UnfoldHinge =
        {
            (1.245f, 80f), (1.314f, 71.50f), (1.383f, 40f), (1.660f, 40f), (1.729f, 30.93f), (1.798f, 0.52f), (1.867f, 0f),
        };

        private static readonly int FoldState = Animator.StringToHash("STOCK FOLD LEFT");
        private static readonly int UnfoldState = Animator.StringToHash("STOCK UNFOLD LEFT");

        internal class Fold
        {
            internal Transform Bone;
            internal Animator Animator;
            internal bool Known;
            internal bool Folded;
            internal float ChangedAt = -1f;
        }

        private class Placed
        {
            internal Transform Part;
            internal Transform Axis;
            internal Transform Bone;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }

        private static readonly List<Placed> _placed = new();

        internal static void PlaceNow(Gun gun)
        {
            if (gun.IsVsk)
            {
                Restore();
                Place(gun, false);
            }
        }

        // After the animation, every frame, so the stock never shows in the wrong place
        internal static void PlaceAll()
        {
            Restore();
            foreach (var gun in GunTracker.Guns)
            {
                if (gun.IsVsk)
                {
                    Place(gun, true);
                }
            }
        }

        private static void Place(Gun gun, bool onlyVisible)
        {
            var fold = gun.StockFold;
            if (fold.Bone == null)
            {
                foreach (var root in gun.Roots())
                {
                    fold.Bone = FindBone(root);
                    if (fold.Bone != null)
                    {
                        break;
                    }
                }

                if (fold.Bone == null)
                {
                    return;
                }
            }

            if (onlyVisible && !fold.Bone.gameObject.activeInHierarchy)
            {
                return;
            }

            var stock = Stock(fold.Bone);
            if (stock == null)
            {
                return;
            }

            Pose(gun, fold, out var angle, out var hinge);
            stock.Part.localPosition = stock.Position + Offset;
            stock.Part.localRotation = stock.Rotation * Quaternion.Euler(angle, 0f, 0f);
            if (stock.Axis != null)
            {
                stock.Axis.localRotation = Quaternion.Euler(hinge, 0f, 0f);
            }
        }

        private static Placed Stock(Transform bone)
        {
            foreach (var known in _placed)
            {
                if (known.Bone == bone)
                {
                    return known;
                }
            }

            for (var i = 0; i < bone.childCount; i++)
            {
                var child = bone.GetChild(i);
                if (!child.name.StartsWith("stock_9a91_kbp_9a91", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var placed = new Placed
                {
                    Part = child,
                    Axis = child.Find(Hinge),
                    Bone = bone,
                    Position = child.localPosition,
                    Rotation = child.localRotation,
                };
                _placed.Add(placed);
                return placed;
            }

            return null;
        }

        private static void Pose(Gun gun, Fold fold, out float angle, out float hinge)
        {
            if (Playing(gun, fold, out var folding, out var progress))
            {
                fold.Known = true;
                fold.Folded = folding;
                fold.ChangedAt = -1f;
                angle = folding ? At(FoldStock, progress * FoldLength) : At(UnfoldStock, progress * UnfoldLength);
                hinge = folding ? At(FoldHinge, progress * FoldLength) : At(UnfoldHinge, progress * UnfoldLength);
                return;
            }

            // The item can change just before the animation starts or after it ends, so give it a moment
            var item = gun.Item ?? gun.Prefab._weaponData;
            var folded = item != null && item.Folded;
            if (!fold.Known)
            {
                fold.Known = item != null;
                fold.Folded = folded;
            }
            else if (folded == fold.Folded)
            {
                fold.ChangedAt = -1f;
            }
            else if (fold.ChangedAt < 0f)
            {
                fold.ChangedAt = Time.unscaledTime;
            }
            else if (Time.unscaledTime - fold.ChangedAt > SettleTime)
            {
                fold.Folded = folded;
                fold.ChangedAt = -1f;
            }

            angle = fold.Folded ? 185f : 0f;
            hinge = fold.Folded ? 80f : 0f;
        }

        // Is the gun's fold or unfold animation running, and how far along is it?
        private static bool Playing(Gun gun, Fold fold, out bool folding, out float progress)
        {
            folding = false;
            progress = 0f;
            if (fold.Animator == null)
            {
                foreach (var root in gun.Roots())
                {
                    fold.Animator = root.GetComponentInChildren<Animator>(true);
                    if (fold.Animator != null)
                    {
                        break;
                    }
                }
            }

            var animator = fold.Animator;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized)
            {
                return false;
            }

            for (var layer = 0; layer < animator.layerCount; layer++)
            {
                if (animator.IsInTransition(layer) &&
                    Read(animator.GetNextAnimatorStateInfo(layer), out folding, out progress) ||
                    Read(animator.GetCurrentAnimatorStateInfo(layer), out folding, out progress))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Read(AnimatorStateInfo state, out bool folding, out float progress)
        {
            var hash = state.shortNameHash;
            folding = hash == FoldState;
            progress = Mathf.Clamp01(state.normalizedTime);
            return folding || hash == UnfoldState;
        }

        private static float At((float Time, float Angle)[] keys, float time)
        {
            if (time <= keys[0].Time)
            {
                return keys[0].Angle;
            }

            for (var i = 1; i < keys.Length; i++)
            {
                if (time < keys[i].Time)
                {
                    var from = keys[i - 1];
                    var to = keys[i];
                    return Mathf.Lerp(from.Angle, to.Angle, (time - from.Time) / (to.Time - from.Time));
                }
            }

            return keys[^1].Angle;
        }

        private static Transform FindBone(Transform node)
        {
            if (node.name.StartsWith("mod_stock", StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }

            for (var i = 0; i < node.childCount; i++)
            {
                var found = FindBone(node.GetChild(i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        // The game reuses models, so put a stock back once it leaves the VSK-94
        private static void Restore()
        {
            for (var i = _placed.Count - 1; i >= 0; i--)
            {
                var placed = _placed[i];
                if (placed.Part != null && placed.Bone != null && placed.Part.parent == placed.Bone)
                {
                    continue;
                }

                if (placed.Part != null)
                {
                    placed.Part.localPosition = placed.Position;
                    placed.Part.localRotation = placed.Rotation;
                    if (placed.Axis != null)
                    {
                        placed.Axis.localRotation = Quaternion.identity;
                    }
                }

                _placed.RemoveAt(i);
            }
        }
    }
}
