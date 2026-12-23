using CimCareMod.Utils;
using ColossalFramework;
using HarmonyLib;

namespace CimCareMod.HarmonyPatches
{
    [HarmonyPatch(typeof(CitizenUnit))]
    public static class CitizenUnitPatch
    {
        [HarmonyPatch(typeof(CitizenUnit), "SetBuildingAfterLoading")]
        [HarmonyPrefix]
        public static bool SetBuildingAfterLoading(ref CitizenUnit __instance, uint unitID, ushort building, uint version)
        {
            Citizen[] buffer = Singleton<CitizenManager>.instance.m_citizens.m_buffer;
            __instance.m_building = building;
            var isNursingHomeUnit = (__instance.m_flags & (CitizenUnit.Flags)CimCareFlags.NursingHome) != CitizenUnit.Flags.None;
            var isOrphanageUnit = (__instance.m_flags & (CitizenUnit.Flags)CimCareFlags.Orphanage) != CitizenUnit.Flags.None;
            if (isNursingHomeUnit || isOrphanageUnit)
            {
                if (__instance.m_citizen0 != 0)
                {
                    buffer[__instance.m_citizen0].m_homeBuilding = building;
                }
                if (__instance.m_citizen1 != 0)
                {
                    buffer[__instance.m_citizen1].m_homeBuilding = building;
                }
                if (__instance.m_citizen2 != 0)
                {
                    buffer[__instance.m_citizen2].m_homeBuilding = building;
                }
                if (__instance.m_citizen3 != 0)
                {
                    buffer[__instance.m_citizen3].m_homeBuilding = building;
                }
                if (__instance.m_citizen4 != 0)
                {
                    buffer[__instance.m_citizen4].m_homeBuilding = building;
                }
                if (version < 190)
                {
                    if (__instance.m_citizen0 != 0)
                    {
                        buffer[__instance.m_citizen0].m_family = (byte)unitID;
                    }
                    if (__instance.m_citizen1 != 0)
                    {
                        buffer[__instance.m_citizen1].m_family = (byte)unitID;
                    }
                    if (__instance.m_citizen2 != 0)
                    {
                        buffer[__instance.m_citizen2].m_family = (byte)unitID;
                    }
                    if (__instance.m_citizen3 != 0)
                    {
                        buffer[__instance.m_citizen3].m_family = (byte)unitID;
                    }
                    if (__instance.m_citizen4 != 0)
                    {
                        buffer[__instance.m_citizen4].m_family = (byte)unitID;
                    }
                }
                return false;
            }

            return true;
        }
    }
}
