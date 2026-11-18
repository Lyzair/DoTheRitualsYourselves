using DoTheRitualsYourselves.Core;
using DoTheRitualsYourselves.Extra;
using DoTheRitualsYourselves.Lister.Group;
using DoTheRitualsYourselves.Lister.Rituals;
using DoTheRitualsYourselves.RitualPolicies;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace DoTheRitualsYourselves.WorldComponents
{
    public class WorldComponent_AutoRituals : WorldComponent
    {
        // Settings and timers of the first player faction - the only one outside multiplayer.
        private Dictionary<int, RitualExtraData> extraDatas = new Dictionary<int, RitualExtraData>();
        private int nextRitualTick = 0;
        // Further player factions (multiplayer with one faction per colony), keyed by Faction.loadID. Each colony
        // has its own ideoligion, auto-start settings, ritual spots and timers; ritual policies stay shared.
        private Dictionary<int, FactionAutoRituals> otherFactions = new Dictionary<int, FactionAutoRituals>();

        public class FactionAutoRituals : IExposable
        {
            public Dictionary<int, RitualExtraData> extraDatas = new Dictionary<int, RitualExtraData>();
            public int nextRitualTick = 0;

            public void ExposeData()
            {
                Scribe_Collections.Look(ref extraDatas, "extraDatas", LookMode.Value, LookMode.Deep);
                Scribe_Values.Look(ref nextRitualTick, "nextRitualTick", 0);
                if (Scribe.mode == LoadSaveMode.PostLoadInit && extraDatas == null)
                    extraDatas = new Dictionary<int, RitualExtraData>();
            }
        }

        /// <summary>The player faction the per-faction data belongs to: Faction.OfPlayer.</summary>
        private static Faction CurrentFaction => Faction.OfPlayerSilentFail;

        /// <summary>The player faction with the lowest load id owns the original fields (save compatible).</summary>
        private static bool IsFirstPlayerFaction(Faction faction)
        {
            foreach (Faction other in Find.FactionManager.AllFactionsListForReading)
                if (other.IsPlayer && other.loadID < faction.loadID)
                    return false;
            return true;
        }

        private FactionAutoRituals OtherFactionData(Faction faction)
        {
            if (faction == null || !faction.IsPlayer || IsFirstPlayerFaction(faction))
                return null;
            if (!otherFactions.TryGetValue(faction.loadID, out FactionAutoRituals data))
            {
                data = new FactionAutoRituals();
                otherFactions.Add(faction.loadID, data);
            }
            return data;
        }

        /// <summary>The ritual settings of the current player faction (Faction.OfPlayer).</summary>
        public Dictionary<int, RitualExtraData> ExtraDatas => OtherFactionData(CurrentFaction)?.extraDatas ?? extraDatas;

        public static WorldComponent_AutoRituals Instance => Find.World.GetComponent<WorldComponent_AutoRituals>();

        public WorldComponent_AutoRituals(World world) : base(world) { }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref extraDatas, "DoTheRitualsYourselves.ExtraDatas", LookMode.Value, LookMode.Deep);
            Scribe_Values.Look(ref nextRitualTick, "DoTheRitualsYourselves.NextRitualTick", 0);
            Scribe_Collections.Look(ref otherFactions, "DoTheRitualsYourselves.OtherFactions", LookMode.Value, LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (extraDatas == null)
                    extraDatas = new Dictionary<int, RitualExtraData>();
                if (otherFactions == null)
                    otherFactions = new Dictionary<int, FactionAutoRituals>();
            }
        }

        public RitualExtraData GetRitualExtraData(int ritualID)
        {
            Dictionary<int, RitualExtraData> extraDatas = ExtraDatas;
            if (!extraDatas.ContainsKey(ritualID))
                extraDatas.Add(ritualID, new RitualExtraData());
            return extraDatas[ritualID];
        }

        public RitualPolicy GetRitualPolicy(int ritualID)
        {
            Dictionary<int, RitualExtraData> extraDatas = ExtraDatas;
            if (!extraDatas.ContainsKey(ritualID))
                extraDatas.Add(ritualID, new RitualExtraData());
            int policyID = extraDatas[ritualID].policyID;

            RitualPolicy policy = WorldComponent_RitualPolicy.Instance.GetPolicy(policyID);
            if (policy == null)
            {
                extraDatas[ritualID].policyID = 0;
                return WorldComponent_RitualPolicy.Instance.GetPolicy(0);
            }
            return policy;
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            if (Find.TickManager.TicksGame % 10 != 0)
                return;

            FactionAutoRituals other = OtherFactionData(CurrentFaction);
            Dictionary<int, RitualExtraData> extraDatas = other?.extraDatas ?? this.extraDatas;
            ref int nextRitualTick = ref (other != null ? ref other.nextRitualTick : ref this.nextRitualTick);

            if (nextRitualTick <= 0)
            {
                var rituals = new List<Ritual>();

                foreach (RitualGroup group in RitualLister.GetRitualGroups())
                    foreach (Ritual ritual in group.GetAllRituals())
                        rituals.Add(ritual);
                rituals.Shuffle();

                foreach (Ritual ritual in rituals)
                {
                    int id = ritual.Id;
                    if (!extraDatas.ContainsKey(id))
                        extraDatas.Add(id, new RitualExtraData());
                    RitualExtraData ex = extraDatas[id];

                    ex.nextCheckTick -= 10;
                    if (ex.nextCheckTick <= 0)
                    {
                        if (ritual.TryStart())
                        {
                            ex.nextCheckTick = Random.Range(60000, 90000);
                            nextRitualTick = Random.Range(30000, 60000);
                        }
                        else
                            ex.nextCheckTick = Random.Range(2500, 7500);
                    }
                }
            }
            else
            {
                nextRitualTick -= 10;
                if (nextRitualTick < 0)
                    nextRitualTick = 0;
            }
        }
    }
}
