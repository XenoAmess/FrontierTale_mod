using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using FrontierTale.Modding;
using UnityEngine;
using V;

namespace Vivhite
{
    public sealed class VivhiteMod : GameMod
    {
        private const string VillagerId = "vivhite";
        internal const string FullVillagerId = "xenoamess.vivhite:" + VillagerId;
        internal const string HeadSkin = "Head_Vivhite";

        private ModContext context;
        private string registeredVillagerId;
        private FollowerArt art;
        private WindowIcon windowIcon;
        private Task<ModVillagerUnlockResult> pendingUnlock;
        private UserData pendingSave;
        private UserData unlockedSave;
        private float nextUnlockCheck;

        public override void Load(ModContext context)
        {
            LoadHarmony();
            try
            {
                this.context = context;
                registeredVillagerId = context.RegisterVillager(new ModVillagerDefinition
                {
                    Id = VillagerId,
                    TemplateNpcId = 29000010,
                    Name = "白绮",
                    Description = "超天才魔法少女",
                    Race = "魔法少女",
                    Sign = "双子座",
                    Age = 17,
                    Personality = "INTJ",
                    AbilityDescription = "超天才魔法少女。基础吸血 50%，先回复生命，满血后溢出的吸血回复护盾。基础幸运 50。可同时使用两把武器，攻击不消耗弹药、魔力或武器耐久。跟随且存活时，可牺牲自己替主角承受致命伤，并转移剩余生命。",
                    DailyDialogue = "……麻烦死了",
                    HirePrice = 0,
                    Avatar = "avatar.png",
                    Portrait = "portrait.png",
                    Translations = new Dictionary<string, ModVillagerTranslation>
                    {
                        ["en_US"] = new ModVillagerTranslation
                        {
                            Name = "Vivhite",
                            Description = "Genius magical girl",
                            Race = "Magical Girl",
                            Sign = "Gemini",
                            AbilityDescription = "Genius magical girl. 50% base life steal restores HP first, then shield. 50 base luck. Can use both weapons at once without spending ammunition, mana, or durability. While following and alive, sacrifices herself when the player takes lethal damage and transfers her remaining HP."
                        }
                    }
                });

                // The SDK owns this copy of Mia's profile. These gameplay fields are not in ModVillagerDefinition.
                var profile = LoadUtils.LoadAssetSync<VillagerObject>("mod-villager:" + registeredVillagerId)
                    ?? throw new InvalidDataException("The registered Vivhite profile could not be loaded.");
                profile.defaultWeaponID = 0;
                profile.headSkin = HeadSkin;
                profile.clothingSkin = "Cloth_NvWuDouPeng";
                profile.freeArrowAmmo = true;
                profile.leechValue = 50f;
                profile.luckyValue = 50f;
                profile.buffID = 0;

                art = new FollowerArt(context.Folder);
                InstallPatches(profile.npcID);
                windowIcon = WindowIcon.CreateForPlayer(context.Folder);
                windowIcon?.Update();
                Debug.Log("[Vivhite] Registered " + registeredVillagerId);
            }
            catch
            {
                Unload();
                throw;
            }
        }

        private static void LoadHarmony()
        {
            Assembly assembly = typeof(VivhiteMod).Assembly;
            using (Stream resource = assembly.GetManifestResourceStream("Vivhite.Harmony.dll")
                ?? throw new InvalidDataException("Embedded Harmony assembly is missing."))
            using (var bytes = new MemoryStream())
            {
                resource.CopyTo(bytes);
                Assembly.Load(bytes.ToArray());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InstallPatches(ulong npcId) => FollowerPatches.Install(npcId, art);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RemovePatches() => FollowerPatches.Remove();

        public override void OnFrame()
        {
            windowIcon?.Update();
            if (pendingUnlock != null)
            {
                if (!pendingUnlock.IsCompleted)
                    return;

                ModVillagerUnlockResult result = pendingUnlock.GetAwaiter().GetResult();
                pendingUnlock = null;
                if (result == ModVillagerUnlockResult.UnknownVillager)
                    throw new InvalidOperationException("Vivhite was not registered: " + registeredVillagerId);
                if (result == ModVillagerUnlockResult.Unlocked || result == ModVillagerUnlockResult.AlreadyUnlocked)
                    unlockedSave = pendingSave;
                pendingSave = null;
            }

            if (!UserDataManager.IsActive() || Time.unscaledTime < nextUnlockCheck)
                return;

            UserData save = UserDataManager.Instance.userData;
            if (save == null || save == unlockedSave)
                return;

            nextUnlockCheck = Time.unscaledTime + 1f;
            pendingSave = save;
            pendingUnlock = context.UnlockVillagerAsync(registeredVillagerId);
        }

        public override void Unload()
        {
            if (art != null)
                RemovePatches();
            art?.Dispose();
            art = null;
            windowIcon?.Dispose();
            windowIcon = null;
            pendingUnlock = null;
            pendingSave = null;
            unlockedSave = null;
            context = null;
        }
    }
}
