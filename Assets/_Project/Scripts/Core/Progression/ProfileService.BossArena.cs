using System;
using System.Collections.Generic;
using System.Globalization;
using NinjaRealm.Combat;
using NinjaRealm.Core.Campaign;
using NinjaRealm.Core.Definitions;

namespace NinjaRealm.Core.Progression
{
    /// <summary>What a Boss Arena fight paid, for the result screen.</summary>
    public sealed class BossFightRewards
    {
        public BossDefinition Boss;
        public int Rank;
        public bool Won;

        /// <summary>The first kill at this rank, which pays its bonus and opens the next rank.</summary>
        public bool FirstKill;

        public int Gold;
        public int Steel;
        public int Karma;
        public readonly List<WeaponDefinition> Components = new List<WeaponDefinition>();

        /// <summary>The rune it dropped, or null. When every rune was owned the drop paid Karma instead.</summary>
        public RuneDefinition Rune;

        /// <summary>One line per shard, such as "Hana gained a shard (2 / 3 to 2 stars)."</summary>
        public readonly List<string> Shards = new List<string>();
    }

    /// <summary>
    /// The Boss Arena: bosses beaten in the campaign come back here to be fought again at five
    /// ranks. Every fight, won or lost, spends one of the day's attempts (free ones first, then
    /// any bought with Gold), and only a kill pays. The first kill at a rank pays a bonus and
    /// opens the next rank. Days follow the date passed in, like the Dojo: the game passes the
    /// local date, so the free fights come back at midnight.
    /// </summary>
    public sealed partial class ProfileService
    {
        /// <summary>Every boss with arena ranks, in the order the campaign meets them, then the rest by ID.</summary>
        public List<BossDefinition> ArenaBosses()
        {
            var bosses = new List<BossDefinition>();
            foreach (var stage in Campaign.Stages)
                if (stage.Creature != null && stage.Creature.ArenaRanks.Count > 0 && !bosses.Contains(stage.Creature))
                    bosses.Add(stage.Creature);

            var rest = new List<BossDefinition>();
            foreach (var boss in Content.GetAll<BossDefinition>())
                if (boss.ArenaRanks.Count > 0 && !bosses.Contains(boss)) rest.Add(boss);
            rest.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            bosses.AddRange(rest);
            return bosses;
        }

        /// <summary>The first campaign stage the boss ends, or null.</summary>
        public StageDefinition BossStage(BossDefinition boss)
        {
            if (boss == null) return null;
            foreach (var stage in Campaign.Stages)
                if (stage.Creature == boss) return stage;
            return null;
        }

        /// <summary>True once the boss is beaten in the campaign (a boss on no stage is always open).</summary>
        public bool IsBossUnlocked(BossDefinition boss)
        {
            if (boss == null || boss.ArenaRanks.Count == 0) return false;
            var stage = BossStage(boss);
            return stage == null || HasCleared(stage);
        }

        /// <summary>The highest rank killed in the arena, 0 for none.</summary>
        public int BossRankKilled(BossDefinition boss)
        {
            if (boss == null) return 0;
            foreach (var progress in Profile.bosses)
                if (progress.id == boss.Id) return progress.rank;
            return 0;
        }

        /// <summary>True when this rank can be fought: the boss is unlocked and the rank before it is killed.</summary>
        public bool IsBossRankOpen(BossDefinition boss, int rank) =>
            IsBossUnlocked(boss) && rank >= 1 && rank <= boss.ArenaRanks.Count && rank <= BossRankKilled(boss) + 1;

        /// <summary>The highest rank open for this boss, 0 when it is locked.</summary>
        public int HighestOpenBossRank(BossDefinition boss) =>
            IsBossUnlocked(boss) ? Math.Min(boss.ArenaRanks.Count, BossRankKilled(boss) + 1) : 0;

        // ---------------------------------------------------------------- attempts

        static string DateOf(DateTime today) => today.ToString(DateFormat, CultureInfo.InvariantCulture);

        bool IsArenaDay(DateTime today) => Profile.arenaDate == DateOf(today);

        /// <summary>Fights started today.</summary>
        public int ArenaAttemptsUsed(DateTime today) => IsArenaDay(today) ? Profile.arenaUsed : 0;

