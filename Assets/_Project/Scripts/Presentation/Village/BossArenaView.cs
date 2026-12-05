using System;
using NinjaRealm.Core.Definitions;
using NinjaRealm.Core.Progression;
using NinjaRealm.Presentation.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace NinjaRealm.Presentation.Village
{
    /// <summary>
    /// The Boss Arena's panel: today's fights with a button to buy more, and a card per boss with
    /// its ranks, what a kill pays and the button that goes to battle. Bosses open once beaten in
    /// the campaign, and each rank once the one below it is killed. Styles: UI/Styles/Panels.uss.
    /// </summary>
    public sealed class BossArenaView
    {
        readonly Func<ProfileService> profile;
        readonly Action<bool, string> show;
        readonly Action changed;
        readonly Action goToBattle;
        BossDefinition picked;
        int pickedRank;

        /// <param name="show">Shows the result of an action.</param>
        /// <param name="changed">Rebuilds the view after an action changed the save.</param>
        /// <param name="goToBattle">Loads the battle scene, where the picked boss is fought.</param>
        public BossArenaView(Func<ProfileService> profile, Action<bool, string> show, Action changed, Action goToBattle)
        {
            this.profile = profile;
            this.show = show;
            this.changed = changed;
            this.goToBattle = goToBattle;
        }

        ProfileService Profile => profile();

        public VisualElement Body()
        {
            var save = Profile;
            var root = GameUi.Element("roster");
            root.Add(Attempts(save));

            var bosses = save.ArenaBosses();
            if (bosses.Count == 0)
            {
                root.Add(GameUi.Label("There are no bosses. Run Ninja Realm > Content > Reset Prototype Content to Defaults.", "note"));
                return root;
            }

            if (picked == null || !bosses.Contains(picked)) picked = FirstOpen(save, bosses);
            if (pickedRank < 1 || !save.IsBossRankOpen(picked, pickedRank)) pickedRank = Math.Max(1, save.HighestOpenBossRank(picked));

            var cards = GameUi.Element("recruits");
            for (var i = 0; i < bosses.Count; i++) cards.Add(Card(save, bosses[i], i == bosses.Count - 1));
            root.Add(cards);
            root.Add(Details(save, picked, pickedRank));
            return root;
        }

        static BossDefinition FirstOpen(ProfileService save, System.Collections.Generic.List<BossDefinition> bosses)
        {
            // The newest boss beaten, so the arena opens on the strongest one unlocked.
            BossDefinition open = null;
            foreach (var boss in bosses)
                if (save.IsBossUnlocked(boss)) open = boss;
            return open ?? bosses[0];
        }

        VisualElement Attempts(ProfileService save)
        {
            var now = DateTime.Now;
            var row = GameUi.Element("section-row");
            var left = save.ArenaAttemptsLeft(now);
            var free = save.Progression.ArenaFreeAttempts;
            var bought = save.ArenaAttemptsBought(now);
            var text = $"<b>{left}</b> fight{(left == 1 ? "" : "s")} left today ({free} free a day" +
                       (bought > 0 ? $", {bought} bought" : "") + "). A fight is spent when it starts, won or lost; only a kill pays.";
            row.Add(GameUi.Label(text, "note", "wrap"));

            var price = save.NextArenaAttemptPrice(now);
            if (price >= 0)
            {
                var buy = GameUi.Button($"Buy a fight  ({price} Gold)", () => Did(save.TryBuyArenaAttempt(DateTime.Now, out var result), result), "button--small");
                buy.SetEnabled(save.CannotBuyArenaAttempt(now) == null);
                row.Add(buy);
            }
            else
            {
                row.Add(GameUi.Label("Come back after midnight", "muted"));
            }

            return row;
        }

        VisualElement Card(ProfileService save, BossDefinition boss, bool last)
        {
            var open = save.IsBossUnlocked(boss);
            var card = new Button(() =>
            {
                if (picked == boss) return;
                picked = boss;
                pickedRank = Math.Max(1, save.HighestOpenBossRank(boss));
                changed?.Invoke();
            });
            card.AddToClassList("card");
            card.AddToClassList("recruit");
            card.AddToClassList("boss-card");
            card.EnableInClassList("recruit--last", last);
            card.EnableInClassList("boss-card--picked", boss == picked);
            card.style.borderTopColor = boss.Element != null ? boss.Element.Color : Color.grey;

            card.Add(GameUi.Label(boss.DisplayName, "ninja-name"));
            card.Add(GameUi.Label(boss.Element != null ? $"{boss.Element.DisplayName} boss" : "Boss", "recruit__line"));
            card.Add(GameUi.Label(PaysText(boss), "recruit__line", "muted"));
            var stage = save.BossStage(boss);
            if (!open)
                card.Add(GameUi.Label(stage != null ? $"Locked: beat stage {save.Campaign.LabelOf(stage)}" : "Locked", "recruit__line"));
            else
            {
                var killed = save.BossRankKilled(boss);
                card.Add(GameUi.Label(killed > 0 ? $"Best kill: rank {ProfileService.RomanRank(killed)}" : "Not killed yet", "recruit__line"));
            }

            return card;
        }

        /// <summary>What kind of reward a boss's kills pay, from its rank I kill reward.</summary>
        static string PaysText(BossDefinition boss)
        {
            var reward = boss.ArenaRank(1)?.kill;
            if (reward == null) return "";
            var parts = new System.Collections.Generic.List<string>();
            if (reward.gold > 0) parts.Add("Gold");
            if (reward.steel > 0) parts.Add("Steel");
            if (reward.karma > 0) parts.Add("Karma");
            if (reward.components > 0 || reward.componentChance > 0) parts.Add("weapons");
            if (reward.runeChance > 0) parts.Add("runes");
            if (reward.shards > 0) parts.Add("ninja shards");
            return parts.Count == 0 ? "" : "Pays " + string.Join(", ", parts);
        }

        VisualElement Details(ProfileService save, BossDefinition boss, int rank)
        {
            var details = GameUi.Element("card", "arena-details");
            details.style.borderLeftColor = boss.Element != null ? boss.Element.Color : Color.grey;
            details.Add(GameUi.Label($"{boss.DisplayName}", "section-title"));
            details.Add(GameUi.Label(boss.Description, "note", "wrap"));
            if (boss.Skill != null) details.Add(GameUi.Label($"<b>{boss.Skill.DisplayName}</b>  {boss.Skill.Description}", "small", "wrap"));

            // The ranks, I to V. A rank opens once the one below it is killed.
            var tabs = GameUi.Element("tabs");
            for (var r = 1; r <= boss.ArenaRanks.Count; r++)
            {
                var value = r;
                var killed = r <= save.BossRankKilled(boss);
                var tab = GameUi.Button($"Rank {ProfileService.RomanRank(r)}{(killed ? "  ★" : "")}", () =>
                {
                    if (pickedRank == value) return;
                    pickedRank = value;
                    changed?.Invoke();
                }, "tab");
                tab.EnableInClassList("tab--selected", r == rank);
                tab.SetEnabled(save.IsBossRankOpen(boss, r));
                tabs.Add(tab);
            }

            details.Add(tabs);

            var arenaRank = boss.ArenaRank(rank);
            if (arenaRank == null) return details;
            details.Add(GameUi.Label($"Level {arenaRank.level}, alone on the enemy half.", "small"));
            details.Add(GameUi.Label($"<b>A kill pays</b> {save.BossRewardText(arenaRank.kill)}.", "small", "wrap"));
            if (rank > save.BossRankKilled(boss))
                details.Add(GameUi.Label(
                    $"<color=#{PrototypeGui.Hex(PrototypeGui.Gold)}><b>First kill</b> adds {save.BossRewardText(arenaRank.firstKill)}" +
                    (boss.ArenaRank(rank + 1) != null ? $", and opens rank {ProfileService.RomanRank(rank + 1)}." : ".") + "</color>",
                    "small", "wrap"));

            var problem = save.CannotFightBoss(boss, rank, DateTime.Now);
            var canGo = GameScenes.CanLoad(GameScenes.Battle);
            var fight = GameUi.Button($"To battle: {boss.DisplayName}, rank {ProfileService.RomanRank(rank)}", () => GoToBattle(boss, rank), "button--primary", "arena-fight");
            fight.SetEnabled(problem == null && canGo);
            details.Add(fight);
            if (problem != null) details.Add(GameUi.Label(problem, "small", "danger-text", "wrap"));
            else if (!canGo) details.Add(GameUi.Label("The battle scene is not in the build settings. Run Ninja Realm > Scenes > Create Village Scene.", "small", "danger-text"));
            else details.Add(GameUi.Label("You set up your lineup before the fight. The fight is spent when you press Fight.", "small", "muted"));
            return details;
        }

        void GoToBattle(BossDefinition boss, int rank)
        {
            var save = Profile;
            if (!save.PickBossFight(boss, rank, out var problem))
            {
                show?.Invoke(false, problem);
                return;
            }

            goToBattle?.Invoke();
        }

        void Did(bool succeeded, string result)
        {
            show?.Invoke(succeeded, result);
            changed?.Invoke();
        }
    }
}
