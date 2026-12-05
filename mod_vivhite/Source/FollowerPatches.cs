using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Spine;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using V;
using V.Framework;

namespace Vivhite
{
    internal static class FollowerPatches
    {
        private const BindingFlags Methods = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;
        private const string HarmonyId = "xenoamess.frontiertale.vivhite";
        private static Harmony harmony;
        private static ulong registeredNpcId;
        private static FollowerArt art;
        private static Action<MapVillager> sacrifice;

        internal static void Install(ulong npcId, FollowerArt artwork)
        {
            registeredNpcId = npcId;
            art = artwork;
            sacrifice = (Action<MapVillager>)Method(typeof(MapVillager), "Die").CreateDelegate(typeof(Action<MapVillager>));
            harmony = new Harmony(HarmonyId);
            DualWeapons.Install(harmony);
            WeaponSlotsUI.Install(harmony);

            Prefix(typeof(UserDataManager), "RestoreModVillagerAvailability", nameof(MigrateLegacyVillager),
                typeof(HashSet<string>));
            Prefix(typeof(UserDataManager), "InitializeAccompanyRecruitment", nameof(PrepareRecruitment),
                typeof(VillagerData), typeof(NpcConfig), typeof(EnumConfig.EmployeeType?));
            Prefix(typeof(MapVillager), nameof(MapVillager.CreateAccompanyAsync), nameof(PrepareEquipment),
                typeof(VillagerData), typeof(bool), typeof(bool), typeof(GameObject), typeof(VillagerObject),
                typeof(System.Threading.CancellationToken));
            Prefix(typeof(MapVillager), "GetAttackBlockReason", nameof(RequireEquippedWeapon));
            Prefix(typeof(MapVillager), "ShouldIgnoreArrowAmmo", nameof(UseInfiniteAmmunition), typeof(WeaponConfig));
            Prefix(typeof(CharacterAttributeSystem), nameof(CharacterAttributeSystem.GetFinalLifeStealAccompany),
                nameof(RestoreLifeSteal), typeof(float));
            Prefix(typeof(UserDataManager), nameof(UserDataManager.ConsumeWeaponDurability), nameof(PreventWeaponWear),
                typeof(WeaponDurabilityOwnerType), typeof(ulong), typeof(ulong), typeof(float));
            Prefix(typeof(VillagerModelCtrl), "PlayHoldWeaponAni", nameof(SkipMissingHoldAnimation),
                typeof(bool), typeof(bool), typeof(int));
            Prefix(typeof(CharacterVitals), "HandleHealthStateChange", nameof(InterceptPlayerDeath), typeof(EnumConfig.HealthState));
            harmony.Patch(Method(typeof(CharacterSkin), "ApplyVillagerSkin",
                    typeof(VillagerData), typeof(VillagerObject), typeof(bool), typeof(bool), typeof(string)),
                prefix: PatchMethod(nameof(HideFallbackWeapon)), postfix: PatchMethod(nameof(AnimateHeadDirection)));
            Prefix(typeof(CharacterSkin), nameof(CharacterSkin.ApplyCombinedSkin), nameof(RegisterHeadSkin),
                typeof(Skeleton), typeof(string), typeof(string), typeof(string), typeof(string), typeof(string));
            harmony.Patch(Method(typeof(VillagerInfoUI), "ShowInfo", typeof(VillagerItem)),
                postfix: PatchMethod(nameof(ShowVivhiteAge)));

            foreach (Type bag in new[] { typeof(TakeBagUI), typeof(WarehouseUI), typeof(WildBagUI), typeof(SaleBoxUI) })
            {
                Prefix(bag, "ShowAccompanyDefaultWeapon", nameof(HideDefaultWeaponPanel));
                Prefix(bag, "ShowDefaultWeaponInfo", nameof(SkipDefaultWeaponInfo));
                Type[] parameters = bag == typeof(WarehouseUI) ? new[] { typeof(int), typeof(bool) } : new[] { typeof(int) };
                harmony.Patch(Method(bag, "ShowEquipNode", parameters), postfix: PatchMethod(nameof(HidePanelAfterTabChange)));
            }
            Prefix(typeof(WarehouseUI), "ShowAccompanyDefaultWeaponOnce", nameof(HideDefaultWeaponPanel));
            Prefix(typeof(SaleBoxUI), "ShowAccompanyDefaultWeaponOnce", nameof(HideDefaultWeaponPanel));
        }

