using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Unity.IL2CPP.Utils;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace WeaponTweaks.Client
{
    // Some guns could never take a suppressor, so they have no sound for it. This borrows one from another gun
    internal class SuppressedSound
    {
        internal static readonly List<SuppressedSound> All = new();

        internal readonly string DonorTemplate;
        internal readonly string DonorModel;
        private readonly string _gunModel;

        private readonly List<(PropertyInfo Property, SoundBank Bank)> _banks = new();
        private readonly List<WeaponSoundPlayer> _players = new();
        private readonly HashSet<int> _madeSingleShot = new();
        private SoundBank _body;

        internal SuppressedSound(string donorTemplate, string donorModel, string gunModel)
        {
            DonorTemplate = donorTemplate;
            DonorModel = donorModel;
            _gunModel = gunModel;
        }

        internal int Failures;
        internal bool HasSound => _body != null;

        internal static SuppressedSound For(WeaponSoundPlayer player)
        {
            var name = player.gameObject.name;
            return All.Find(sound => name.StartsWith(sound._gunModel, StringComparison.Ordinal));
        }

        internal void Add(WeaponSoundPlayer player)
        {
            _players.RemoveAll(known => known == null);
            _players.Add(player);
            Apply(player);
        }

        // The borrowed sounds are one per shot, so an automatic gun has to play them that way
        internal void SetSingleShot(WeaponSoundPlayer player)
        {
            var suppressed = _body != null && player._currentActiveBank == _body;
            var id = player.GetInstanceID();
            if (suppressed && !player.Non_auto)
            {
                player.Non_auto = true;
                _madeSingleShot.Add(id);
            }
            else if (!suppressed && _madeSingleShot.Remove(id))
            {
                player.Non_auto = false;
            }
        }

        internal void Capture(WeaponSoundPlayer donor)
        {
            var body = donor.BodySilenced;
            if (body == null)
            {
                return;
            }

            _body = body;
            _body.LoadAudioData();

            // Take every suppressed bank the donor has, whatever the game calls its tail
            _banks.Clear();
            foreach (var property in typeof(WeaponSoundPlayer).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.PropertyType != typeof(SoundBank) || !property.CanWrite ||
                    !property.Name.EndsWith("Silenced", StringComparison.Ordinal))
                {
                    continue;
                }

                var bank = (SoundBank)property.GetValue(donor);
                if (bank != null)
                {
                    bank.LoadAudioData();
                    _banks.Add((property, bank));
                }
            }

            _players.RemoveAll(player => player == null);
            _players.ForEach(Apply);
        }

        private void Apply(WeaponSoundPlayer player)
        {
            if (_body == null)
            {
                return;
            }

            foreach (var (property, bank) in _banks)
            {
                property.SetValue(player, bank);
            }

            player.BodySilenced = _body;
        }
    }

    public class SoundInitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(WeaponSoundPlayer).GetMethod("InitInternal",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        [PatchPrefix]
        private static void Prefix(WeaponSoundPlayer __instance)
        {
            try
            {
                SuppressedSound.For(__instance)?.Add(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError(ex.ToString());
            }
        }

        [PatchPostfix]
        private static void Postfix(WeaponSoundPlayer __instance)
        {
            try
            {
                SuppressedSound.For(__instance)?.SetSingleShot(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError(ex.ToString());
            }
        }
    }

    // Loads the donors from the game's own files, so they do not have to be owned or carried
    public class SoundLoader : MonoBehaviour
    {
        private readonly List<object> _keepLoaded = new(); // holding these stops the game unloading the donors
        private float _next;
        private bool _loading;

        public SoundLoader(IntPtr pointer) : base(pointer)
        {
        }

        private void Update()
        {
            if (_loading || Time.unscaledTime < _next)
            {
                return;
            }

            _next = Time.unscaledTime + 5f;
            var sound = SuppressedSound.All.Find(wanted => !wanted.HasSound && wanted.Failures < 5);
            if (sound == null)
            {
                enabled = false;
                return;
            }

            if (Singleton<ItemFactory>.Instance == null || Singleton<ObjectsFactory>.Instance?.EasyAssets == null)
            {
                return; // the game is still starting
            }

            _loading = true;
            this.StartCoroutine(Load(sound));
        }

        [HideFromIl2Cpp]
        private IEnumerator Load(SuppressedSound sound)
        {
            string path = null;
            try
            {
                var item = Singleton<ItemFactory>.Instance.CreateItem(MongoID.Generate(false).ToString(), sound.DonorTemplate, null);
                path = item?.Template?.Prefab?.path;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Could not read the item {sound.DonorModel}: {ex.Message}");
            }

            if (string.IsNullOrEmpty(path))
            {
                Fail(sound, $"Model path not found for {sound.DonorModel}");
                yield break;
            }

            var keys = new Il2CppSystem.Collections.Generic.List<string>(1);
            keys.Add(path);
            var retain = Singleton<ObjectsFactory>.Instance.EasyAssets.RetainSeparateTask(
                keys.Cast<Il2CppSystem.Collections.Generic.IEnumerable<string>>());
            while (!retain.IsCompleted)
            {
                yield return null;
            }

            if (retain.IsFaulted)
            {
                Fail(sound, $"Could not load {path}");
                yield break;
            }

            _keepLoaded.Add(retain.Result);
            var job = retain.Result?.LoadingJob;
            while (job != null && !job.IsCompleted)
            {
                yield return null;
            }

            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<WeaponSoundPlayer>()))
            {
                var player = found.TryCast<WeaponSoundPlayer>();
                if (player != null && player.gameObject.name.StartsWith(sound.DonorModel, StringComparison.Ordinal))
                {
                    sound.Capture(player);
                    if (sound.HasSound)
                    {
                        break;
                    }
                }
            }

            if (!sound.HasSound)
            {
                Fail(sound, $"Loaded {path} but found no suppressed sound in it");
                yield break;
            }

            _loading = false;
        }

        [HideFromIl2Cpp]
        private void Fail(SuppressedSound sound, string reason)
        {
            sound.Failures++;
            _loading = false;
            Plugin.Logger.LogWarning($"{reason} (attempt {sound.Failures} of 5)");
        }
    }
}
