using System;
using System.Collections.Generic;
using System.Threading;
using ColossalFramework;
using ColossalFramework.Math;
using ICities;
using CimCareMod.AI;
using CimCareMod.Utils;

namespace CimCareMod.Managers
{
    public class OrphanageManager : ThreadingExtensionBase
    {
        private const int DEFAULT_NUM_SEARCH_ATTEMPTS = 3;

        private static OrphanageManager instance;

        private readonly BuildingManager buildingManager;
        private readonly CitizenManager citizenManager;

        private readonly List<uint> familiesWithChildren;
        private readonly List<uint> orphanesMovingOut;

        private readonly HashSet<uint> childrenBeingProcessed;

        private Randomizer randomizer;

        private int running;

        private const int StepMask = 0xFF;
        private const int BuildingStepSize = 192;
        private ushort orphanCheckStep;

        private readonly int orphanCheckFramesInterval = 60;
        private int orphanCheckCounter;

        public OrphanageManager()
        {
            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager Created");
            instance = this;

            randomizer = new Randomizer((uint)73);
            citizenManager = Singleton<CitizenManager>.instance;
            buildingManager = Singleton<BuildingManager>.instance;

            familiesWithChildren = [];
            orphanesMovingOut = [];

            childrenBeingProcessed = [];
        }

        public static OrphanageManager GetInstance()
        {
            return instance;
        }

        public override void OnBeforeSimulationFrame()
        {
            uint currentFrame = SimulationManager.instance.m_currentFrameIndex;
            ProcessFrame(currentFrame);
        }

        public void ProcessFrame(uint frameIndex)
        {
            RefreshChildren();

            if ((frameIndex & StepMask) != 0)
            {
                return;
            }
        }

        private void RefreshChildren()
        {
            if (orphanCheckCounter > 0)
            {
                --orphanCheckCounter;
                return;
            }

            if (Interlocked.CompareExchange(ref running, 1, 0) != 0)
            {
                return;
            }

            try
            {
                ushort step = orphanCheckStep;
                orphanCheckStep = (ushort)((step + 1) & StepMask);
                orphanCheckCounter = orphanCheckFramesInterval;
                RefreshChildren(step);
            }
            finally
            {
                Interlocked.Exchange(ref running, 0);
            }
        }

        private void RefreshChildren(ushort step)
        {
            CitizenManager instance = Singleton<CitizenManager>.instance;

            ushort first = (ushort)(step * BuildingStepSize);
            ushort last = (ushort)((step + 1) * BuildingStepSize - 1);

            for (ushort i = first; i <= last; ++i)
            {
                var building = buildingManager.m_buildings.m_buffer[i];

                if ((building.m_flags & Building.Flags.Created) == 0)
                {
                    continue;
                }

                var info = building.Info;
                if (info == null)
                {
                    continue;
                }

                var ai = info.GetAI();
                CitizenUnit.Flags flags = CitizenUnit.Flags.None;
                if (ai is not ResidentialBuildingAI && ai is not OrphanageAI)
                {
                    continue;
                }

                if(ai is ResidentialBuildingAI)
                {
                    flags = CitizenUnit.Flags.Home;
                }
                else if (ai is OrphanageAI)
                {
                    flags = (CitizenUnit.Flags)CimCareFlags.Orphanage;
                }

                if(flags == CitizenUnit.Flags.None)
                {
                    continue;
                }

                uint num = building.m_citizenUnits;
                int num2 = 0;
                while (num != 0)
                {
                    var citizenUnit = instance.m_units.m_buffer[num];
                    uint nextUnit = citizenUnit.m_nextUnit;
                    if ((instance.m_units.m_buffer[num].m_flags & flags) != 0 && !citizenUnit.Empty())
                    {
                        for (int j = 0; j < 5; j++)
                        {
                            uint citizenId = citizenUnit.GetCitizen(j);
                            Citizen citizen = citizenManager.m_citizens.m_buffer[citizenId];
                            if (citizen.m_flags.IsFlagSet(Citizen.Flags.Created) && ValidateChildOrTeen(citizenId))
                            {
                                if (IsMovingIn(citizenId))
                                {
                                    familiesWithChildren.Add(num);
                                    break;
                                }
                                else if (IsMovingOut(citizenId))
                                {
                                    orphanesMovingOut.Add(num);
                                    break;
                                }
                            }
                        }
                    }
                    num = nextUnit;
                    if (++num2 > Singleton<CitizenManager>.instance.m_units.m_size)
                    {
                        CODebugBase<LogChannel>.Error(LogChannel.Core, "Invalid list detected!\n" + Environment.StackTrace);
                        break;
                    }
                }
            }
        }