        /// <summary>Extra fights bought today.</summary>
        public int ArenaAttemptsBought(DateTime today) => IsArenaDay(today) ? Profile.arenaBought : 0;

        /// <summary>Fights left today: the free ones and any bought, less those started.</summary>
        public int ArenaAttemptsLeft(DateTime today) =>
            Math.Max(0, Progression.ArenaFreeAttempts + ArenaAttemptsBought(today) - ArenaAttemptsUsed(today));

        /// <summary>Gold for the next extra fight today, or -1 when no more can be bought today.</summary>
        public int NextArenaAttemptPrice(DateTime today)
        {
            var bought = ArenaAttemptsBought(today);
            var prices = Progression.ArenaAttemptPrices;
            return bought < prices.Count ? prices[bought] : -1;
        }

        /// <summary>Why an extra fight can't be bought now, or null if it can.</summary>
        public string CannotBuyArenaAttempt(DateTime today)
        {
            if (ArenaAttemptsLeft(today) > 0) return "You still have a fight left today.";
            var price = NextArenaAttemptPrice(today);
            if (price < 0) return "No more fights today. They come back at midnight.";
            return Balance(Progression.Gold) < price ? $"Another fight costs {price} {Name(Progression.Gold)}." : null;
        }

        /// <summary>Buys one more fight for today with Gold, once the free ones are spent.</summary>
        public bool TryBuyArenaAttempt(DateTime today, out string message)
        {
            message = CannotBuyArenaAttempt(today);
            if (message != null) return false;

            var price = NextArenaAttemptPrice(today);
            StartArenaDay(today);
            Profile.wallet.TrySpend(Progression.Gold, price);
            Profile.arenaBought++;
            message = $"You bought another fight for {price} {Name(Progression.Gold)}.";
            Save();
            return true;
        }

        void StartArenaDay(DateTime today)
        {
            if (IsArenaDay(today)) return;
            Profile.arenaDate = DateOf(today);
            Profile.arenaUsed = 0;
            Profile.arenaBought = 0;
        }

        // ---------------------------------------------------------------- fights

        /// <summary>The boss picked for the battle scene, or null for a campaign fight.</summary>
        public BossDefinition PickedBoss(out int rank)
        {
            rank = Profile.arenaRank;
            return !string.IsNullOrEmpty(Profile.arenaBoss) && Content.TryGet<BossDefinition>(Profile.arenaBoss, out var boss) ? boss : null;
        }

        /// <summary>Why this boss and rank can't be fought today, or null if they can.</summary>
        public string CannotFightBoss(BossDefinition boss, int rank, DateTime today)
        {
            if (boss == null || boss.ArenaRanks.Count == 0) return "There's no boss there.";
            if (!IsBossUnlocked(boss))
            {
                var stage = BossStage(boss);
                return $"Beat {boss.DisplayName} in the campaign first (stage {Campaign.LabelOf(stage)}).";
            }

            if (rank < 1 || rank > boss.ArenaRanks.Count) return $"{boss.DisplayName} has no rank {RomanRank(rank)}.";
            if (!IsBossRankOpen(boss, rank)) return $"Kill {boss.DisplayName} at rank {RomanRank(rank - 1)} first.";
            if (ArenaAttemptsLeft(today) <= 0)
                return NextArenaAttemptPrice(today) >= 0
                    ? "No free fights left today. Buy another, or come back after midnight."
                    : "No fights left today. They come back at midnight.";
            return null;
        }

        /// <summary>Picks a boss and rank for the battle scene. Nothing is spent until the fight starts.</summary>
        public bool PickBossFight(BossDefinition boss, int rank, out string message)
        {
            if (!IsBossRankOpen(boss, rank))
            {
                message = CannotFightBoss(boss, rank, DateTime.MinValue) ?? "That rank isn't open.";
                return false;
            }

            Profile.arenaBoss = boss.Id;
            Profile.arenaRank = rank;
            Profile.arenaStarted = false;
            message = null;
            Save();
            return true;
        }

