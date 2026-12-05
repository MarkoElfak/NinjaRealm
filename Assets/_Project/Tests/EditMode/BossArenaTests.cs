using System;
using System.Linq;
using NinjaRealm.Core.Campaign;
using NinjaRealm.Core.Content;
using NinjaRealm.Core.Definitions;
using NinjaRealm.Core.Fights;
using NinjaRealm.Core.Progression;
using NinjaRealm.Core.Prototype;
using NUnit.Framework;
using Object = UnityEngine.Object;

namespace NinjaRealm.Tests
{
    /// <summary>The Boss Arena: which bosses and ranks are open, the day's attempts, and what a kill pays.</summary>
    public class BossArenaTests
    {
        static readonly DateTime Today = new DateTime(2026, 12, 5, 10, 0, 0);
        static readonly DateTime LateToday = new DateTime(2026, 12, 5, 23, 59, 0);
        static readonly DateTime Tomorrow = new DateTime(2026, 12, 6, 0, 1, 0);

        InMemoryContentSink sink;
        ContentDatabase database;
        ProgressionDefinition progression;
        MemorySaveStorage storage;
        ProfileService service;

        [SetUp]
        public void CreateProfile()
        {
            sink = new InMemoryContentSink();
            PrototypeContent.Build(sink);
            database = sink.CreateDatabase();
            progression = ProfileService.FindProgression(database);
            storage = new MemorySaveStorage();
            service = ProfileService.Load(storage, database, 42);
            service.Clock = () => Today;
        }

        [TearDown]
        public void DestroyContent()
        {
            foreach (var definition in sink.Definitions) Object.DestroyImmediate(definition);
            Object.DestroyImmediate(database);
        }

        BossDefinition Boss(string name) => database.Get<BossDefinition>("boss." + name);

        int Gold => service.Balance(progression.Gold);

        int Steel => service.Balance(progression.Steel);

        int Karma => service.Balance(progression.Karma);

        int Components => service.OwnedWeapons().Where(w => w.Tier == WeaponTier.Component).Sum(w => service.WeaponCount(w));

        /// <summary>Beats the boss's campaign stage, which opens it in the arena.</summary>
        void Unlock(BossDefinition boss) => service.ApplyStageResult(service.BossStage(boss), 1, 1);

        /// <summary>Picks, starts and finishes one fight.</summary>
        BossFightRewards Fight(BossDefinition boss, int rank, bool won, int seed = 1, DateTime? day = null)
        {
            Assert.IsTrue(service.PickBossFight(boss, rank, out var picked), picked);
            Assert.IsTrue(service.TryStartBossFight(day ?? Today, out var started), started);
            return service.ApplyBossFightResult(won, seed);
        }

        // ---------------------------------------------------------------- content

        [Test]
        public void PrototypeBosses_HaveFiveRanksThatGetHarder()
        {
            var bosses = service.ArenaBosses();
            CollectionAssert.AreEqual(new[] { Boss("moss_troll"), Boss("ember_dragon"), Boss("abyssal_kraken") }, bosses,
                "in the order the campaign meets them");
            foreach (var boss in bosses)
            {
                Assert.AreEqual(5, boss.ArenaRanks.Count, boss.Id);
                Assert.That(boss.ArenaRanks[0].level, Is.GreaterThan(service.BossStage(boss).Level), boss.Id + ": rank I is above its stage");
                CollectionAssert.IsEmpty(boss.ValidateSelf(), boss.Id);
            }

            Assert.AreEqual(3, progression.ArenaFreeAttempts);
            CollectionAssert.AreEqual(new[] { 200, 400, 800 }, progression.ArenaAttemptPrices);
        }

        [Test]
        public void EachBoss_PaysItsOwnWay()
        {
            var troll = Boss("moss_troll").ArenaRanks;
            var dragon = Boss("ember_dragon").ArenaRanks;
            var kraken = Boss("abyssal_kraken").ArenaRanks;
            Assert.IsTrue(troll.All(r => r.kill.steel > 0 && r.kill.components > 0 && r.kill.karma == 0 && r.kill.gold == 0));
            Assert.IsTrue(dragon.All(r => r.kill.karma > 0 && r.kill.runeChance > 0 && r.kill.steel == 0 && r.kill.gold == 0));
            Assert.IsTrue(kraken.All(r => r.kill.gold > 0 && r.kill.shards > 0 && r.kill.karma == 0 && r.kill.steel == 0));
        }