        public uint[] GetFamilyWithChildren()
        {
            return GetFamilyWithChildren(DEFAULT_NUM_SEARCH_ATTEMPTS);
        }

        public uint[] GetOrphanesRoom()
        {
            return GetOrphanesRoom(DEFAULT_NUM_SEARCH_ATTEMPTS);
        }

        public uint[] GetFamilyWithChildren(int numAttempts)
        {
            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetFamilyWithChildren -- Start");
            // Lock to prevent refreshing while running, otherwise bail
            if (Interlocked.CompareExchange(ref running, 1, 0) == 1)
            {
                return null;
            }

            // Get random family that contains at least one child
            uint[] family = GetFamilyWithChildrenInternal(numAttempts);
            if (family == null)
            {
                Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetFamilyWithChildren -- No Family");
                running = 0;
                return null;
            }

            // Mark all children in the family as being processed
            foreach (uint familyMember in family)
            {
                if (IsChildOrTeen(familyMember))
                {
                    childrenBeingProcessed.Add(familyMember);
                }
            }

            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetFamilyWithChildren -- Finished: {0}", string.Join(", ", Array.ConvertAll(family, item => item.ToString())));
            running = 0;
            return family;
        }

        public uint[] GetOrphanesRoom(int numAttempts)
        {
            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoom -- Start");
            // Lock to prevent refreshing while running, otherwise bail
            if (Interlocked.CompareExchange(ref running, 1, 0) == 1)
            {
                return null;
            }

            // Get random room from the orphanage
            uint[] orphanage_room = GetOrphanesRoomInternal(numAttempts);
            if (orphanage_room == null)
            {
                Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoomInternal -- No orphans in this room");
                running = 0;
                return null;
            }

            // Mark orphan as being processed
            foreach (uint orphan in orphanage_room)
            {
                if (IsChildOrTeen(orphan))
                {
                    childrenBeingProcessed.Add(orphan);
                }
            }

            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoomInternal -- Finished: {0}", string.Join(", ", Array.ConvertAll(orphanage_room, item => item.ToString())));
            running = 0;
            return orphanage_room;
        }

        public void DoneProcessingChild(uint childId)
        {
            childrenBeingProcessed.Remove(childId);
        }

        private uint[] GetFamilyWithChildrenInternal(int numAttempts)
        {
            // Check to see if too many attempts already
            if (numAttempts <= 0)
            {
                return null;
            }

            // Get a random child
            uint familyId = FetchRandomFamilyWithChildren();
            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetFamilyWithChildrenInternal -- Family Id: {0}", familyId);
            if (familyId == 0)
            {
                // No Family with Children to be located
                return null;
            }


            // Validate all children in the family and build an array of family members
            CitizenUnit familyWithChildren = citizenManager.m_units.m_buffer[familyId];
            uint[] family = new uint[5];
            bool childrenPresent = false;
            for (int i = 0; i < 5; i++)
            {
                uint familyMember = familyWithChildren.GetCitizen(i);
                if (IsChildOrTeen(familyMember))
                {
                    if (!ValidateChildOrTeen(familyMember))
                    {
                        // This particular Child is no longer valid for some reason, call recursively with one less attempt
                        return GetFamilyWithChildrenInternal(--numAttempts);
                    }
                    childrenPresent = true;
                }
                Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetFamilyWithChildrenInternal -- Family Member: {0}", familyMember);
                family[i] = familyMember;
            }

            if (!childrenPresent)
            {
                // No Children was found in this family (which is a bit weird), try again
                return GetFamilyWithChildrenInternal(--numAttempts);
            }

            return family;
        }