        /// <summary>Forgets the picked boss, so the battle scene fights the campaign again.</summary>
        public void ClearBossFight()
        {
            if (string.IsNullOrEmpty(Profile.arenaBoss) && !Profile.arenaStarted) return;
            Profile.arenaBoss = string.Empty;
            Profile.arenaRank = 0;
            Profile.arenaStarted = false;
            Save();
        }

        /// <summary>
        /// Spends one of today's fights on the picked boss. Call when the fight starts: leaving
        /// the fight, losing it or closing the game doesn't give the attempt back.
        /// </summary>
        public bool TryStartBossFight(DateTime today, out string message)
        {
            var boss = PickedBoss(out var rank);
            message = boss == null ? "Pick a boss in the Boss Arena first." : CannotFightBoss(boss, rank, today);
            if (message != null) return false;

            StartArenaDay(today);
            Profile.arenaUsed++;
            Profile.arenaStarted = true;
            Save();
            return true;
        }

        /// <summary>
        /// Pays a finished boss fight. Only a kill pays: the rank's kill reward, and on the first
        /// kill at the rank its first kill bonus too. Returns null when no boss fight was started.
        /// The seed makes the drops the same every time for the same fight.
        /// </summary>
        public BossFightRewards ApplyBossFightResult(bool won, int seed)
        {
            var boss = PickedBoss(out var rank);
            var arenaRank = boss?.ArenaRank(rank);
            if (!Profile.arenaStarted || arenaRank == null) return null;

            Profile.arenaStarted = false;
            var rewards = new BossFightRewards { Boss = boss, Rank = rank, Won = won };
            if (won)
            {
                var random = new DeterministicRandom(unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0xB055));
                rewards.FirstKill = rank > BossRankKilled(boss);
                Pay(arenaRank.kill, boss, random, rewards);
                if (rewards.FirstKill)
                {
                    Pay(arenaRank.firstKill, boss, random, rewards);
                    SetBossRank(boss, rank);
                }
            }

            Save();
            return rewards;
        }

        void SetBossRank(BossDefinition boss, int rank)
        {
            foreach (var progress in Profile.bosses)
            {
                if (progress.id != boss.Id) continue;
                progress.rank = Math.Max(progress.rank, rank);
                return;
            }

            Profile.bosses.Add(new BossProgress { id = boss.Id, rank = rank });
        }

        void Pay(BossReward reward, BossDefinition boss, DeterministicRandom random, BossFightRewards into)
        {
            if (reward == null) return;
            Profile.wallet.Add(Progression.Gold, reward.gold);
            Profile.wallet.Add(Progression.Steel, reward.steel);
            Profile.wallet.Add(Progression.Karma, reward.karma);
            into.Gold += Math.Max(0, reward.gold);
            into.Steel += Math.Max(0, reward.steel);
            into.Karma += Math.Max(0, reward.karma);

            var components = new List<WeaponDefinition>();
            foreach (var weapon in Content.GetAll<WeaponDefinition>())
                if (weapon.Tier == WeaponTier.Component) components.Add(weapon);
            var count = Math.Max(0, reward.components) + (reward.componentChance > 0 && random.RollBasisPoints(reward.componentChance) ? 1 : 0);
            for (var i = 0; i < count && components.Count > 0; i++)
            {
                var drop = components[random.Range(0, components.Count)];
                AddWeapon(Profile, drop.Id, 1);
                into.Components.Add(drop);
            }

            if (reward.runeChance > 0 && random.RollBasisPoints(reward.runeChance))
            {
                var rune = RollNewRune(random);
                if (rune != null)
                {
                    GiveRune(rune);
                    into.Rune = rune;
                }
                else
                {
                    Profile.wallet.Add(Progression.Karma, Progression.ArenaRuneKarma);
                    into.Karma += Progression.ArenaRuneKarma;
                }
            }

            for (var i = 0; i < reward.shards; i++)
            {
                var ninja = RollShardNinja(boss, random);
                if (ninja == null) break;
                into.Shards.Add(Gain(ninja));
            }
        }

