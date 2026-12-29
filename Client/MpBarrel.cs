using System;
using System.Collections.Generic;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // The 355mm MP-133 barrels borrow the 510mm models, and this takes the extra length out of them.
    // The game reuses models, so they are put back when a real 510mm barrel gets one
    internal static class MpBarrel
    {
        private class Original
        {
            internal Transform Model;
            internal readonly List<(MeshFilter Filter, Mesh Mesh)> Meshes = new();
            internal readonly List<(Transform Point, Vector3 Position)> Points = new();
            internal PreviewPivot Pivot;
            internal Vector3 PivotPosition;
        }

        internal const string Plain = "6b0f3c51a7d24e8f90c1b355";
        internal const string Ribbed = "6b0f3c51a7d24e8f90c1b356";

        private const string Model = "barrel_mr133_510mm";
        private const string Mark = "_weapontweaks_355mm";

        // Metres in front of the receiver. The muzzle ends up where the M870's 355mm barrel has it.
        // Everything past the front keeps its shape, and only the bare tube between front and rear gets shorter
        private const float Muzzle = 0.354f;
        private const float Front = 0.44f;
        private const float Rear = 0.11f;

        // The posts under the rib. Six of the ten are left, a little further apart to come out even
        private const float FirstPost = 0.4221f;
        private const float PostSpacing = 0.0398f;
        private const float FrontPost = 0.462f;
        private const float NewSpacing = 0.042f;
        private const float RibEnd = 0.045f;
        private static readonly int[] KeptPosts = { 0, 2, 4, 6, 8, 9 };

        private static readonly string[] PointNames = { "fireport", "mod_muzzle", "muzzleflash_000", "mod_align_front" };

        private static readonly Dictionary<string, Mesh> Meshes = new();
        private static readonly Dictionary<string, (Mesh Mesh, float Shift)> Shortened = new(); // what each was made from
        private static readonly Dictionary<int, Original> Changed = new();
        private static bool _failed;

        internal static void Created(Transform model, string template)
        {
            var isShort = template is Plain or Ribbed;
            if (_failed || (!isShort && Shortened.Count == 0))
            {
                return;
            }

            if (!model.name.StartsWith(Model, StringComparison.OrdinalIgnoreCase))
            {
                if (isShort)
                {
                    _failed = true;
                    Plugin.Logger.LogError($"MP-133 355mm barrel: expected a {Model} model but got {model.name}, it is not shortened");
                }

                return;
            }

            try
            {
                if (!Changed.TryGetValue(model.GetInstanceID(), out var original))
                {
                    original = Read(model);
                }

                if (isShort)
                {
                    Shorten(original);
                }
                else
                {
                    Restore(model);
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                Restore(model);
                Plugin.Logger.LogError($"MP-133 355mm barrel: the model could not be shortened, it looks like the 510mm one. {ex}");
            }
        }

        // What the model looked like at full length
        private static Original Read(Transform model)
        {
            foreach (var gone in new List<int>(Changed.Keys))
            {
                if (Changed[gone].Model == null)
                {
                    Changed.Remove(gone);
                }
            }

            var original = new Original { Model = model, Pivot = model.GetComponent<PreviewPivot>() };
            var missing = Vector3.zero;
            for (var i = 0; i < model.childCount; i++)
            {
                var child = model.GetChild(i);
                if (Array.IndexOf(PointNames, child.name) >= 0)
                {
                    original.Points.Add((child, child.localPosition));
                    continue;
                }

                var filter = child.GetComponent<MeshFilter>();
                var mesh = filter == null ? null : filter.sharedMesh;
                if (mesh == null || !mesh.name.StartsWith(Model, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // The game also copies models that are already short
                if (Shortened.TryGetValue(mesh.name, out var full))
                {
                    mesh = full.Mesh;
                    missing = Vector3.forward * full.Shift;
                }

                original.Meshes.Add((filter, mesh));
            }

            for (var i = 0; i < original.Points.Count; i++)
            {
                original.Points[i] = (original.Points[i].Point, original.Points[i].Position + missing);
            }

            if (original.Pivot != null)
            {
                original.PivotPosition = original.Pivot.pivotPosition + missing / 2f;
            }

            Changed[model.GetInstanceID()] = original;
            return original;
        }

        private static void Shorten(Original original)
        {
            var length = original.Points.Find(point => point.Point.name == "mod_muzzle").Position.z;
            var shift = length - Muzzle;
            if (original.Meshes.Count == 0)
            {
                throw new InvalidOperationException($"No barrel found on {original.Model.name}");
            }

            foreach (var (filter, mesh) in original.Meshes)
            {
                filter.sharedMesh = Short(mesh, length, shift);
            }

            foreach (var (point, position) in original.Points)
            {
                point.localPosition = position + Vector3.back * shift;
            }

            if (original.Pivot != null)
            {
                original.Pivot.pivotPosition = original.PivotPosition + Vector3.back * (shift / 2f);
            }
        }

        private static void Restore(Transform model)
        {
            if (!Changed.Remove(model.GetInstanceID(), out var original))
            {
                return;
            }

            original.Meshes.ForEach(changed => changed.Filter.sharedMesh = changed.Mesh);
            original.Points.ForEach(moved => moved.Point.localPosition = moved.Position);
            if (original.Pivot != null)
            {
                original.Pivot.pivotPosition = original.PivotPosition;
            }
        }

        private static Mesh Short(Mesh source, float length, float shift)
        {
            var name = source.name + Mark;
            if (!Meshes.TryGetValue(name, out var mesh) || mesh == null)
            {
                Meshes[name] = mesh = SaigaBarrel.Guarded(() => Build(source, name, length, shift));
            }

            Shortened[name] = (source, shift);
            return mesh;
        }

        // The mesh points down its Y axis
        private static Mesh Build(Mesh source, string name, float length, float shift)
        {
            var edit = new MeshEdit(source);
            var far = edit.LowestOnSurface(vertex => edit.Position(vertex).y);
            var near = edit.LowestOnSurface(vertex => -edit.Position(vertex).y);
            var muzzle = 0f;
            foreach (var y in far)
            {
                muzzle = Math.Max(muzzle, -y);
            }

            if (Math.Abs(muzzle - length) > 0.002f || shift <= 0f || shift >= Front - Rear)
            {
                throw new InvalidOperationException($"Barrel not recognised, {muzzle} long with the muzzle at {length}");
            }

            // Each post is made of surfaces of its own
            bool IsPost(int vertex) => -far[vertex] < Front && near[vertex] > RibEnd;
            int Post(int vertex) => (int)Math.Round((FirstPost + far[vertex]) / PostSpacing - 0.1f);

            edit.RemoveTriangles((a, _, _) => IsPost(a) && Array.IndexOf(KeptPosts, Post(a)) < 0);
            for (var i = 0; i < edit.Count; i++)
            {
                ref var vertex = ref edit.Position(i);
                var forward = -vertex.y;
                if (IsPost(i))
                {
                    var post = Post(i);
                    var place = Array.IndexOf(KeptPosts, post) + 1;
                    forward += FrontPost - shift - NewSpacing * place - (FirstPost - PostSpacing * post);
                }
                else if (forward > Front)
                {
                    forward -= shift;
                }
                else if (forward > Rear)
                {
                    forward = Rear + (forward - Rear) * (Front - Rear - shift) / (Front - Rear);
                }

                vertex.y = -forward;
            }

            edit.Compact();
            return edit.Build(name, edit.Bounds());
        }
    }
}
