using System;
using System.Collections.Generic;
using NinjaRealm.Combat;
using NinjaRealm.Core.Campaign;
using NinjaRealm.Core.Content;
using NinjaRealm.Core.Definitions;
using NinjaRealm.Core.Definitions.Effects;
using NinjaRealm.Core.Lineups;
using NinjaRealm.Core.Progression;

namespace NinjaRealm.Core.Fights
{
    /// <summary>
    /// Turns content assets (ninjas, weapons, traits, stats) into a FightSetup for the
    /// combat simulation. This is the only place that converts authored float values into
    /// the simulation's fixed-point numbers.
    /// </summary>
    public sealed class CombatSetupBuilder
    {
        readonly List<StatDefinition> stats;
        readonly List<Entry> entries = new List<Entry>();
        readonly List<BoardTile> tiles = new List<BoardTile>();

        /// <param name="stats">Every stat a unit should carry. Stats a ninja does not list use the stat's default.</param>
        public CombatSetupBuilder(IEnumerable<StatDefinition> stats)
        {
            this.stats = new List<StatDefinition>();
            foreach (var stat in stats)
                if (stat != null) this.stats.Add(stat);
            this.stats.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        /// <summary>A builder with every stat in the database, and its progression settings for level and star scaling.</summary>
        public static CombatSetupBuilder FromDatabase(ContentDatabase database) =>
            new CombatSetupBuilder(database.GetAll<StatDefinition>()) { Progression = ProfileService.FindProgression(database) };

        /// <summary>How levels and stars scale health and attack damage. Without it, every ninja fights at its base stats.</summary>
        public ProgressionDefinition Progression { get; set; }

        public int BoardColumns { get; set; } = 7;

        public int BoardRows { get; set; } = 8;

        /// <summary>Adds a ninja at a board position. Weapons are optional.</summary>
        public CombatSetupBuilder Add(int team, NinjaDefinition ninja, HexCoord position, params WeaponDefinition[] weapons) =>
            Add(team, ninja, position, NinjaRank.Base, weapons);

        /// <summary>Adds a ninja at a level and star rank, which scale its health and attack damage.</summary>
        public CombatSetupBuilder Add(int team, NinjaDefinition ninja, HexCoord position, NinjaRank rank, params WeaponDefinition[] weapons) =>
            Add(team, ninja, position, rank, null, weapons);

        /// <summary>
        /// Adds a ninja with extra passives it carries on top of its weapons, such as the
        /// Shrine's runes (<see cref="ProfileService.RunePassives"/>).
        /// </summary>
        public CombatSetupBuilder Add(int team, NinjaDefinition ninja, HexCoord position, NinjaRank rank,
            IEnumerable<PassiveEffect> bonuses, params WeaponDefinition[] weapons)
        {
            if (ninja == null) throw new ArgumentNullException(nameof(ninja));
            if (team != 0 && team != 1) throw new ArgumentOutOfRangeException(nameof(team), "Team must be 0 or 1.");
            var bonusList = bonuses != null ? new List<PassiveEffect>(bonuses) : new List<PassiveEffect>();
            entries.Add(new Entry(team, ninja, position, rank, weapons ?? Array.Empty<WeaponDefinition>(), bonusList));
            return this;
        }

        /// <summary>
        /// Adds every ninja in a lineup to a team, at its place on that team's half.
        /// <paramref name="rankOf"/> gives each ninja's level and stars; without it they fight at the base rank.
        /// <paramref name="bonusesOf"/> gives each ninja extra passives, such as the player's runes.
        /// </summary>
        public CombatSetupBuilder AddLineup(int team, IEnumerable<LineupSlot> slots, Func<NinjaDefinition, NinjaRank> rankOf = null,
            Func<NinjaDefinition, IEnumerable<PassiveEffect>> bonusesOf = null)
        {
            foreach (var slot in slots)
            {
                if (slot?.ninja == null) continue;
                var rank = rankOf != null ? rankOf(slot.ninja) : NinjaRank.Base;
                Add(team, slot.ninja, TeamPosition(team, slot.column, slot.rowFromBack), rank, bonusesOf?.Invoke(slot.ninja), slot.weapons.ToArray());
            }

            return this;
        }

        /// <summary>
        /// Adds a boss creature with its middle hex at a board position. It fills that hex and
        /// <see cref="BossDefinition.Size"/> rings around it, never moves, and fights at
        /// <paramref name="level"/> (one star). Tiles under any hex it fills give it their effects.
        /// </summary>
        public CombatSetupBuilder AddBoss(int team, BossDefinition boss, HexCoord position, int level = 1, IEnumerable<PassiveEffect> bonuses = null)
        {
            if (boss == null) throw new ArgumentNullException(nameof(boss));
            if (team != 0 && team != 1) throw new ArgumentOutOfRangeException(nameof(team), "Team must be 0 or 1.");
            var bonusList = bonuses != null ? new List<PassiveEffect>(bonuses) : new List<PassiveEffect>();
            entries.Add(new Entry(team, boss, position, new NinjaRank(Math.Max(1, level), 1), bonusList));
            return this;
        }

        /// <summary>
        /// Adds a campaign stage's enemy side: its lineup at the stage's level (the boss ninja with
        /// its stars), its boss creature if it has one, and its tiles on both halves.
        /// </summary>
        public CombatSetupBuilder AddStage(StageDefinition stage)
        {
            if (stage == null) throw new ArgumentNullException(nameof(stage));
            if (stage.Lineup != null) AddLineup(1, stage.Lineup.Slots, stage.RankOf);
            if (stage.Creature != null) AddBoss(1, stage.Creature, TeamPosition(1, stage.CreatureColumn, stage.CreatureRow), stage.Level);
            AddTiles(stage.Tiles);
            return this;
        }

        /// <summary>Where a Boss Arena boss stands on the enemy half: the middle column, one row from the back.</summary>
        public const int ArenaColumn = 3;

        public const int ArenaRowFromBack = 1;

        /// <summary>Adds a Boss Arena boss alone on the enemy half at its rank's level. The arena has no tiles.</summary>
        public CombatSetupBuilder AddArenaBoss(BossDefinition boss, int rank)
        {
            if (boss == null) throw new ArgumentNullException(nameof(boss));
            var arenaRank = boss.ArenaRank(rank) ?? throw new ArgumentOutOfRangeException(nameof(rank), $"{boss.Id} has no arena rank {rank}.");
            return AddBoss(1, boss, TeamPosition(1, ArenaColumn, ArenaRowFromBack), arenaRank.level);
        }

        /// <summary>Every tile under the hexes a unit of this size fills around a position, in the order they were added.</summary>
        public IEnumerable<TileDefinition> TilesUnder(HexCoord position, int size)
        {
            foreach (var entry in tiles)
            {
                if (entry.team != 0 && entry.team != 1) continue;
                if (entry.column < 0 || entry.column >= BoardColumns || entry.rowFromBack < 0 || entry.rowFromBack >= BoardRows / 2) continue;
                if (HexCoord.Distance(TeamPosition(entry.team, entry.column, entry.rowFromBack), position) <= size) yield return entry.tile;
            }
        }

        /// <summary>
        /// Puts special tiles on the board, such as a stage's.
        /// A ninja that starts on one carries the tile's effects for that ninja, after its weapons and bonuses.
        /// </summary>
        public CombatSetupBuilder AddTiles(IEnumerable<BoardTile> boardTiles)
        {
            if (boardTiles == null) return this;
            foreach (var entry in boardTiles)
                if (entry?.tile != null) tiles.Add(entry);
            return this;
        }

        /// <summary>The tile under a board position, or null.</summary>
        public TileDefinition TileAt(HexCoord position)
        {
            foreach (var entry in tiles)
            {
                if (entry.team != 0 && entry.team != 1) continue;
                if (entry.column < 0 || entry.column >= BoardColumns || entry.rowFromBack < 0 || entry.rowFromBack >= BoardRows / 2) continue;
                if (TeamPosition(entry.team, entry.column, entry.rowFromBack) == position) return entry.tile;
            }

            return null;
        }

        /// <summary>
        /// Converts a position on a team's own half into a board position. Row 0 is the team's
        /// back row and column 0 is its left edge; team 1's half is flipped so both teams face each other.
        /// </summary>
        public HexCoord TeamPosition(int team, int column, int rowFromBack)
        {
            var half = BoardRows / 2;
            if (rowFromBack < 0 || rowFromBack >= half)
                throw new ArgumentOutOfRangeException(nameof(rowFromBack), $"Each team has {half} rows.");
            if (column < 0 || column >= BoardColumns)
                throw new ArgumentOutOfRangeException(nameof(column), $"The board has {BoardColumns} columns.");
            return team == 0 ? new HexCoord(column, rowFromBack) : new HexCoord(column, BoardRows - 1 - rowFromBack);
        }

        public FightSetup Build()
        {
            var setup = new FightSetup { BoardColumns = BoardColumns, BoardRows = BoardRows };
            var traits = new SortedDictionary<string, TraitDefinition>(StringComparer.Ordinal);

            foreach (var entry in entries)
            {
                if (entry.Boss != null)
                {
                    setup.Units.Add(BuildBoss(entry));
                    continue;
                }

                setup.Units.Add(BuildUnit(entry));
                foreach (var trait in entry.Ninja.Traits)
                    traits[trait.Id] = trait;
            }

            foreach (var trait in traits.Values)
                setup.Traits.Add(BuildTrait(trait));

            return setup;
        }

        CombatUnitSpec BuildUnit(Entry entry)
        {
            var ninja = entry.Ninja;
            var unit = new CombatUnitSpec
            {
                DefinitionId = ninja.Id,
                Team = entry.Team,
                Position = entry.Position,
                Skill = BuildSkill(ninja.Skill),
            };

            foreach (var stat in stats)
                unit.Stats[stat.Id] = Fixed.FromFloat(ninja.GetBaseStat(stat));

            // Stats the ninja lists that were not in the stat list still count.
            foreach (var entryStat in ninja.BaseStats)
                if (entryStat.stat != null && !unit.Stats.ContainsKey(entryStat.stat.Id))
                    unit.Stats[entryStat.stat.Id] = Fixed.FromFloat(entryStat.value);

            // Levels and stars scale the base health and attack damage, before any bonuses.
            var multiplier = Progression != null ? Progression.StatMultiplier(entry.Rank.Level, entry.Rank.Stars) : ProgressionDefinition.BasisPoints;
            if (multiplier != ProgressionDefinition.BasisPoints)
                foreach (var id in new[] { StatIds.Health, StatIds.AttackDamage })
                    if (unit.Stats.TryGetValue(id, out var value))
                        unit.Stats[id] = value * multiplier / ProgressionDefinition.BasisPoints;

            foreach (var trait in ninja.Traits)
                unit.TraitIds.Add(trait.Id);

            foreach (var weapon in entry.Weapons)
            {
                if (weapon == null) continue;
                foreach (var effect in weapon.AllEffects())
                    if (effect != null) unit.Passives.Add(effect.ToSpec());
            }

            // Bonuses such as runes, in the order given, after the weapons.
            foreach (var effect in entry.Bonuses)
                if (effect != null) unit.Passives.Add(effect.ToSpec());

            // The tile the ninja starts on, last.
            var tile = TileAt(entry.Position);
            if (tile != null)
                foreach (var effect in tile.PassivesFor(ninja))
                    unit.Passives.Add(effect.ToSpec());

            return unit;
        }

        CombatUnitSpec BuildBoss(Entry entry)
        {
            var boss = entry.Boss;
            var unit = new CombatUnitSpec
            {
                DefinitionId = boss.Id,
                Team = entry.Team,
                Position = entry.Position,
                Skill = BuildSkill(boss.Skill),
                Size = boss.Size,
                Immobile = true,
                StunImmune = boss.StunImmune,
            };

            foreach (var stat in stats)
                unit.Stats[stat.Id] = Fixed.FromFloat(boss.GetBaseStat(stat));
            foreach (var entryStat in boss.BaseStats)
                if (entryStat.stat != null && !unit.Stats.ContainsKey(entryStat.stat.Id))
                    unit.Stats[entryStat.stat.Id] = Fixed.FromFloat(entryStat.value);

            // Its level scales base health and attack damage the same way a ninja's does.
            var multiplier = Progression != null ? Progression.StatMultiplier(entry.Rank.Level, 1) : ProgressionDefinition.BasisPoints;
            if (multiplier != ProgressionDefinition.BasisPoints)
                foreach (var id in new[] { StatIds.Health, StatIds.AttackDamage })
                    if (unit.Stats.TryGetValue(id, out var value))
                        unit.Stats[id] = value * multiplier / ProgressionDefinition.BasisPoints;

            // No trait IDs: a boss counts toward no synergy, and team synergies don't reach it.
            foreach (var effect in boss.Passives)
                if (effect != null) unit.Passives.Add(effect.ToSpec());
            foreach (var effect in entry.Bonuses)
                if (effect != null) unit.Passives.Add(effect.ToSpec());

            // Every tile under a hex it fills, last.
            foreach (var tile in TilesUnder(entry.Position, boss.Size))
                foreach (var effect in tile.PassivesFor(boss))
                    unit.Passives.Add(effect.ToSpec());

            return unit;
        }

        static SkillSpec BuildSkill(SkillDefinition skill)
        {
            if (skill == null) return null;

            var spec = new SkillSpec { Id = skill.Id, CastTicks = Fixed.SecondsToTicks(skill.CastTimeSeconds) };
            foreach (var action in skill.Actions)
                if (action != null) spec.Actions.Add(action.ToSpec());
            return spec;
        }

        static TraitSpec BuildTrait(TraitDefinition trait)
        {
            var spec = new TraitSpec { Id = trait.Id };
            foreach (var tier in trait.Tiers)
            {
                if (tier == null) continue;
                var tierSpec = new TraitTierSpec { RequiredCount = tier.requiredCount };
                foreach (var effect in tier.effects)
                    if (effect != null) tierSpec.Effects.Add(effect.ToSpec());
                spec.Tiers.Add(tierSpec);
            }

            return spec;
        }

        readonly struct Entry
        {
            public readonly int Team;
            public readonly NinjaDefinition Ninja;
            public readonly BossDefinition Boss;
            public readonly HexCoord Position;
            public readonly NinjaRank Rank;
            public readonly WeaponDefinition[] Weapons;
            public readonly List<PassiveEffect> Bonuses;

            public Entry(int team, NinjaDefinition ninja, HexCoord position, NinjaRank rank, WeaponDefinition[] weapons, List<PassiveEffect> bonuses)
            {
                Team = team;
                Ninja = ninja;
                Boss = null;
                Position = position;
                Rank = rank;
                Weapons = weapons;
                Bonuses = bonuses;
            }

            public Entry(int team, BossDefinition boss, HexCoord position, NinjaRank rank, List<PassiveEffect> bonuses)
            {
                Team = team;
                Ninja = null;
                Boss = boss;
                Position = position;
                Rank = rank;
                Weapons = Array.Empty<WeaponDefinition>();
                Bonuses = bonuses;
            }
        }
    }
}