        private uint[] GetOrphanesRoomInternal(int numAttempts)
        {
            // Check to see if too many attempts already
            if (numAttempts <= 0)
            {
                return null;
            }

            // Get a random orphanage room
            uint orphanageRoomId = FetchRandomOrphanageRoom();

            Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoomInternal -- Family Id: {0}", orphanageRoomId);
            if (orphanageRoomId == 0)
            {
                // No dorm apartment to be located
                return null;
            }

            // create an array of orphans to move out of the orphanage
            CitizenUnit orphanageRoom = citizenManager.m_units.m_buffer[orphanageRoomId];

            // the room may have been released and reused by another building since it was found
            if ((orphanageRoom.m_flags & (CitizenUnit.Flags)CimCareFlags.Orphanage) == CitizenUnit.Flags.None)
            {
                return GetOrphanesRoomInternal(--numAttempts);
            }

            uint[] orphanage_room = [0, 0, 0, 0, 0];
            for (int i = 0; i < 5; i++)
            {
                uint orphanId = orphanageRoom.GetCitizen(i);
                Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoomInternal -- Family Member: {0}", orphanId);
                // not a child anymore -> move out
                if (orphanId != 0 && !IsChildOrTeen(orphanId))
                {
                    if (!ValidateChildOrTeen(orphanId))
                    {
                        // This particular student is already being processed
                        return GetOrphanesRoomInternal(--numAttempts);
                    }
                    Logger.LogInfo(Logger.LOG_CHILDREN, "OrphanageManager.GetOrphanesRoomInternal -- Family Member: {0}, is not an orphan", orphanId);
                    orphanage_room[i] = orphanId;
                }
            }

            return orphanage_room;

        }

        private uint FetchRandomFamilyWithChildren()
        {
            if (familiesWithChildren.Count == 0)
            {
                return 0;
            }

            int index = randomizer.Int32((uint)familiesWithChildren.Count);
            var family = familiesWithChildren[index];
            familiesWithChildren.RemoveAt(index);
            return family;
        }

        private uint FetchRandomOrphanageRoom()
        {
            if (orphanesMovingOut.Count == 0)
            {
                return 0;
            }

            int index = randomizer.Int32((uint)orphanesMovingOut.Count);
            var family = orphanesMovingOut[index];
            orphanesMovingOut.RemoveAt(index);
            return family;
        }

        public bool IsChildOrTeen(uint childId)
        {
            if (childId == 0)
            {
                return false;
            }

            // Validate not dead
            if (citizenManager.m_citizens.m_buffer[childId].Dead)
            {
                return false;
            }

            // Validate that the citizen is a child or a teenager
            Citizen.AgeGroup age_group = Citizen.GetAgeGroup(citizenManager.m_citizens.m_buffer[childId].Age);
            if (age_group != Citizen.AgeGroup.Child && age_group != Citizen.AgeGroup.Teen)
            {
                return false;
            }

            return true;
        }

        private bool ValidateChildOrTeen(uint orphanId)
        {
            if (orphanId == 0)
            {
                return false;
            }

            // Validate that this Child or Teen is not already being processed
            if (childrenBeingProcessed.Contains(orphanId))
            {
                return false; // being processed 
            }

            return true; // not being processed
        }

        private bool IsMovingIn(uint citizenId)
        {
            if (!IsChildOrTeen(citizenId))
            {
                return false;
            }

            ushort homeBuildingId = citizenManager.m_citizens.m_buffer[citizenId].m_homeBuilding;

            // no home move to orphanage
            if (homeBuildingId == 0)
            {
                return true;
            }

            Building homeBuilding = buildingManager.m_buildings.m_buffer[homeBuildingId];

            if ((homeBuilding.m_flags & Building.Flags.Created) == 0)
            {
                return true;
            }

            if (homeBuilding.Info == null)
            {
                return true;
            }

            // if already living in an orphanage
            if (homeBuilding.Info.m_buildingAI is OrphanageAI)
            {
                return false;
            }

            return true;
        }

        private bool IsMovingOut(uint citizenId)
        {
            ushort homeBuildingId = citizenManager.m_citizens.m_buffer[citizenId].m_homeBuilding;

            if (homeBuildingId == 0)
            {
                return false;
            }

            Building homeBuilding = buildingManager.m_buildings.m_buffer[homeBuildingId];

            if ((homeBuilding.m_flags & Building.Flags.Created) == 0)
            {
                return false;
            }

            if (homeBuilding.Info == null)
            {
                return false;
            }

            // only someone living in an orphanage can move out of it, we should check the entire room
            if (homeBuilding.Info.m_buildingAI is OrphanageAI)
            {
                return true;
            }

            return false;
        }
    }
}