        internal static void Remove()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            art = null;
            registeredNpcId = 0;
            sacrifice = null;
        }

        private static bool IsVivhite(VillagerData data) => DualWeapons.IsVivhite(data);

        private static void MigrateLegacyVillager(UserDataManager __instance) =>
            LegacyVillagerSave.Migrate(__instance.userData, registeredNpcId);

        private static void PrepareRecruitment(VillagerData data, ref NpcConfig config)
        {
            if (!IsVivhite(data))
                return;
            DualWeapons.EnsureSlots(data);
            // The SDK inherits Mia's recruitment gift. Use a local config copy for this single recruit.
            if (config.defaultCloth != 0)
                config = new NpcConfig(config.connectExtraId) { defaultCloth = 0 };
        }

        private static void PrepareEquipment(VillagerData data) => DualWeapons.EnsureSlots(data);

        private static bool RequireEquippedWeapon(MapVillager __instance, ref string __result, bool ___usingDefaultWeapon)
        {
            if (!IsVivhite(__instance.data) || !___usingDefaultWeapon)
                return true;
            __result = "vivhiteNoEquippedWeapon";
            return false;
        }

        private static bool UseInfiniteAmmunition(MapVillager __instance, WeaponConfig config, ref bool __result)
        {
            if (!IsVivhite(__instance.data) || config == null || !config.UsesMagazine)
                return true;
            __result = true;
            return false;
        }

        private static bool RestoreLifeSteal(CharacterAttributeSystem __instance, float damage)
        {
            MapVillager follower = CharacterCore.IsActive() ? CharacterCore.Instance.c_ctrl?.accompany : null;
            if (follower == null || !IsVivhite(follower.data) || follower.GetAttributeSystem() != __instance)
                return true;
            if (!follower.IsAlive || !(damage > 0f) || float.IsInfinity(damage))
                return false;

            float rate = Mathf.Max(0f, follower.GetConfig().leechValue +
                __instance.GetValue(EnumConfig.AdjustAttributeType.LifeSteal));
            int amount = Mathf.RoundToInt(damage * rate / 100f);
            float previousHp = follower.hp;
            follower.AdjustHp(amount);
            if (follower.hp >= follower.total_maxHp)
            {
                float overflow = Mathf.Max(0f, amount - (follower.hp - previousHp));
                follower.Shield?.RestoreFlat(overflow, EnumConfig.HealthRestoreSource.LifeSteal);
            }
            return false;
        }

        private static bool PreventWeaponWear(UserDataManager __instance, WeaponDurabilityOwnerType ownerType,
            ulong ownerDataId, ulong weaponDataId, ref bool __result)
        {
            var villagers = __instance.userData?.customHomeData?.totalVilligers;
            if (ownerType != WeaponDurabilityOwnerType.Accompany || weaponDataId == 0 ||
                villagers == null || !villagers.TryGetValue(ownerDataId, out VillagerData owner) || !IsVivhite(owner))
                return true;

            // Finish the native per-hit durability transaction without applying any wear.
            __result = true;
            return false;
        }

        private static void SkipMissingHoldAnimation(VillagerModelCtrl __instance, bool playToNorth,
            ref bool showWeaponHold, int weaponNum)
        {
            if (!showWeaponHold || weaponNum <= 0)
                return;
            string clip = playToNorth ? $"hold_WQ{weaponNum}_BS" : $"hold_WQ{weaponNum}_FS";
            if (__instance.FindAnimation(clip) == null &&
                IsVivhite(__instance.GetSkeletonAnimation()?.GetComponentInParent<MapVillager>()?.data))
                showWeaponHold = false;
        }

