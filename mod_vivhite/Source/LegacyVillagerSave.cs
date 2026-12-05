using System.Collections.Generic;
using System.Linq;
using V;

namespace Vivhite
{
    internal static class LegacyVillagerSave
    {
        private const ulong LegacyNpcId = 928700010;
        private const ulong LegacyDialogueId = 928700030;
        private const string LegacyPrefab = "VivhiteFollowerData";

        // Stamp the stable SDK identity before the game reconciles active and suspended villagers.
        // The host will then rebind the NPC config and prefab and recover the same save record.
        internal static void Migrate(UserData save, ulong registeredNpcId)
        {
            var home = save?.customHomeData;
            if (home?.totalVilligers == null)
                return;

            var villagers = home.totalVilligers.Values.Concat(
                home.suspendedModVillagers?.Values ?? Enumerable.Empty<VillagerData>());
            ulong? dialogueId = null;
            foreach (VillagerData villager in villagers)
            {
                if (villager == null || villager.npcID != LegacyNpcId || villager.prefab != LegacyPrefab ||
                    !string.IsNullOrEmpty(villager.modVillagerId))
                    continue;

                dialogueId ??= ConfigDataStore.GetAllDataLimit<NPCDialogConfig>("NPCDialogConfig", "npcId",
                    value => value != null && (ulong)value == registeredNpcId).FirstOrDefault()?.configID ?? 0;
                MigrateDialogue(villager.dailyDialogueCompletedDays, dialogueId.Value);
                MigrateDialogue(villager.dailyDialogueAutomaticDays, dialogueId.Value);
                villager.modVillagerId = VivhiteMod.FullVillagerId;
                DualWeapons.EnsureSlots(villager);
            }
        }

        private static void MigrateDialogue(Dictionary<ulong, long> days, ulong dialogueId)
        {
            if (dialogueId == 0 || days == null || !days.TryGetValue(LegacyDialogueId, out long day))
                return;

            if (!days.TryGetValue(dialogueId, out long existingDay) || day > existingDay)
                days[dialogueId] = day;
            days.Remove(LegacyDialogueId);
        }
    }
}
