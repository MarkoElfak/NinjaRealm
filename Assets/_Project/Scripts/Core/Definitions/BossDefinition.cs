using System;
using System.Collections.Generic;
using NinjaRealm.Core.Content;
using NinjaRealm.Core.Definitions.Effects;
using UnityEngine;

namespace NinjaRealm.Core.Definitions
{
    /// <summary>
    /// What killing a boss in the Boss Arena pays. Chances are in basis points (10000 = 100%).
    /// A component, rune or shard is picked at random from what the player can use.
    /// </summary>
    [Serializable]
    public sealed class BossReward
    {
        public int gold;
        public int steel;
        public int karma;

        [Tooltip("Weapon components it always gives.")]
        public int components;

        [Tooltip("Chance of one more weapon component, in basis points.")]
        public int componentChance;

        [Tooltip("Chance of a rune the player doesn't own yet, in basis points.")]
        public int runeChance;

        [Tooltip("Shards for the player's ninjas, the boss's element first.")]
        public int shards;

        public bool IsEmpty => gold <= 0 && steel <= 0 && karma <= 0 && components <= 0 && componentChance <= 0 && runeChance <= 0 && shards <= 0;

        public bool HasNegative => gold < 0 || steel < 0 || karma < 0 || components < 0 || componentChance < 0 || runeChance < 0 || shards < 0;
    }

    /// <summary>One difficulty of a boss in the Boss Arena: the level it fights at and what killing it pays.</summary>
    [Serializable]
    public sealed class BossArenaRank
    {
        [Min(1), Tooltip("The boss's level: it scales health and attack damage like a ninja's.")]
        public int level = 1;

        [Tooltip("Paid for every kill at this rank. A lost fight pays nothing.")]
        public BossReward kill = new BossReward();

        [Tooltip("Paid on top, once, for the first kill at this rank.")]
        public BossReward firstKill = new BossReward();
    }

    /// <summary>
    /// A big creature that ends a chapter of the campaign and waits in the Boss Arena: a troll, a
    /// dragon, a kraken. It is not a ninja: nobody recruits it, it counts toward no synergy, and
    /// on the board it fills its hex and the hexes around it (<see cref="Size"/>) and never moves.
    /// Tiles under any hex it fills give it their effects, like a ninja on a tile.
    /// </summary>
    [CreateAssetMenu(menuName = "Ninja Realm/Boss", fileName = "NewBoss")]
    public sealed class BossDefinition : ContentDefinition
    {
        [SerializeField, TextArea] string description;

        [SerializeField, Tooltip("Tiles for this element help or hurt it like a ninja of the element. It does not count toward the element's synergy.")]
        TraitDefinition element;

        [SerializeField] SkillDefinition skill;

        [SerializeField, Tooltip("Only stats that differ from the stat's default need to be listed.")]
        List<StatValue> baseStats = new List<StatValue>();

        [SerializeReference, SubclassSelector, Tooltip("What the boss carries all fight, such as its enrage at half health or a strike every few seconds.")]
        List<PassiveEffect> passives = new List<PassiveEffect>();

        [SerializeField, Range(0, 2), Tooltip("Hexes it fills around its own: 1 fills its hex and the six around it.")]
        int size = 1;

        [SerializeField, Tooltip("Stuns do not land on it.")]
        bool stunImmune = true;

        [SerializeField] Sprite portrait;
        [SerializeField] GameObject modelPrefab;

        [SerializeField, Min(0.1f), Tooltip("Model size against a ninja's.")]
        float modelScale = 2.5f;

        [SerializeField, Tooltip("The Boss Arena's ranks, I first. Each opens once the one before is killed; rank I once the boss is beaten in the campaign.")]
        List<BossArenaRank> arenaRanks = new List<BossArenaRank>();

        public override string IdCategory => "boss";

        public string Description => description;

        public TraitDefinition Element => element;

        public SkillDefinition Skill => skill;

        public IReadOnlyList<StatValue> BaseStats => baseStats;

        public IReadOnlyList<PassiveEffect> Passives => passives;

        public int Size => size;

        public bool StunImmune => stunImmune;

        public Sprite Portrait => portrait;

        public GameObject ModelPrefab => modelPrefab;

        public float ModelScale => modelScale;

        public IReadOnlyList<BossArenaRank> ArenaRanks => arenaRanks;

        /// <summary>The Boss Arena rank, counted from 1, or null.</summary>
        public BossArenaRank ArenaRank(int rank) => rank >= 1 && rank <= arenaRanks.Count ? arenaRanks[rank - 1] : null;

        /// <summary>The traits tiles look at: its element.</summary>
        public IEnumerable<TraitDefinition> Traits
        {
            get
            {
                if (element != null) yield return element;
            }
        }

        /// <summary>The listed base value for a stat, or the stat's default.</summary>
        public float GetBaseStat(StatDefinition stat)
        {
            foreach (var entry in baseStats)
                if (entry.stat == stat) return entry.value;
            return stat != null ? stat.DefaultValue : 0f;
        }

        public override IEnumerable<string> ValidateSelf()
        {
            if (element == null)
                yield return "has no element.";
            else if (element.Kind != TraitKind.Element)
                yield return $"element '{element.Id}' is a {element.Kind} trait, not an Element.";

            if (skill == null)
                yield return "has no skill.";

            var seen = new HashSet<StatDefinition>();
            foreach (var entry in baseStats)
            {
                if (entry.stat == null)
                    yield return "has a base stat with no stat picked.";
                else if (!seen.Add(entry.stat))
                    yield return $"lists stat '{entry.stat.Id}' more than once.";
            }

            foreach (var message in EffectValidation.ValidateList(passives, "passive"))
                yield return message;

            for (var i = 0; i < arenaRanks.Count; i++)
            {
                var rank = arenaRanks[i];
                var name = $"arena rank {i + 1}";
                if (rank == null || rank.kill == null || rank.firstKill == null)
                {
                    yield return $"{name} is empty.";
                    continue;
                }

                if (i > 0 && arenaRanks[i - 1] != null && rank.level <= arenaRanks[i - 1].level)
                    yield return $"{name} is no higher level than the rank before it.";
                if (rank.kill.IsEmpty)
                    yield return $"{name} pays nothing for a kill.";
                if (rank.kill.HasNegative || rank.firstKill.HasNegative)
                    yield return $"{name} has a negative reward.";
                if (rank.kill.componentChance > 10000 || rank.kill.runeChance > 10000 ||
                    rank.firstKill.componentChance > 10000 || rank.firstKill.runeChance > 10000)
                    yield return $"{name} has a chance over 10000 basis points.";
            }
        }

        internal void Configure(string description, TraitDefinition element, SkillDefinition skill,
            IEnumerable<StatValue> baseStats, IEnumerable<PassiveEffect> passives, int size = 1, float modelScale = 2.5f)
        {
            this.description = description;
            this.element = element;
            this.skill = skill;
            this.baseStats = new List<StatValue>(baseStats);
            this.passives = passives != null ? new List<PassiveEffect>(passives) : new List<PassiveEffect>();
            this.size = size;
            this.modelScale = modelScale;
            stunImmune = true;
        }

        internal void SetArenaRanks(IEnumerable<BossArenaRank> ranks) =>
            arenaRanks = ranks != null ? new List<BossArenaRank>(ranks) : new List<BossArenaRank>();
    }
}
