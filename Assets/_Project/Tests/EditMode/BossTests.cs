using System.Collections.Generic;
using System.Linq;
using NinjaRealm.Combat;
using NinjaRealm.Core.Campaign;
using NinjaRealm.Core.Content;
using NinjaRealm.Core.Definitions;
using NinjaRealm.Core.Fights;
using NinjaRealm.Core.Lineups;
using NinjaRealm.Core.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace NinjaRealm.Tests
{
    /// <summary>Boss creatures: big immobile units in the simulation, how fights build them from content, and where they fit.</summary>
    public class BossTests
    {
        const ulong Seed = 7;

        InMemoryContentSink sink;
        ContentDatabase database;
        readonly List<Object> created = new List<Object>();

        [OneTimeSetUp]
        public void CreateContent()
        {
            sink = new InMemoryContentSink();
            PrototypeContent.Build(sink);
            database = sink.CreateDatabase();
        }

        [OneTimeTearDown]
        public void DestroyContent()
        {
            foreach (var definition in sink.Definitions) Object.DestroyImmediate(definition);
            Object.DestroyImmediate(database);
        }

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var target in created) Object.DestroyImmediate(target);
            created.Clear();
        }

        // ---------------------------------------------------------------- simulation

        static CombatUnitSpec Unit(int team, HexCoord position, string id = null)
        {
            var spec = new CombatUnitSpec { DefinitionId = id ?? $"ninja.test{team}", Team = team, Position = position };
            spec.Stats[StatIds.Health] = 500 * Fixed.One;
            spec.Stats[StatIds.AttackDamage] = 50 * Fixed.One;
            spec.Stats[StatIds.AttackSpeed] = 1 * Fixed.One;
            spec.Stats[StatIds.Range] = 1 * Fixed.One;
            spec.Stats[StatIds.AbilityPower] = 100 * Fixed.One;
            spec.Stats[StatIds.CritDamage] = 150 * Fixed.One;
            spec.Stats[StatIds.MoveSpeed] = 2 * Fixed.One;
            return spec;
        }

        /// <summary>A boss in the middle of team 1's half: it fills (3,5) and the six hexes around it.</summary>
        static CombatUnitSpec BossUnit(long health = 5000)
        {
            var spec = Unit(1, new HexCoord(3, 5), "boss.test");
            spec.Stats[StatIds.Health] = health * Fixed.One;
            spec.Size = 1;
            spec.Immobile = true;
            spec.StunImmune = true;
            return spec;
        }

        static FightSetup Setup(params CombatUnitSpec[] units)
        {
            var setup = new FightSetup();
            setup.Units.AddRange(units);
            return setup;
        }

        [Test]
        public void Gap_CountsFromTheEdgeOfABigUnit()
        {
            var boss = BossUnit();
            var next = Unit(0, new HexCoord(3, 3));
            var far = Unit(0, new HexCoord(3, 1));
            var simulation = new CombatSimulation(Setup(boss, next, far), Seed);

            Assert.AreEqual(2, HexCoord.Distance(simulation.Units[0].Position, simulation.Units[1].Position));
            Assert.AreEqual(1, CombatUnit.Gap(simulation.Units[0], simulation.Units[1]), "Two hexes from the middle is next to the boss.");
            Assert.AreEqual(3, CombatUnit.Gap(simulation.Units[0], simulation.Units[2]));
            Assert.IsTrue(simulation.Units[0].Covers(new HexCoord(4, 5)));
            Assert.IsFalse(simulation.Units[0].Covers(new HexCoord(5, 5)));
        }

        [Test]
        public void Boss_NeverMoves_AndNobodyStepsIntoTheHexesItFills()
        {
            var boss = BossUnit(100000);
            boss.Stats[StatIds.AttackDamage] = 1 * Fixed.One;
            var a = Unit(0, new HexCoord(1, 0));
            var b = Unit(0, new HexCoord(5, 1));
            var c = Unit(0, new HexCoord(3, 2));
            var simulation = new CombatSimulation(Setup(boss, a, b, c), Seed);

            for (var i = 0; i < 10 * Fixed.TicksPerSecond; i++)
            {
                simulation.Step();
                for (var u = 1; u < simulation.Units.Count; u++)
                    Assert.IsFalse(simulation.Units[0].Covers(simulation.Units[u].Position), $"Unit {u} stepped into the boss at tick {simulation.Tick}.");
            }

            Assert.IsEmpty(simulation.Events.Where(e => e.Type == CombatEventType.Move && e.Source == 0));
            Assert.AreEqual(new HexCoord(3, 5), simulation.Units[0].Position);
        }

        [Test]
        public void Melee_ReachesTheBossFromItsOuterRing()
        {
            var boss = BossUnit();
            boss.Stats[StatIds.AttackDamage] = 1 * Fixed.One;
            var ninja = Unit(0, new HexCoord(3, 1));
            var simulation = new CombatSimulation(Setup(boss, ninja), Seed);

            for (var i = 0; i < 5 * Fixed.TicksPerSecond; i++) simulation.Step();

            Assert.IsNotEmpty(simulation.Events.Where(e => e.Type == CombatEventType.Attack && e.Source == 1 && e.Target == 0));
            Assert.AreEqual(1, CombatUnit.Gap(simulation.Units[0], simulation.Units[1]));
        }

        [Test]
        public void Boss_ReachesMeleeNinjasNextToItsEdge()
        {
            var boss = BossUnit();
            var ninja = Unit(0, new HexCoord(3, 3));
            ninja.Stats[StatIds.Health] = 100000 * Fixed.One;
            var simulation = new CombatSimulation(Setup(boss, ninja), Seed);

            for (var i = 0; i < 2 * Fixed.TicksPerSecond; i++) simulation.Step();

            Assert.IsNotEmpty(simulation.Events.Where(e => e.Type == CombatEventType.Attack && e.Source == 0 && e.Target == 1));
        }

        [Test]
        public void Stun_DoesNotLandOnABoss()
        {
            var boss = BossUnit();
            var stunner = Unit(0, new HexCoord(3, 3));
            var onHit = new TriggeredSpec { Holders = EffectScope.Self, Trigger = EffectTrigger.OnAttackHit };
            onHit.Actions.Add(new StatusSpec { Target = new TargetSpec(TargetKind.CurrentTarget), Status = StatusKind.Stun, DurationTicks = 3 * Fixed.TicksPerSecond });
            stunner.Passives.Add(onHit);
            var simulation = new CombatSimulation(Setup(boss, stunner), Seed);

            for (var i = 0; i < 4 * Fixed.TicksPerSecond; i++) simulation.Step();

            Assert.IsNotEmpty(simulation.Events.Where(e => e.Type == CombatEventType.Attack && e.Source == 1), "The ninja attacked.");
            Assert.IsEmpty(simulation.Events.Where(e => e.Type == CombatEventType.StatusApplied && e.Target == 0 && e.Detail == (int)StatusKind.Stun));
            Assert.IsNotEmpty(simulation.Events.Where(e => e.Type == CombatEventType.Attack && e.Source == 0), "The boss kept attacking.");
        }

        [Test]
        public void BossArea_HitsNinjasNextToItsEdge_AndNotFurther()
        {
            var boss = BossUnit();
            boss.Stats[StatIds.MaxMana] = 10 * Fixed.One;
            boss.Stats[StatIds.StartMana] = 10 * Fixed.One;
            boss.Skill = new SkillSpec { Id = "skill.slam" };
            boss.Skill.Actions.Add(new DamageSpec
            {
                Target = new TargetSpec(TargetKind.EnemiesInRadiusOfSelf, radius: 1),
                DamageType = DamageType.True,
                BaseDamage = 100 * Fixed.One,
            });
            var near = Unit(0, new HexCoord(2, 3));
            var far = Unit(0, new HexCoord(5, 1));
            far.Stats[StatIds.MoveSpeed] = 100;
            var simulation = new CombatSimulation(Setup(boss, near, far), Seed);

            while (!simulation.Events.Any(e => e.Type == CombatEventType.Cast)) simulation.Step();

            var hit = simulation.Events.Where(e => e.Type == CombatEventType.Damage && e.Source == 0).Select(e => e.Target).ToList();
            CollectionAssert.Contains(hit, 1);
            CollectionAssert.DoesNotContain(hit, 2);
        }

        // ---------------------------------------------------------------- content and fights

        BossDefinition Boss(string name) => database.Get<BossDefinition>("boss." + name);

        NinjaDefinition Ninja(string name) => database.Get<NinjaDefinition>("ninja." + name);

        [Test]
        public void PrototypeBosses_AreTheTrollTheDragonAndTheKraken()
        {
            var ids = database.GetAll<BossDefinition>().Select(boss => boss.Id).OrderBy(id => id).ToList();
            CollectionAssert.AreEqual(new[] { "boss.abyssal_kraken", "boss.ember_dragon", "boss.moss_troll" }, ids);

            foreach (var boss in database.GetAll<BossDefinition>())
            {
                CollectionAssert.IsEmpty(boss.ValidateSelf().ToList(), boss.Id);
                Assert.AreEqual(1, boss.Size, boss.Id);
                Assert.AreEqual(TraitKind.Element, boss.Element.Kind, boss.Id);
            }

            CollectionAssert.IsEmpty(database.GetAll<NinjaDefinition>().Where(ninja => ninja.Id.StartsWith("boss.")).ToList());
        }

        [Test]
        public void AddBoss_BuildsABigImmobileUnitThatCountsTowardNoSynergy()
        {
            var troll = Boss("moss_troll");
            var builder = CombatSetupBuilder.FromDatabase(database);
            builder.AddLineup(0, new[] { new LineupSlot(Ninja("kaito"), 3, 3) });
            builder.AddBoss(1, troll, builder.TeamPosition(1, 3, 1));
            var setup = builder.Build();

            var unit = setup.Units.Single(u => u.DefinitionId == troll.Id);
            Assert.AreEqual(1, unit.Team);
            Assert.AreEqual(new HexCoord(3, 6), unit.Position);
            Assert.AreEqual(1, unit.Size);
            Assert.IsTrue(unit.Immobile);
            Assert.IsTrue(unit.StunImmune);
            Assert.IsEmpty(unit.TraitIds);
            Assert.AreEqual(troll.Skill.Id, unit.Skill.Id);
            Assert.AreEqual(troll.Passives.Count, unit.Passives.Count);
            Assert.AreEqual(Fixed.FromFloat(troll.GetBaseStat(database.Get<StatDefinition>("stat.health"))), unit.Stats[StatIds.Health]);
            Assert.IsFalse(setup.Traits.Any(t => t.Id == troll.Element.Id), "The troll adds no Earth synergy.");
        }

        [Test]
        public void AddBoss_ScalesWithLevelLikeANinja()
        {
            var dragon = Boss("ember_dragon");
            long HealthAt(int level)
            {
                var builder = CombatSetupBuilder.FromDatabase(database);
                builder.AddBoss(1, dragon, builder.TeamPosition(1, 3, 1), level);
                return builder.Build().Units[0].Stats[StatIds.Health];
            }

            Assert.Greater(HealthAt(10), HealthAt(1));
        }

        [Test]
        public void TilesUnderAnyHexTheBossFills_GiveItTheirEffects()
        {
            var dragon = Boss("ember_dragon");
            var brazier = database.Get<TileDefinition>("tile.ember_brazier");
            var spring = database.Get<TileDefinition>("tile.sacred_spring");
            var stats = database.Get<StatDefinition>("stat.attack_damage");

            long AttackDamage(params BoardTile[] tiles)
            {
                var builder = CombatSetupBuilder.FromDatabase(database);
                builder.AddLineup(0, new[] { new LineupSlot(Ninja("daichi"), 3, 3) });
                builder.AddBoss(1, dragon, builder.TeamPosition(1, 3, 1));
                builder.AddTiles(tiles);
                var simulation = new CombatSimulation(builder.Build(), Seed);
                return simulation.Units[1].GetStat(StatIds.AttackDamage);
            }

            var plain = AttackDamage();
            // (4,1) on the enemy half is next to the middle hex (3,1), so the dragon fills it.
            Assert.AreEqual(Fixed.AddPercent(plain, 20 * Fixed.One), AttackDamage(new BoardTile(brazier, 1, 4, 1)), "Fire boss on an Ember Brazier.");
            Assert.AreEqual(plain, AttackDamage(new BoardTile(brazier, 1, 6, 1)), "A tile outside what it fills does nothing.");
            Assert.AreEqual(plain, AttackDamage(new BoardTile(spring, 1, 4, 1)), "Sacred Spring only slows Fire's attack speed.");
            Assert.Greater(dragon.GetBaseStat(stats), 0f);
        }

        [Test]
        public void FitsOnHalf_KeepsEveryHexABossFillsOnItsTeamsHalf()
        {
            Assert.IsTrue(LineupRules.FitsOnHalf(1, 3, 1, 1));
            Assert.IsTrue(LineupRules.FitsOnHalf(1, 3, 2, 1));
            Assert.IsFalse(LineupRules.FitsOnHalf(1, 3, 0, 1), "The back row has no row behind it.");
            Assert.IsFalse(LineupRules.FitsOnHalf(1, 3, 3, 1), "The front row would reach over the middle.");
            Assert.IsFalse(LineupRules.FitsOnHalf(1, 0, 1, 1), "The left edge.");
            Assert.IsTrue(LineupRules.FitsOnHalf(0, 0, 0, 0), "A ninja fits anywhere.");
        }

        [Test]
        public void Stage_FlagsACreatureThatDoesNotFitOrStandsOnANinja()
        {
            var lineup = ScriptableObject.CreateInstance<LineupDefinition>();
            created.Add(lineup);
            lineup.Configure("Escort", new[] { new LineupSlot(Ninja("kaito"), 3, 3), new LineupSlot(Ninja("hana"), 0, 0) });
            var stage = ScriptableObject.CreateInstance<StageDefinition>();
            created.Add(stage);
            stage.Configure(lineup, 4, StageKind.Boss, 1);

            stage.SetCreature(Boss("moss_troll"), 3, 1);
            CollectionAssert.IsEmpty(stage.ValidateSelf().ToList());

            stage.SetCreature(Boss("moss_troll"), 3, 2);
            Assert.IsTrue(stage.ValidateSelf().Any(m => m.Contains("Kaito")), "Kaito stands in the troll's front ring.");

            stage.SetCreature(Boss("moss_troll"), 3, 0);
            Assert.IsTrue(stage.ValidateSelf().Any(m => m.Contains("does not fit")));
        }

        [Test]
        public void AddStage_PutsTheStagesCreatureOnTheEnemyHalf()
        {
            var lineup = ScriptableObject.CreateInstance<LineupDefinition>();
            created.Add(lineup);
            lineup.Configure("Escort", new[] { new LineupSlot(Ninja("kaito"), 3, 3) });
            var stage = ScriptableObject.CreateInstance<StageDefinition>();
            created.Add(stage);
            stage.Configure(lineup, 5, StageKind.Boss, 1);
            stage.SetCreature(Boss("abyssal_kraken"), 3, 1);

            var builder = CombatSetupBuilder.FromDatabase(database);
            builder.AddLineup(0, new[] { new LineupSlot(Ninja("daichi"), 3, 3) });
            builder.AddStage(stage);
            var setup = builder.Build();

            Assert.AreEqual(3, setup.Units.Count);
            var kraken = setup.Units.Single(u => u.DefinitionId == "boss.abyssal_kraken");
            Assert.AreEqual(builder.TeamPosition(1, 3, 1), kraken.Position);

            var result = new CombatSimulation(setup, Seed).Run();
            Assert.IsNotNull(result);
        }
    }
}
