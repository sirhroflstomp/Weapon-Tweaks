using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // The Saiga-12's barrel is part of the gun's own model, so the short barrel and the empty barrel slot
    // each use a changed copy of that model, and the barrel items show the piece that comes off it
    internal static class SaigaBarrel
    {
        private enum Barrel
        {
            Full,
            Short,
            None,
        }

        // Everything a borrowed AA-12 barrel model had before it was made to look like a Saiga's
        private class Original
        {
            internal readonly List<(MeshFilter Filter, Mesh Mesh, Material[] Materials)> Models = new();
            internal readonly List<(Transform Point, Vector3 Position)> Points = new();
            internal Transform Model;
            internal PreviewPivot Pivot;
            internal Vector3 PivotPosition;
        }

        private class Piece
        {
            internal Mesh Mesh;
            internal Material[] Materials;
            internal Bounds Bounds;
        }

        internal const string Gun = "576165642459773c7a400233";
        private const string FullItem = "6b0f3c51a7d24e8f90c1b430";
        internal const string ShortItem = "6b0f3c51a7d24e8f90c1b315";

        private const string Slot = "mod_barrel";
        private const string Muzzle = "mod_muzzle";
        private const string Cover = "mod_reciever"; // the game's spelling
        private const string GunMesh = "weapon_izhmash_saiga12k_10";
        private const string Mark = "_weapontweaks_";

        // The model the server gives the short barrel item
        private const string ShortModel = "barrel_aa12_mps_threaded_342mm";

        // Metres along the gun, which points down its Y axis. All three Saigas share these
        private const float Shortened = 0.115f;
        private const float ThreadEnd = -0.868f; // from here to the muzzle keeps its length
        private const float ReceiverFront = -0.4869f;
        private const float GasTubeEnd = -0.5057f;
        private const float BarrelOnly = -0.512f; // surfaces that reach past this are barrel, gas block or front sight
        private const float CoverPosition = -0.4768f;
        private const float AkCoverPosition = -0.467035f;
        private const float RailMount = 0.0968f; // the barrel mount, behind the muzzle point
        private static readonly Vector3 MuzzlePoint = new(0.0001f, -0.8739f, -0.0017f);

        private static readonly (string Bone, float Full, float Short)[] Points =
        {
            ("fireport", -0.9002f, -0.9002f + Shortened),
            (Muzzle, -0.8739f, -0.8739f + Shortened),
        };

        // How far past the muzzle point the shot leaves
        private static readonly (string Bone, float Forward)[] BarrelPoints =
        {
            ("fireport", 0.0263f),
            ("muzzleflash_000", 0.0313f),
            ("mod_mount", -RailMount),
        };

        private static readonly Dictionary<string, Mesh> Meshes = new();
        private static readonly Dictionary<string, Piece> Pieces = new();
        private static readonly Dictionary<int, Original> Dressed = new();
        private static readonly Dictionary<int, (Transform Model, Barrel Barrel)> Waiting = new();
        private static readonly MeshFilter[] Source = new MeshFilter[2]; // near and far
        private static Mesh _nothing;
        private static bool? _hasSlot;
        private static bool _failed;
        private static bool _piecesFailed;

        // Left behind only if the game dies while a model is being copied, so it cannot happen on every start
        private static readonly string CrashGuard = Path.Combine(BepInEx.Paths.CachePath, $"weapontweaks_saiga_{Plugin.Version}.tmp");

        // The guns have no attachment point for a barrel
        internal static void AddSlotBone(GameObject model)
        {
            var weapon = model == null ? null : FindWeapon(model.transform);
            if (weapon == null || weapon.Find(Slot) != null || !HasBarrelSlot())
            {
                return;
            }

            var added = new GameObject(Slot) { layer = weapon.gameObject.layer };
            added.transform.SetParent(weapon, false);
            if (added.transform.parent == null)
            {
                UnityEngine.Object.Destroy(added);
                return;
            }

            added.transform.localPosition = new Vector3(MuzzlePoint.x, ReceiverFront, MuzzlePoint.z);
        }

        // The server may have the barrels switched off, and then the gun has to keep its own
        private static bool HasBarrelSlot()
        {
            if (_hasSlot == null)
            {
                var gun = Singleton<ItemFactory>.Instance?.CreateItem(MongoID.Generate(false).ToString(), Gun, null)
                    ?.TryCast<CompoundItem>();
                if (gun == null)
                {
                    return true;
                }

                _hasSlot = false;
                foreach (var slot in gun.Slots)
                {
                    _hasSlot |= slot.ID == Slot;
                }
            }

            return _hasSlot.Value;
        }

        internal static void PlaceNow(Gun gun)
        {
            if (!gun.IsSaiga)
            {
                return;
            }

            gun.ShortBarrel = null;
            gun.Covers.Clear();
            foreach (var root in gun.Roots())
            {
                var weapon = FindWeapon(root);
                if (weapon == null)
                {
                    continue;
                }

                var part = FittedBarrel(weapon);
                var barrel = _failed || weapon.Find(Slot) == null || (part != null && !IsShort(part)) ? Barrel.Full
                    : part == null ? Barrel.None
                    : Barrel.Short;
                try
                {
                    SwapMeshes(weapon, barrel);
                }
                catch (Exception ex)
                {
                    _failed = true;
                    Plugin.Logger.LogError($"Saiga barrel: the gun's model could not be changed, always showing the 430mm barrel. {ex}");
                    barrel = Barrel.Full;
                    SwapMeshes(weapon, barrel);
                }

                MovePoints(weapon, barrel);
                if (part != null)
                {
                    Align(weapon, part);
                    Hide(part);
                }

                if (barrel == Barrel.Short)
                {
                    gun.ShortBarrel = weapon;
                }

                var cover = weapon.Find(Cover);
                if (cover != null)
                {
                    gun.Covers.Add((cover, HasAkCover(cover)));
                }
            }

            PlaceCovers(gun);
        }

        // The gun's animations may put the points back, so this runs after them
        internal static void Hold(Gun gun)
        {
            if (!gun.IsSaiga)
            {
                return;
            }

            if (gun.ShortBarrel != null)
            {
                MovePoints(gun.ShortBarrel, Barrel.Short);
            }

            PlaceCovers(gun);
        }

        // The AKM and AK-74 covers were made for another receiver
        private static void PlaceCovers(Gun gun)
        {
            foreach (var (cover, fromAk) in gun.Covers)
            {
                if (cover != null)
                {
                    MoveTo(cover, fromAk ? AkCoverPosition : CoverPosition);
                }
            }
        }

        private static bool HasAkCover(Transform slot)
        {
            for (var i = 0; i < slot.childCount; i++)
            {
                if (slot.GetChild(i).name.StartsWith("reciever_ak", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void MoveTo(Transform bone, float y)
        {
            var position = bone.localPosition;
            if (Math.Abs(position.y - y) > 0.00001f)
            {
                position.y = y;
                bone.localPosition = position;
            }
        }

        private static Transform FindWeapon(Transform node)
        {
            if (node.name == "weapon" && node.Find("fireport") != null)
            {
                return node;
            }

            for (var i = 0; i < node.childCount; i++)
            {
                var found = FindWeapon(node.GetChild(i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FittedBarrel(Transform weapon)
        {
            var slot = weapon.Find(Slot);
            for (var i = 0; slot != null && i < slot.childCount; i++)
            {
                if (slot.GetChild(i).name.StartsWith("barrel_", StringComparison.OrdinalIgnoreCase))
                {
                    return slot.GetChild(i);
                }
            }

            return null;
        }

        private static bool IsShort(Transform part) => part.name.StartsWith(ShortModel, StringComparison.OrdinalIgnoreCase);

        private static void MovePoints(Transform weapon, Barrel barrel)
        {
            foreach (var (name, full, moved) in Points)
            {
                var bone = weapon.Find(name);
                if (bone != null)
                {
                    MoveTo(bone, barrel == Barrel.Short ? moved : full);
                }
            }
        }

        // Muzzle devices are on the barrel's model, so its muzzle point has to meet the gun's
        private static void Align(Transform weapon, Transform part)
        {
            var target = weapon.Find(Muzzle);
            var muzzle = part.Find(Muzzle);
            if (target == null || muzzle == null)
            {
                return;
            }

            var slot = part.parent;
            var rotation = target.localRotation * Quaternion.Inverse(part.localRotation * muzzle.localRotation);
            slot.localRotation = rotation;
            slot.localPosition = target.localPosition - rotation * (part.localPosition + part.localRotation * muzzle.localPosition);
        }

        // On the gun, the gun's own model shows the barrel
        private static void Hide(Transform part)
        {
            Waiting.Remove(part.GetInstanceID());
            Remember(part);
            if (_nothing == null)
            {
                _nothing = new Mesh { name = Mark, hideFlags = HideFlags.HideAndDontSave };
            }

            foreach (var (filter, _, _) in Dressed[part.GetInstanceID()].Models)
            {
                filter.sharedMesh = _nothing;
            }
        }

        // The barrel items borrow AA-12 barrel models, and the game reuses those for real AA-12 barrels
        internal static void BarrelCreated(Transform model, string template)
        {
            if (template is FullItem or ShortItem)
            {
                Dress(model, template == ShortItem ? Barrel.Short : Barrel.Full);
            }
            else if (Dressed.Count > 0)
            {
                Restore(model);
            }
        }

        // The Saiga is loaded, so its barrel can be copied from it
        internal static bool Loaded(WeaponPrefab gun)
        {
            var weapon = gun._weaponObject == null ? null : FindWeapon(gun._weaponObject.transform);
            if (weapon == null)
            {
                return false;
            }

            foreach (var filter in weapon.GetComponentsInChildren<MeshFilter>(true))
            {
                var name = filter.sharedMesh == null ? "" : filter.sharedMesh.name;
                if (name.StartsWith(GunMesh, StringComparison.Ordinal) && !name.Contains(Mark))
                {
                    Source[name.EndsWith("LOD0", StringComparison.Ordinal) ? 0 : 1] = filter;
                }
            }

            if (Source[0] == null || Source[1] == null)
            {
                return false;
            }

            foreach (var (model, barrel) in new List<(Transform, Barrel)>(Waiting.Values))
            {
                if (model != null)
                {
                    Dress(model, barrel);
                }
            }

            Waiting.Clear();
            return true;
        }

        private static Original Remember(Transform model)
        {
            var id = model.GetInstanceID();
            if (Dressed.TryGetValue(id, out var original))
            {
                return original;
            }

            foreach (var gone in new List<int>(Dressed.Keys))
            {
                if (Dressed[gone].Model == null)
                {
                    Dressed.Remove(gone);
                }
            }

            original = new Original { Model = model, Pivot = model.GetComponent<PreviewPivot>() };
            if (original.Pivot != null)
            {
                original.PivotPosition = original.Pivot.pivotPosition;
            }

            for (var i = 0; i < model.childCount; i++)
            {
                var child = model.GetChild(i);
                var filter = child.GetComponent<MeshFilter>();
                var renderer = filter == null ? null : child.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    original.Models.Add((filter, filter.sharedMesh, renderer.sharedMaterials));
                }

                if (renderer != null || Array.Exists(BarrelPoints, point => point.Bone == child.name))
                {
                    original.Points.Add((child, child.localPosition));
                }
            }

            Dressed[id] = original;
            return original;
        }

        private static void Restore(Transform model)
        {
            Waiting.Remove(model.GetInstanceID());
            if (!Dressed.Remove(model.GetInstanceID(), out var original))
            {
                return;
            }

            foreach (var (filter, mesh, materials) in original.Models)
            {
                filter.sharedMesh = mesh;
                filter.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }

            original.Points.ForEach(point => point.Point.localPosition = point.Position);
            if (original.Pivot != null)
            {
                original.Pivot.pivotPosition = original.PivotPosition;
            }
        }

        private static void Dress(Transform model, Barrel barrel)
        {
            var muzzle = model.Find(Muzzle);
            if (muzzle == null)
            {
                return;
            }

            var original = Remember(model);
            var forward = muzzle.localRotation * Vector3.down;
            foreach (var (name, distance) in BarrelPoints)
            {
                var point = model.Find(name);
                if (point != null)
                {
                    point.localPosition = muzzle.localPosition + forward * distance;
                }
            }

            if (_piecesFailed)
            {
                return;
            }

            if (Source[0] == null || Source[1] == null)
            {
                Waiting[model.GetInstanceID()] = (model, barrel);
                return;
            }

            try
            {
                foreach (var (filter, _, _) in original.Models)
                {
                    var far = filter.name.EndsWith("LOD0", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                    var piece = GetPiece(far, barrel);
                    filter.sharedMesh = piece.Mesh;
                    filter.GetComponent<MeshRenderer>().sharedMaterials = piece.Materials;

                    // The piece is laid out around the muzzle point
                    filter.transform.localPosition = muzzle.localPosition;
                    filter.transform.localRotation = muzzle.localRotation;
                    if (far == 0 && original.Pivot != null)
                    {
                        original.Pivot.pivotPosition = muzzle.localPosition + muzzle.localRotation * piece.Bounds.center;
                    }
                }
            }
            catch (Exception ex)
            {
                _piecesFailed = true;
                Restore(model);
                Plugin.Logger.LogError($"Saiga barrel: the barrel items could not take the gun's look, they show an AA-12 barrel. {ex}");
            }
        }

        private static Piece GetPiece(int far, Barrel barrel)
        {
            var key = $"{barrel}{far}";
            if (Pieces.TryGetValue(key, out var piece) && piece.Mesh != null)
            {
                return piece;
            }

            var filter = Source[far];
            var weapon = FindWeapon(filter.transform.root) ?? filter.transform.parent;
            var toWeapon = weapon.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            piece = Guarded(() =>
            {
                var edit = new MeshEdit(filter.sharedMesh);
                var origin = MuzzlePoint;
                if (barrel == Barrel.Short)
                {
                    Shorten(edit, toWeapon);
                    origin.y += Shortened;
                }

                TakeApart(edit, toWeapon, true);
                edit.Compact();
                for (var i = 0; i < edit.Count; i++)
                {
                    ref var vertex = ref edit.Position(i);
                    vertex = toWeapon.MultiplyPoint3x4(vertex);
                }

                if (far == 0)
                {
                    CloseEnds(edit);
                }

                for (var i = 0; i < edit.Count; i++)
                {
                    edit.Position(i) -= origin;
                }

                var used = edit.DropEmptyParts();
                Material[] all = filter.GetComponent<MeshRenderer>().sharedMaterials;
                var bounds = edit.Bounds();
                return new Piece
                {
                    Mesh = edit.Build($"{Mark}{key}", bounds),
                    Materials = Array.ConvertAll(used, part => all[Math.Min(part, all.Length - 1)]),
                    Bounds = bounds,
                };
            });
            Pieces[key] = piece;
            return piece;
        }

        private static void SwapMeshes(Transform weapon, Barrel barrel)
        {
            foreach (var filter in weapon.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                var name = mesh == null ? null : mesh.name;
                if (name == null || !name.StartsWith(GunMesh, StringComparison.Ordinal))
                {
                    continue;
                }

                var mark = name.IndexOf(Mark, StringComparison.Ordinal);
                var original = mark < 0 ? name : name[..mark];
                var wanted = barrel == Barrel.Full ? original : original + Mark + barrel;
                if (name == wanted)
                {
                    continue;
                }

                if (mark < 0)
                {
                    Meshes[original] = mesh;
                }

                if (!Meshes.TryGetValue(wanted, out var changed) || changed == null)
                {
                    var source = Meshes[original];
                    var toWeapon = weapon.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    changed = Guarded(() =>
                    {
                        var edit = new MeshEdit(source);
                        if (barrel == Barrel.Short)
                        {
                            Shorten(edit, toWeapon);
                        }
                        else
                        {
                            TakeApart(edit, toWeapon, false);
                        }

                        return edit.Build(wanted, source.bounds);
                    });
                    Meshes[wanted] = changed;
                }

                filter.sharedMesh = changed;
            }
        }

        // Each model is only copied once
        internal static T Guarded<T>(Func<T> copy)
        {
            if (File.Exists(CrashGuard))
            {
                throw new InvalidOperationException($"The game closed during an earlier attempt. Delete {CrashGuard} to try again");
            }

            Directory.CreateDirectory(BepInEx.Paths.CachePath);
            File.WriteAllText(CrashGuard, "");
            try
            {
                return copy();
            }
            finally
            {
                File.Delete(CrashGuard);
            }
        }

        // Whole surfaces at a time, so nothing is torn where the barrel meets the receiver
        private static void TakeApart(MeshEdit edit, Matrix4x4 toWeapon, bool keepBarrel)
        {
            var front = edit.LowestOnSurface(vertex => toWeapon.MultiplyPoint3x4(edit.Position(vertex)).y);
            var removed = edit.RemoveTriangles((a, _, _) => front[a] < BarrelOnly != keepBarrel);
            var left = 0;
            foreach (var part in edit.Parts)
            {
                left += part.Count / 3;
            }

            if (removed == 0 || left == 0)
            {
                throw new InvalidOperationException("Barrel not recognised");
            }
        }

        // The game never shows where the barrel goes into the receiver, so its tubes are left open there.
        // Squares them off and gives them a wall
        private static void CloseEnds(MeshEdit edit)
        {
            const float barrelHeight = -0.0017f, bore = 0.0079f, boreMost = 0.0085f, barrelMost = 0.0153f;
            const float gasHeight = 0.0245f, gasInside = 0.009f, gasInsideMost = 0.0095f;

            var edges = new HashSet<(int, int)>();
            foreach (var part in edit.Parts)
            {
                for (var i = 0; i < part.Count; i++)
                {
                    edges.Add((part[i], part[i % 3 == 2 ? i - 2 : i + 1]));
                }
            }

            edges.RemoveWhere(edge => edit.Position(edge.Item1).y < BarrelOnly || edit.Position(edge.Item2).y < BarrelOnly);
            var rim = new List<(int, int)>();
            foreach (var edge in edges)
            {
                if (!edges.Contains((edge.Item2, edge.Item1)))
                {
                    rim.Add(edge);
                }
            }

            static float Distance(Vector3 at, float height) => (float)Math.Sqrt(at.x * at.x + (at.z - height) * (at.z - height));

            // For each outer vertex, a copy that faces back and another on the inside of the wall
            var walls = new Dictionary<int, (int Outer, int Inner)>();
            foreach (var edge in rim)
            {
                foreach (var vertex in new[] { edge.Item1, edge.Item2 })
                {
                    if (walls.ContainsKey(vertex))
                    {
                        continue;
                    }

                    var at = edit.Position(vertex);
                    var onBarrel = Distance(at, barrelHeight) < barrelMost;
                    var height = onBarrel ? barrelHeight : gasHeight;
                    var distance = Distance(at, height);
                    at.y = onBarrel ? ReceiverFront : GasTubeEnd;
                    edit.Position(vertex) = at;
                    if (distance < (onBarrel ? boreMost : gasInsideMost))
                    {
                        walls[vertex] = (-1, -1);
                        continue;
                    }

                    var outer = edit.AddBetween(vertex, vertex, 0f);
                    var inner = edit.AddBetween(vertex, vertex, 0f);
                    var scale = (onBarrel ? bore : gasInside) / distance;
                    edit.Position(inner) = new Vector3(at.x * scale, at.y, height + (at.z - height) * scale);
                    edit.SetDirection(outer, Vector3.up, Vector3.right);
                    edit.SetDirection(inner, Vector3.up, Vector3.right);
                    walls[vertex] = (outer, inner);
                }
            }

            foreach (var (a, b) in rim)
            {
                var (outerA, innerA) = walls[a];
                var (outerB, innerB) = walls[b];
                if (outerA >= 0 && outerB >= 0)
                {
                    edit.Parts[0].AddRange(new[] { outerB, outerA, innerA, outerB, innerA, innerB });
                }
            }
        }

        // The tube is one long stretch from the front sight to the muzzle. Cutting it behind the threads lets
        // them move back at full length while only the rest gets shorter
        private static void Shorten(MeshEdit edit, Matrix4x4 toWeapon)
        {
            var original = edit.Count;
            var along = new float[original];
            for (var i = 0; i < original; i++)
            {
                along[i] = toWeapon.MultiplyPoint3x4(edit.Position(i)).y;
            }

            var cuts = new Dictionary<(int, int), int>();
            int Cut(int a, int b)
            {
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!cuts.TryGetValue(key, out var added))
                {
                    var amount = (ThreadEnd - along[key.Item1]) / (along[key.Item2] - along[key.Item1]);
                    cuts[key] = added = edit.AddBetween(key.Item1, key.Item2, amount);
                }

                return added;
            }

            foreach (var part in edit.Parts)
            {
                var count = part.Count;
                for (var i = 0; i < count; i += 3)
                {
                    int a = part[i], b = part[i + 1], c = part[i + 2];
                    bool pastA = along[a] < ThreadEnd, pastB = along[b] < ThreadEnd, pastC = along[c] < ThreadEnd;
                    if (pastA == pastB && pastB == pastC)
                    {
                        continue;
                    }

                    // Start from the corner that is alone on its side
                    if (pastA == pastC)
                    {
                        (a, b, c) = (b, c, a);
                    }
                    else if (pastA == pastB)
                    {
                        (a, b, c) = (c, a, b);
                    }

                    var ab = Cut(a, b);
                    var ac = Cut(a, c);
                    (part[i], part[i + 1], part[i + 2]) = (a, ab, ac);
                    part.AddRange(new[] { ab, b, c, ab, c, ac });
                }
            }

            if (cuts.Count == 0 || cuts.Count > original / 4)
            {
                throw new InvalidOperationException($"Barrel not recognised, {cuts.Count} cuts in {original} vertices");
            }

            var shift = toWeapon.inverse.MultiplyVector(new Vector3(0f, Shortened, 0f));
            for (var i = 0; i < edit.Count; i++)
            {
                if (i >= original || along[i] < ThreadEnd)
                {
                    edit.Position(i) += shift;
                }
            }
        }
    }

    // Loads the Saiga, so the barrel items can take their look from it without one being owned
    public class SaigaBarrelSource : ModelAnchor
    {
        protected override string Donor => SaigaBarrel.Gun;
        protected override string Target => SaigaBarrel.Gun;

        protected override string BoneName() => null;

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor;

        protected override string Apply(string donorName, string targetName)
        {
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<WeaponPrefab>()))
            {
                var gun = found.TryCast<WeaponPrefab>();
                if (gun != null && gun.name.StartsWith(targetName, StringComparison.OrdinalIgnoreCase) && SaigaBarrel.Loaded(gun))
                {
                    return null;
                }
            }

            return $"No barrel found on the {targetName} model";
        }
    }

    // Runs as the game prepares a part's own attachment points, before anything is fitted to them
    public class BarrelCreatedPatch : ModulePatch
    {
        private static bool _reported;

        protected override MethodBase GetTargetMethod() =>
            typeof(ContainerCollectionView).GetMethod(nameof(ContainerCollectionView.AddBone),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

        [PatchPrefix]
        private static void Prefix(IContainer __0, Transform __1)
        {
            try
            {
                if (__0 == null || __1 == null || __1.parent == null || __1.name != "mod_muzzle")
                {
                    return;
                }

                var owner = __0.TryCast<Slot>()?.ParentItem;
                if (owner != null)
                {
                    var template = owner.StringTemplateId;
                    SaigaBarrel.BarrelCreated(__1.parent, template);
                    MpBarrel.Created(__1.parent, template);
                }
            }
            catch (Exception ex)
            {
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Logger.LogError($"Barrel model: {ex}");
                }
            }
        }
    }

    // Runs before the game copies the gun's model, and again on the copy
}