        /// <summary>A rune the player doesn't own, weighted like the Shrine's offers by rarity, or null when they own them all.</summary>
        RuneDefinition RollNewRune(DeterministicRandom random)
        {
            var runes = new List<RuneDefinition>();
            var weights = new List<int>();
            var total = 0;
            foreach (var rune in AllRunes())
            {
                if (OwnsRune(rune)) continue;
                var weight = Math.Max(0, Progression.RuneOfferFor(rune.Rarity)?.weight ?? 0);
                if (weight == 0) continue;
                runes.Add(rune);
                weights.Add(weight);
                total += weight;
            }

            if (total <= 0) return null;
            var roll = random.Range(0, total);
            for (var i = 0; i < runes.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0) return runes[i];
            }

            return runes[runes.Count - 1];
        }

        /// <summary>Adds a rune at rank I, for free, and sets it in the first empty altar slot it fits.</summary>
        void GiveRune(RuneDefinition rune)
        {
            Profile.runes.Add(new OwnedRune { id = rune.Id, rank = 1, goldSpent = 0 });
            var slot = Profile.runeSlots.IndexOf(string.Empty);
            if (slot < 0 || CannotSetRune(slot, rune) != null) return;
            BankRuneKarma();
            Profile.runeSlots[slot] = rune.Id;
        }

        /// <summary>An owned ninja that can take a shard: one of the boss's element when there is one, else any.</summary>
        NinjaDefinition RollShardNinja(BossDefinition boss, DeterministicRandom random)
        {
            var element = new List<NinjaDefinition>();
            var any = new List<NinjaDefinition>();
            foreach (var ninja in OwnedNinjas())
            {
                if (CannotGain(ninja) != null) continue;
                any.Add(ninja);
                if (boss.Element != null && ninja.Element == boss.Element) element.Add(ninja);
            }

            var pool = element.Count > 0 ? element : any;
            return pool.Count > 0 ? pool[random.Range(0, pool.Count)] : null;
        }

        /// <summary>What a reward holds, such as "300 Gold, 1 weapon component and a 20% chance of a rune".</summary>
        public string BossRewardText(BossReward reward)
        {
            var parts = new List<string>();
            if (reward == null) return "nothing";
            if (reward.gold > 0) parts.Add($"{reward.gold} {Name(Progression.Gold)}");
            if (reward.steel > 0) parts.Add($"{reward.steel} {Name(Progression.Steel)}");
            if (reward.karma > 0) parts.Add($"{reward.karma} {Name(Progression.Karma)}");
            if (reward.components > 0) parts.Add(reward.components == 1 ? "a weapon component" : $"{reward.components} weapon components");
            if (reward.componentChance > 0)
                parts.Add($"a {Percent(reward.componentChance)} chance of {(reward.components > 0 ? "another" : "a weapon component")}");
            if (reward.runeChance >= ProgressionDefinition.BasisPoints) parts.Add("a new rune");
            else if (reward.runeChance > 0) parts.Add($"a {Percent(reward.runeChance)} chance of a new rune");
            if (reward.shards > 0) parts.Add(reward.shards == 1 ? "a ninja shard" : $"{reward.shards} ninja shards");
            if (parts.Count == 0) return "nothing";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        static string Percent(int basisPoints) =>
            (basisPoints / 100f).ToString(basisPoints % 100 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + "%";

        void CleanArena()
        {
            var profile = Profile;
            profile.bosses ??= new List<BossProgress>();
            var seen = new HashSet<string>();
            profile.bosses.RemoveAll(progress => progress == null || progress.rank <= 0 ||
                                                 !Content.TryGet<BossDefinition>(progress.id, out _) || !seen.Add(progress.id));
            foreach (var progress in profile.bosses)
                progress.rank = Math.Min(progress.rank, Content.Get<BossDefinition>(progress.id).ArenaRanks.Count);
            profile.bosses.RemoveAll(progress => progress.rank <= 0);

            profile.arenaDate ??= string.Empty;
            profile.arenaUsed = Math.Max(0, profile.arenaUsed);
            profile.arenaBought = Math.Max(0, Math.Min(Progression.ArenaAttemptPrices.Count, profile.arenaBought));

            profile.arenaBoss ??= string.Empty;
            var picked = PickedBoss(out var rank);
            if (picked == null || picked.ArenaRank(rank) == null)
            {
                profile.arenaBoss = string.Empty;
                profile.arenaRank = 0;
                profile.arenaStarted = false;
            }
        }
    }
}
