using UnityEngine;

namespace WeaponTweaks.Client
{
    // The muzzle point of the RSh-12, for the ASh-12 muzzle brake and suppressor
    internal static class RshMuzzle
    {
        internal const string Gun = "rsh_12";
        internal const string Template = "633ec7c2a6918cb895019c6c";
        private const string Slot = "mod_muzzle";

        // The devices slide back over the barrel, and are made for a thicker one
        private const float Back = 0.0215197f;
        private const float Size = 0.826291f;

        internal static void AddSlotBone(GameObject model)
        {
            var fireport = model == null ? null : ModelAnchor.Find(model.transform, "fireport");
            var barrel = fireport == null ? null : fireport.parent;
            if (barrel == null || barrel.Find(Slot) != null)
            {
                return;
            }

            var added = new GameObject(Slot) { layer = barrel.gameObject.layer };
            added.transform.SetParent(barrel, false);
            if (added.transform.parent == null)
            {
                UnityEngine.Object.Destroy(added);
                return;
            }

            // The gun points down its Y axis
            added.transform.localPosition = fireport.localPosition + new Vector3(0f, Back, 0f);
            added.transform.localScale = Vector3.one * Size;
        }
    }

    // Keeps the RSh-12 loaded. If the game unloads it, the added muzzle point is left on a model that is gone
    public class RshModel : ModelAnchor
    {
        protected override string Donor => RshMuzzle.Template;
        protected override string Target => RshMuzzle.Template;

        protected override string BoneName() => null;

        protected override Vector3 Position(Vector3 donor, Vector3 back) => donor;

        protected override string Apply(string donorName, string targetName) => null;
    }
}
