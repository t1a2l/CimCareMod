using CimCareMod.Utils;
using ColossalFramework;
using HarmonyLib;

namespace CimCareMod.HarmonyPatches
{
    // When a building is demolished or destroyed, the game only clears the home of residents in units with the Home flag.
    // Nursing home and orphanage units get that flag back just before they are emptied.
    [HarmonyPatch]
    public static class ReleaseUnitsPatch
    {
        [HarmonyPatch(typeof(CitizenManager), "ReleaseUnits")]
        [HarmonyPrefix]
        public static void ReleaseUnits(uint firstUnit) => MarkAsHome(firstUnit);

        [HarmonyPatch(typeof(DisasterHelpers), "RemovePeople")]
        [HarmonyPrefix]
        public static void RemovePeople(ref uint units) => MarkAsHome(units);

        [HarmonyPatch(typeof(DisasterHelpers), "SavePeople")]
        [HarmonyPrefix]
        public static void SavePeople(ref uint units) => MarkAsHome(units);

        private static void MarkAsHome(uint unit)
        {
            var units = Singleton<CitizenManager>.instance.m_units;
            var cimCareFlags = (CitizenUnit.Flags)(CimCareFlags.NursingHome | CimCareFlags.Orphanage);
            int count = 0;
            while (unit != 0 && count++ < units.m_size)
            {
                if ((units.m_buffer[unit].m_flags & cimCareFlags) != CitizenUnit.Flags.None)
                {
                    units.m_buffer[unit].m_flags |= CitizenUnit.Flags.Home;
                }
                unit = units.m_buffer[unit].m_nextUnit;
            }
        }
    }
}
