using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Unity.IL2CPP.Utils;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Some models have no attachment point for a part the server now allows,
    // so copy it from a similar model that does
    public abstract class ModelAnchor
    {
        private float _next;
        private bool _busy;
        private bool _done;
        private int _failures;
        private string _targetName;
        private string _bone;
        private string _donorBoneName;
        private string _parentName;
        private const string Marker = "weapontweaks_anchor";
        private Vector3 _donorPosition;
        private Vector3 _back;
        private Quaternion _rotation;
        private object _bundles; // held so the game keeps the models, and the added anchor, loaded

        // The model that has the attachment point, and the one that needs it
        protected abstract string Donor { get; }
        protected abstract string Target { get; }

        protected abstract string BoneName();

        // Where the anchor goes, given the donor's position and its "backwards" direction
        protected abstract Vector3 Position(Vector3 donor, Vector3 back);

        // Changes an attachment point the model already has
        protected virtual void Adjust(Transform bone)
        {
        }

        // The donor's attachment point, when it has a different name from the one being added
        protected virtual string DonorBoneName(string bone) => bone;

        protected virtual bool KeepDonorParent => false;

        // For a donor bone that can only be picked by looking at the model
        protected virtual Transform DonorBone(Transform root, string name) => Find(root, name);

        protected virtual Quaternion Rotation(Quaternion donor) => donor;

        internal bool Finished => _done || _failures >= 5;

        public void Tick(MonoBehaviour driver)
        {
            if (Finished || _busy || Time.unscaledTime < _next)
            {
                return;
            }

            _next = Time.unscaledTime + 5f;
            if (Singleton<ItemFactory>.Instance == null || Singleton<ObjectsFactory>.Instance?.EasyAssets == null)
            {
                return; // the game is still starting
            }

            _busy = true;
            driver.StartCoroutine(Load());
        }

        private IEnumerator Load()
        {
            var donorPath = BundlePath(Donor);
            var targetPath = BundlePath(Target);
            if (donorPath == null || targetPath == null)
            {
                Fail($"Model paths not found for {Target}");
                yield break;
            }

            var keys = new Il2CppSystem.Collections.Generic.List<string>(2);
            keys.Add(donorPath);
            if (targetPath != donorPath)
            {
                keys.Add(targetPath);
            }

            var retain = Singleton<ObjectsFactory>.Instance.EasyAssets.RetainSeparateTask(
                keys.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>());
            while (!retain.IsCompleted)
            {
                yield return null;
            }

            if (retain.IsFaulted)
            {
                Fail($"Models could not be loaded for {Target}");
                yield break;
            }

            _bundles = retain.Result;
            var job = retain.Result?.LoadingJob;
            while (job != null && !job.IsCompleted)
            {
                yield return null;
            }

            var donorName = System.IO.Path.GetFileNameWithoutExtension(donorPath);
            var problem = Apply(donorName, System.IO.Path.GetFileNameWithoutExtension(targetPath));
            if (problem != null)
            {
                Fail(problem);
                yield break;
            }

            _done = true;
            _busy = false;
        }

        // Runs once both models are loaded. Returns what went wrong, if anything
        protected virtual string Apply(string donorName, string targetName)
        {
            _targetName = targetName;
            _bone = BoneName();
            if (_bone == null)
            {
                Plugin.Logger.LogInfo($"{targetName} has no slot for the new part. Its option is probably off in the server's config.json");
                return null;
            }

            _donorBoneName = DonorBoneName(_bone);
            if (!ReadDonorAnchor(donorName))
            {
                return $"No attachment point found on the {donorName} model";
            }

            return Place() == 0 ? $"Could not add {_bone} to the {_targetName} model" : null;
        }

        protected static string BundlePath(string template)
        {
            try
            {
                var item = Singleton<ItemFactory>.Instance.CreateItem(MongoID.Generate(false).ToString(), template, null);
                return item?.Template?.Prefab?.path;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning(ex.Message);
                return null;
            }
        }

        private static bool Named(Transform transform, string name) =>
            string.Equals(transform.name, name, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(transform.name, name + "(Clone)", StringComparison.OrdinalIgnoreCase);

        private bool ReadDonorAnchor(string donorName)
        {
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Transform>()))
            {
                var root = found.TryCast<Transform>();
                if (root == null || !Named(root, donorName))
                {
                    continue;
                }

                var donorBone = DonorBone(root, _donorBoneName);
                if (donorBone == null)
                {
                    continue;
                }

                var frame = KeepDonorParent ? donorBone.parent : root;
                _parentName = KeepDonorParent && donorBone.parent != root ? donorBone.parent.name : null;
                _donorPosition = frame.InverseTransformPoint(donorBone.position);
                _rotation = Quaternion.Inverse(frame.rotation) * donorBone.rotation;

                // The barrel runs from the stock to the muzzle. "Back" is the other way along that axis.
                var stock = Find(root, "mod_stock");
                var forward = _donorPosition - (stock != null ? root.InverseTransformPoint(stock.position) : Vector3.zero);
                var x = Math.Abs(forward.x);
                var y = Math.Abs(forward.y);
                var z = Math.Abs(forward.z);
                _back = x > y && x > z ? new Vector3(-Math.Sign(forward.x), 0, 0)
                    : y > z ? new Vector3(0, -Math.Sign(forward.y), 0)
                    : new Vector3(0, 0, -Math.Sign(forward.z));
                return true;
            }

            return false;
        }

        // Adds or moves the anchor on every loaded copy of the target model
        private int Place()
        {
            var placed = 0;
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Transform>()))
            {
                var root = found.TryCast<Transform>();
                if (root == null || !Named(root, _targetName))
                {
                    continue;
                }

                var parent = (_parentName == null ? null : Find(root, _parentName)) ?? root;
                var anchor = Find(root, _bone);
                if (anchor == null)
                {
                    var added = new GameObject(_bone);
                    added.layer = root.gameObject.layer;
                    anchor = added.transform;
                    anchor.SetParent(parent, false);
                    if (anchor.parent == null)
                    {
                        UnityEngine.Object.Destroy(added);
                        continue;
                    }

                    new GameObject(Marker).transform.SetParent(anchor, false);
                }

                Adjust(anchor);

                // Only ever move an anchor this mod added
                if (Find(anchor, Marker) != null)
                {
                    anchor.position = parent.TransformPoint(Position(_donorPosition, _back));
                    anchor.rotation = parent.rotation * Rotation(_rotation);
                }

                placed++;
            }

            return placed;
        }

        internal static Transform Find(Transform parent, string name)
        {
            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == name)
                {
                    return child;
                }

                var deeper = Find(child, name);
                if (deeper != null)
                {
                    return deeper;
                }
            }

            return null;
        }

        private void Fail(string reason)
        {
            _failures++;
            _busy = false;
            Plugin.Logger.LogWarning($"{reason} (attempt {_failures} of 5)");
        }
    }

    public class Mp5kMuzzleAnchor : ModelAnchor
    {
        private const float DistanceBack = 0.07361503f;

        protected override string Donor => "5926c0df86f77462f647f764"; // MP5 receiver
        protected override string Target => "5d2f261548f03576f500e7b7"; // MP5K receiver

        protected override string BoneName() => "mod_muzzle";

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor + back * DistanceBack;
    }

    // Other 12 gauge barrels have their muzzle point exactly where the shot leaves
    public class BarrelMuzzleAnchor : ModelAnchor
    {
        internal const string Mossberg590 = "5e87071478f43e51ca2de5e1"; // 590A1 20 inch
        internal const string M870Short = "5a787f25c5856700186c4ab9"; // M870 355mm, the 325mm already has one
        internal const string M870Long = "5a787fadc5856700155a6ca1"; // M870 660mm

        private readonly string _barrel;
        private readonly float _size;

        // Size changes everything fitted there
        public BarrelMuzzleAnchor(string barrel, float size = 1f)
        {
            _barrel = barrel;
            _size = size;
        }

        protected override string Donor => _barrel;
        protected override string Target => _barrel;

        protected override string BoneName() => "mod_muzzle";

        protected override string DonorBoneName(string bone) => "fireport";

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor;

        protected override void Adjust(Transform bone) => bone.localScale = Vector3.one * _size;
    }

    // The bottom rail on the G36 6-vent handguard, starting from where the 4-vent has it
    public class G36BottomRailAnchor : ModelAnchor
    {
        private static readonly Vector3 Offset = new(0f, 0.00657277f, 0.0056338024f);

        protected override string Donor => "62386b7153757417e93a4e9f"; // 4-vent
        protected override string Target => "6231654c71b5bc3baa1078e5"; // 6-vent

        protected override string BoneName() => "mod_mount_000";

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor + Offset;
    }

    public class KobraShadeAnchor : ModelAnchor
    {
        private const string Shade = "591c4e1186f77410354b316e";

        private static readonly Vector3 Offset = new(0.0037558689f, -0.011267605f, -0.0034558685f);

        protected override string Donor => "5947db3f86f77447880cf76f"; // EKP-8-02
        protected override string Target => "6544d4187c5457729210d277"; // EKP-1S-03

        // The attachment point is named after whichever EKP-8-02 slot takes the shade
        protected override string BoneName()
        {
            var factory = Singleton<ItemFactory>.Instance;
            var sight = factory.CreateItem(MongoID.Generate(false).ToString(), Donor, null)?.TryCast<CompoundItem>();
            var shade = factory.CreateItem(MongoID.Generate(false).ToString(), Shade, null);
            if (sight == null || shade == null)
            {
                return null;
            }

            foreach (var slot in sight.Slots)
            {
                if (slot.CheckCompatibility(shade))
                {
                    return slot.ID;
                }
            }

            return null;
        }

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor + Offset;
    }

    public class SuppressorMountTurn : ModelAnchor
    {
        private const string Mount = "59eb7ebe86f7740b373438ce";

        protected override string Donor => "64527a3a7da7133e5a09ca99"; // 9A-91 suppressor
        protected override string Target => Donor;

        protected override string BoneName()
        {
            var factory = Singleton<ItemFactory>.Instance;
            var suppressor = factory.CreateItem(MongoID.Generate(false).ToString(), Donor, null)?.TryCast<CompoundItem>();
            var mount = factory.CreateItem(MongoID.Generate(false).ToString(), Mount, null);
            if (suppressor != null && mount != null)
            {
                foreach (var slot in suppressor.Slots)
                {
                    if (slot.CheckCompatibility(mount))
                    {
                        return slot.ID;
                    }
                }
            }

            return null;
        }

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor;

        protected override void Adjust(Transform bone)
        {
            if (Find(bone, "weapontweaks_turned") != null)
            {
                return;
            }

            bone.localRotation *= Quaternion.Euler(0f, 90f, 0f);
            new GameObject("weapontweaks_turned").transform.SetParent(bone, false);
        }
    }

    // Mirrors the TTS handguard's 2.5 inch rail point to the other side
    public class TtsSecondRailAnchor : ModelAnchor
    {
        private const string Handguard = "688b79b5eb234c75d900e050";
        private const string NewSlot = "mod_mount_007";

        private readonly List<string> _slots = new();

        protected override string Donor => Handguard;
        protected override string Target => Handguard;

        protected override string BoneName()
        {
            var item = Singleton<ItemFactory>.Instance
                .CreateItem(MongoID.Generate(false).ToString(), Handguard, null)?.TryCast<CompoundItem>();
            if (item == null)
            {
                return null;
            }

            _slots.Clear();
            var added = false;
            foreach (var slot in item.Slots)
            {
                if (slot.ID == NewSlot)
                {
                    added = true;
                }
                else if (!slot.ID.StartsWith("mod_foregrip", StringComparison.OrdinalIgnoreCase))
                {
                    _slots.Add(slot.ID);
                }
            }

            return added ? NewSlot : null;
        }

        // The side rail point is the one furthest from the middle of the handguard
        protected override Transform DonorBone(Transform root, string name)
        {
            Transform best = null;
            var distance = 0f;
            foreach (var slot in _slots)
            {
                var bone = Find(root, slot);
                if (bone == null)
                {
                    continue;
                }

                var x = Math.Abs(root.InverseTransformPoint(bone.position).x);
                if (best == null || x > distance)
                {
                    best = bone;
                    distance = x;
                }
            }

            return best;
        }

        protected override Vector3 Position(Vector3 donor, Vector3 back) => new(-donor.x, donor.y, donor.z);

        protected override Quaternion Rotation(Quaternion donor) => new(donor.x, -donor.y, -donor.z, donor.w);
    }

    public class AnchorDriver : MonoBehaviour
    {
        internal static readonly List<ModelAnchor> Anchors = new();

        public AnchorDriver(IntPtr pointer) : base(pointer)
        {
        }

        private void Update()
        {
            var finished = true;
            foreach (var anchor in Anchors)
            {
                anchor.Tick(this);
                finished &= anchor.Finished;
            }

            // Nothing left to do once every model is loaded and changed
            if (finished)
            {
                enabled = false;
            }
        }
    }
}
