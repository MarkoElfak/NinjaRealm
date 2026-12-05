using System.Collections.Generic;
using NinjaRealm.Core.Content;
using NinjaRealm.Core.Definitions.Effects;
using UnityEngine;

namespace NinjaRealm.Core.Definitions
{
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
    }
}