        // ---------------------------------------------------------------- unlocking

        [Test]
        public void Boss_OpensOnceBeatenInTheCampaign_AndEachRankAfterTheOneBelow()
        {
            var troll = Boss("moss_troll");
            Assert.IsFalse(service.IsBossUnlocked(troll));
            Assert.AreEqual(0, service.HighestOpenBossRank(troll));
            Assert.IsFalse(service.PickBossFight(troll, 1, out var message));
            StringAssert.Contains("1-8", message);

            Unlock(troll);
            Assert.IsTrue(service.IsBossRankOpen(troll, 1));
            Assert.IsFalse(service.IsBossRankOpen(troll, 2));
            Assert.IsFalse(service.IsBossUnlocked(Boss("ember_dragon")));

            Fight(troll, 1, true);
            Assert.AreEqual(1, service.BossRankKilled(troll));
            Assert.IsTrue(service.IsBossRankOpen(troll, 2));
            Assert.IsFalse(service.IsBossRankOpen(troll, 3));
        }

        // ---------------------------------------------------------------- attempts

        [Test]
        public void ThreeFreeFightsADay_ThenThreeForGold_ThenNoneUntilMidnight()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);
            service.Profile.wallet.Add(progression.Gold, 5000);

            Assert.AreEqual(3, service.ArenaAttemptsLeft(Today));
            Assert.IsNotNull(service.CannotBuyArenaAttempt(Today), "free fights come first");
            for (var i = 0; i < 3; i++) Fight(troll, 1, false);
            Assert.AreEqual(0, service.ArenaAttemptsLeft(Today));
            Assert.IsNotNull(service.CannotFightBoss(troll, 1, Today));
            Assert.IsFalse(service.TryStartBossFight(Today, out _));

            foreach (var price in new[] { 200, 400, 800 })
            {
                Assert.AreEqual(price, service.NextArenaAttemptPrice(Today));
                var gold = Gold;
                Assert.IsTrue(service.TryBuyArenaAttempt(LateToday, out var bought), bought);
                Assert.AreEqual(gold - price, Gold);
                Fight(troll, 1, false, day: LateToday);
            }

            Assert.AreEqual(-1, service.NextArenaAttemptPrice(Today));
            Assert.IsFalse(service.TryBuyArenaAttempt(Today, out var refused));
            StringAssert.Contains("midnight", refused);

