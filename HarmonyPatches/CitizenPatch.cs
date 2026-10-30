using CimCareMod.AI;
using CimCareMod.Utils;
using ColossalFramework;
using HarmonyLib;

namespace CimCareMod.HarmonyPatches
{
    [HarmonyPatch(typeof(Citizen))]
    public static class CitizenPatch
    {
        [HarmonyPatch(typeof(Citizen), "SetHome")]
        [HarmonyPrefix]
        public static bool SetHome(Citizen __instance, uint citizenID, ushort buildingID, uint unitID)
        {
            if (__instance.m_homeBuilding != 0)
            {
                BuildingManager instance = Singleton<BuildingManager>.instance;
                var homeBuilding = instance.m_buildings.m_buffer[__instance.m_homeBuilding];

                if (homeBuilding.Info == null )
                {
                    return true;
                }

                if (homeBuilding.Info.GetAI() is not NursingHomeAI && homeBuilding.Info.GetAI() is not OrphanageAI)
                {
                    return true;
                }

                CitizenUnit.Flags flag = CitizenUnit.Flags.None;

                if (homeBuilding.Info.GetAI() is NursingHomeAI)
                {
                    flag = (CitizenUnit.Flags)CimCareFlags.NursingHome;
                    
                }
                else if (homeBuilding.Info.GetAI() is OrphanageAI)
                {
                    flag = (CitizenUnit.Flags)CimCareFlags.Orphanage;
                }

                if (flag == CitizenUnit.Flags.None)
                {
                    return true;
                }

                __instance.RemoveFromUnits(citizenID, instance.m_buildings.m_buffer[__instance.m_homeBuilding].m_citizenUnits, flag);
                __instance.m_homeBuilding = 0;
            }
            if (unitID != 0)
            {
                BuildingManager instance2 = Singleton<BuildingManager>.instance;
                CitizenManager instance3 = Singleton<CitizenManager>.instance;
                if (__instance.AddToUnit(citizenID, ref instance3.m_units.m_buffer[unitID]))
                {
                    __instance.m_homeBuilding = instance3.m_units.m_buffer[unitID].m_building;
                    __instance.WealthLevel = Citizen.GetWealthLevel(instance2.m_buildings.m_buffer[__instance.m_homeBuilding].Info.m_class.m_level);
                }
            }
            else if (buildingID != 0)
            {
                BuildingManager instance4 = Singleton<BuildingManager>.instance;

                var building = instance4.m_buildings.m_buffer[buildingID];

                if (building.Info == null)
                {
                    return true;
                }

                if (building.Info.GetAI() is not NursingHomeAI && building.Info.GetAI() is not OrphanageAI)
                {
                    return true;
                }

                CitizenUnit.Flags flag = CitizenUnit.Flags.None;

                if (building.Info.GetAI() is NursingHomeAI)
                {
                    flag = (CitizenUnit.Flags)CimCareFlags.NursingHome;

                }
                else if (building.Info.GetAI() is OrphanageAI)
                {
                    flag = (CitizenUnit.Flags)CimCareFlags.Orphanage;
                }

                if (flag == CitizenUnit.Flags.None)
                {
                    return true;
                }

                if (__instance.AddToUnits(citizenID, instance4.m_buildings.m_buffer[buildingID].m_citizenUnits, flag))
                {
                    __instance.m_homeBuilding = buildingID;
                    __instance.WealthLevel = Citizen.GetWealthLevel(instance4.m_buildings.m_buffer[__instance.m_homeBuilding].Info.m_class.m_level);
                }
            }

            return false;
        }
    }
}
