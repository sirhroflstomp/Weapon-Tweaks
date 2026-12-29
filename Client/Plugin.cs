using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;

namespace WeaponTweaks.Client
{
    [BepInDependency("com.sptushonka.core")]
    [BepInPlugin("com.sirhroflstomp.weapontweaks", "sirhroflstomp-WeaponTweaks", Version)]
    public class Plugin : BasePlugin
    {
        internal const string Version = "1.0.0";
        internal static ManualLogSource Logger;

        public override void Load()
        {
            Logger = Log;

            // Attachment points the game's models do not have
            if (Option("MP5K", "Barrel extension model fix", "Show the 3-lug adapters on the MP5K (restart to apply)"))
            {
                AnchorDriver.Anchors.Add(new Mp5kMuzzleAnchor());
            }

            if (Option("Kobra EKP-1S-03", "Sight shade model fix", "Show the sight shade on the dovetail EKP-1S-03 (restart to apply)"))
            {
                AnchorDriver.Anchors.Add(new KobraShadeAnchor());
            }

            AnchorDriver.Anchors.Add(new SuppressorMountTurn());
            AnchorDriver.Anchors.Add(new TtsSecondRailAnchor());
            AnchorDriver.Anchors.Add(new BarrelMuzzleAnchor(BarrelMuzzleAnchor.Mossberg590));
            AnchorDriver.Anchors.Add(new BarrelMuzzleAnchor(BarrelMuzzleAnchor.M870Short));
            AnchorDriver.Anchors.Add(new BarrelMuzzleAnchor(BarrelMuzzleAnchor.M870Long, 0.94741786f));
            AnchorDriver.Anchors.Add(new G36BottomRailAnchor());
            AnchorDriver.Anchors.Add(new SaigaBarrelSource());
            AnchorDriver.Anchors.Add(new RshModel());
            AddComponent<AnchorDriver>();
            Enable(new NewSlotPatch());
            Enable(new BarrelCreatedPatch());

            // Moving parts on the guns
            Enable(new GunEnabledPatch());
            Enable(new GunItemPatch());
            Enable(new IconPivotPatch());
            Enable(new IconBoundsPatch());
            AddComponent<PartWatcher>();

            // What fits where
            FitPatch.OneOnly = Option("Foregrips", "One foregrip only",
                "Allow one foregrip on the 9A-91 and VSK-94, not one on the 6P29M and another on the handguard (restart to apply)");
            Enable(new FitPatch());
            Enable(new FitConditionsPatch());
            Enable(new VskFoldPatch());
            Enable(new VskMissingPartsPatch());
            Enable(new VskRequiredPartsPatch());
            Enable(new VskEquipPatch());

            // Sounds
            if (Option("AA-12", "Suppressed sound", "Use the Benelli M3 suppressed sound on the suppressed AA-12 (restart to apply)"))
            {
                SuppressedSound.All.Add(new SuppressedSound("6259b864ebedf17603599e88", "weapon_benelli_m3_s90_12g", "weapon_mps_aa_12"));
            }

            // The RSh-12 borrows from the ASh-12, which fires the same rounds through the same suppressor
            SuppressedSound.All.Add(new SuppressedSound("5cadfbf7ae92152ac412eeef", "weapon_ckib_ash_12", "weapon_kbp_rsh_12"));
            Enable(new SoundInitPatch());
            AddComponent<SoundLoader>();
        }

        // Only in the config file, not in the F12 menu
        private bool Option(string section, string name, string description) =>
            Config.Bind(section, name, true,
                new ConfigDescription(description, null, new ConfigurationManagerAttributes { Browsable = false })).Value;

        // One missing game method should not stop the rest of the mod
        private static void Enable(ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (Exception ex)
            {
                Logger.LogError($"{patch.GetType().Name} could not be applied: {ex}");
            }
        }
    }

    // The F12 menu finds this by name
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
    }
}