            Assert.AreEqual(3, service.ArenaAttemptsLeft(Tomorrow));
            Assert.AreEqual(200, service.NextArenaAttemptPrice(Tomorrow));
            Fight(troll, 1, false, day: Tomorrow);
            Assert.AreEqual(2, service.ArenaAttemptsLeft(Tomorrow));
        }

        [Test]
        public void BuyingAFight_NeedsTheGold()
        {
            Unlock(Boss("moss_troll"));
            for (var i = 0; i < 3; i++) Fight(Boss("moss_troll"), 1, false);
            service.Profile.wallet.Add(progression.Gold, -Gold + 150);

            Assert.IsFalse(service.TryBuyArenaAttempt(Today, out var message));
            StringAssert.Contains("200", message);
            Assert.AreEqual(150, Gold);
            Assert.AreEqual(0, service.ArenaAttemptsLeft(Today));
        }

        [Test]
        public void PickingABoss_SpendsNothing_StartingAFightSpendsAnAttempt()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);

            Assert.IsTrue(service.PickBossFight(troll, 1, out _));
            Assert.AreEqual(3, service.ArenaAttemptsLeft(Today));
            Assert.AreEqual(troll, service.PickedBoss(out var rank));
            Assert.AreEqual(1, rank);

            Assert.IsTrue(service.TryStartBossFight(Today, out _));
            Assert.AreEqual(2, service.ArenaAttemptsLeft(Today));

            service.ClearBossFight();
            Assert.IsNull(service.PickedBoss(out _));
            Assert.AreEqual(2, service.ArenaAttemptsLeft(Today), "leaving a started fight doesn't give the attempt back");
            Assert.IsNull(service.ApplyBossFightResult(true, 1), "nothing to pay once the fight is gone");
        }

        // ---------------------------------------------------------------- rewards

        [Test]
        public void ALostFight_PaysNothing()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);
            var (gold, steel, karma, components) = (Gold, Steel, Karma, Components);

            var rewards = Fight(troll, 1, false);

            Assert.IsFalse(rewards.Won);
            Assert.IsFalse(rewards.FirstKill);
            Assert.AreEqual((gold, steel, karma, components), (Gold, Steel, Karma, Components));
            Assert.AreEqual(0, service.BossRankKilled(troll));
        }

        [Test]
        public void AResult_WithoutAStartedFight_PaysNothing()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);
            Assert.IsNull(service.ApplyBossFightResult(true, 1));

            service.PickBossFight(troll, 1, out _);
            Assert.IsNull(service.ApplyBossFightResult(true, 1), "picked but not started");

            Fight(troll, 1, true);
            Assert.IsNull(service.ApplyBossFightResult(true, 2), "one result per fight");
        }

        [Test]
        public void TheFirstKill_PaysItsBonus_LaterKillsPayTheKillReward()
        {
            var troll = Boss("moss_troll");
            var rank = troll.ArenaRank(1);
            Unlock(troll);

            var steel = Steel;
            var components = Components;
            var first = Fight(troll, 1, true);
            Assert.IsTrue(first.Won);
            Assert.IsTrue(first.FirstKill);
            Assert.AreEqual(rank.kill.steel + rank.firstKill.steel, first.Steel);
            Assert.AreEqual(steel + first.Steel, Steel);
            Assert.AreEqual(rank.kill.components + rank.firstKill.components, first.Components.Count);
            Assert.AreEqual(components + first.Components.Count, Components);

            var again = Fight(troll, 1, true);
            Assert.IsFalse(again.FirstKill);
            Assert.AreEqual(rank.kill.steel, again.Steel);
            Assert.AreEqual(1, service.BossRankKilled(troll));
        }

        [Test]
        public void TheDragon_PaysKarma_AndCanDropANewRune()
        {
            var dragon = Boss("ember_dragon");
            Unlock(dragon);
            service.Profile.bosses.Add(new BossProgress { id = dragon.Id, rank = 2 });
            var runes = service.OwnedRunes().Count;
            var karma = Karma;

            var rewards = Fight(dragon, 3, true);

            Assert.IsTrue(rewards.FirstKill);
            Assert.IsNotNull(rewards.Rune, "rank III's first kill always drops a rune");
            Assert.AreEqual(runes + 1, service.OwnedRunes().Count);
            Assert.AreEqual(dragon.ArenaRank(3).kill.karma + dragon.ArenaRank(3).firstKill.karma, rewards.Karma);
            Assert.AreEqual(karma + rewards.Karma, Karma);
        }

        [Test]
        public void ARuneDrop_PaysKarma_WhenEveryRuneIsOwned()
        {
            var dragon = Boss("ember_dragon");
            Unlock(dragon);
            service.Profile.bosses.Add(new BossProgress { id = dragon.Id, rank = 2 });
            foreach (var rune in service.AllRunes())
                if (!service.OwnsRune(rune)) service.Profile.runes.Add(new OwnedRune { id = rune.Id });

            var rewards = Fight(dragon, 3, true);

            Assert.IsNull(rewards.Rune);
            Assert.AreEqual(dragon.ArenaRank(3).kill.karma + dragon.ArenaRank(3).firstKill.karma + progression.ArenaRuneKarma, rewards.Karma);
        }

        [Test]
        public void TheKraken_PaysGold_AndShardsForOwnedNinjas()
        {
            var kraken = Boss("abyssal_kraken");
            Unlock(kraken);
            var gold = Gold;
            var shards = service.Profile.ninjas.Sum(n => n.shards + n.stars * 100);
            var ninjas = service.Profile.ninjas.Count;

            var rewards = Fight(kraken, 1, true);

            var rank = kraken.ArenaRank(1);
            Assert.AreEqual(rank.kill.gold + rank.firstKill.gold, rewards.Gold);
            Assert.AreEqual(gold + rewards.Gold, Gold);
            Assert.AreEqual(rank.kill.shards + rank.firstKill.shards, rewards.Shards.Count);
            Assert.AreEqual(ninjas, service.Profile.ninjas.Count, "shards never recruit a new ninja");
            Assert.Greater(service.Profile.ninjas.Sum(n => n.shards + n.stars * 100), shards);
        }

        [Test]
        public void Drops_AreTheSameForTheSameSeed()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);
            service.Profile.bosses.Add(new BossProgress { id = troll.Id, rank = 5 });
            var a = Fight(troll, 5, true, seed: 99).Components.Select(w => w.Id).ToList();
            var b = Fight(troll, 5, true, seed: 99).Components.Select(w => w.Id).ToList();
            CollectionAssert.AreEqual(a, b);
        }

        // ---------------------------------------------------------------- fights and saves

        [Test]
        public void AddArenaBoss_PutsTheBossAloneAtItsRankLevel()
        {
            var dragon = Boss("ember_dragon");
            long HealthAt(int rank)
            {
                var builder = CombatSetupBuilder.FromDatabase(database);
                builder.AddArenaBoss(dragon, rank);
                return builder.Build().Units.Single().Stats[NinjaRealm.Combat.StatIds.Health];
            }

            var setup = CombatSetupBuilder.FromDatabase(database).AddArenaBoss(dragon, 1).Build();
            Assert.AreEqual(dragon.Id, setup.Units.Single().DefinitionId);
            Assert.AreEqual(1, setup.Units[0].Team);
            Assert.Greater(HealthAt(5), HealthAt(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => CombatSetupBuilder.FromDatabase(database).AddArenaBoss(dragon, 6));
        }

        [Test]
        public void ArenaProgress_SurvivesALoad()
        {
            var troll = Boss("moss_troll");
            Unlock(troll);
            Fight(troll, 1, true);
            service.PickBossFight(troll, 2, out _);

            var loaded = ProfileService.Load(new MemorySaveStorage(storage.Text), database, 2);

            Assert.IsNull(loaded.LoadProblem);
            Assert.AreEqual(1, loaded.BossRankKilled(troll));
            Assert.AreEqual(2, loaded.ArenaAttemptsLeft(Today));
            Assert.AreEqual(troll, loaded.PickedBoss(out var rank));
            Assert.AreEqual(2, rank);
        }

        [Test]
        public void AVersion4Save_LoadsWithTodaysFreeFights()
        {
            const string json = "{\"version\":4,\"clanLevel\":3}";
            Assert.IsTrue(SaveFile.TryRead(json, out var profile, out var problem), problem);
            var loaded = new ProfileService(profile, database, progression);

            Assert.AreEqual(SaveFile.CurrentVersion, profile.version);
            Assert.IsEmpty(profile.bosses);
            Assert.AreEqual(3, loaded.ArenaAttemptsLeft(Today));
            Assert.IsNull(loaded.PickedBoss(out _));
        }

        [Test]
        public void Load_DropsUnknownBossesAndRanksPastTheTop()
        {
            const string json = "{\"version\":5,\"bosses\":[{\"id\":\"boss.gone\",\"rank\":2},{\"id\":\"boss.moss_troll\",\"rank\":9}]," +
                                "\"arenaBoss\":\"boss.gone\",\"arenaRank\":1,\"arenaStarted\":true,\"arenaBought\":12}";
            Assert.IsTrue(SaveFile.TryRead(json, out var profile, out var problem), problem);
            var loaded = new ProfileService(profile, database, progression);

            Assert.AreEqual(1, profile.bosses.Count);
            Assert.AreEqual(5, loaded.BossRankKilled(Boss("moss_troll")));
            Assert.IsNull(loaded.PickedBoss(out _));
            Assert.IsFalse(profile.arenaStarted);
            Assert.AreEqual(3, profile.arenaBought);
        }
    }
}