        private static bool InterceptPlayerDeath(CharacterVitals __instance, EnumConfig.HealthState state, CharacterCtrl ___ctrl)
        {
            if (state != EnumConfig.HealthState.Dead || ___ctrl == null || __instance.HP.CurrentValue > 0)
                return true;

            MapVillager follower = ___ctrl.accompany;
            if (follower == null || !IsVivhite(follower.data) || !follower.isAccompany ||
                !follower.isActiveAndEnabled || !follower.IsAlive || follower.hp <= 0 ||
                float.IsNaN(follower.hp) || float.IsInfinity(follower.hp) || __instance.HP.Value <= 0)
                return true;

            float health = follower.hp;
            follower.hp = 0;
            sacrifice(follower);
            // Assign the exact transfer through the native cap and broadcasts, bypassing treatment modifiers.
            __instance.HP.CurrentValue = health;
            return false;
        }

        private static void HideFallbackWeapon(VillagerData villagerData, ref bool showWeapon, bool usingDefaultWeapon, ref string skinPath)
        {
            if (!IsVivhite(villagerData))
                return;
            if (usingDefaultWeapon)
                showWeapon = false;
            else if (showWeapon && string.IsNullOrEmpty(skinPath))
                skinPath = DualWeapons.ActiveSkin(villagerData) ?? string.Empty;
        }

        private static void AnimateHeadDirection(VillagerData villagerData, SkeletonAnimation ___skeletonAnimation)
        {
            if (IsVivhite(villagerData))
                art.BindDirection(___skeletonAnimation);
        }

        private static void RegisterHeadSkin(Skeleton skeleton, ref string headSkin, ref string clothesSkin,
            ref string handSkin, ref string legSkin)
        {
            if (headSkin != "Head/" + VivhiteMod.HeadSkin)
                return;

            headSkin = art.GetHeadSkin(skeleton);
            if (clothesSkin == FollowerArt.StockCape)
                clothesSkin = art.GetCapeSkin(skeleton);
            // These native rig skins dress the empty slots. Equipment continues to supply its own skin.
            if (handSkin == "Hand/Hand_00")
                handSkin = "Hand/Hand_MaBuChanShou";
            if (legSkin == "Leg/Leg_00")
                legSkin = "Leg/Leg_LvZheChangXue";
        }

        private static void ShowVivhiteAge(VillagerItem item, TextMeshProUGUI ___text_ageValue)
        {
            if (IsVivhite(item?.data?.villagerData))
                ___text_ageValue.text = LocalizationManager.Instance.CurrentLanguage == GameLanguage.English
                    ? "Forever 17" : "永远的17岁";
        }

        private static bool CurrentFollowerIsVivhite() =>
            UserDataManager.IsActive() && IsVivhite(UserDataManager.Instance.GetAccompanyData());

        private static bool SkipDefaultWeaponInfo() => !CurrentFollowerIsVivhite();

        private static bool HideDefaultWeaponPanel(Image ___defaultNode)
        {
            if (!CurrentFollowerIsVivhite())
                return true;
            ___defaultNode?.gameObject.SetActive(false);
            return false;
        }

        private static void HidePanelAfterTabChange(Image ___defaultNode)
        {
            if (CurrentFollowerIsVivhite())
                ___defaultNode?.gameObject.SetActive(false);
        }

        private static void Prefix(Type owner, string original, string patch, params Type[] parameters) =>
            harmony.Patch(Method(owner, original, parameters), prefix: PatchMethod(patch));

        private static HarmonyMethod PatchMethod(string name) =>
            new HarmonyMethod(Method(typeof(FollowerPatches), name, null));

        private static MethodInfo Method(Type owner, string name, params Type[] parameters)
        {
            MethodInfo method = parameters == null ? owner.GetMethod(name, Methods) :
                owner.GetMethod(name, Methods, null, parameters, null);
            return method ?? throw new MissingMethodException(owner.FullName, name);
        }
    }
}
