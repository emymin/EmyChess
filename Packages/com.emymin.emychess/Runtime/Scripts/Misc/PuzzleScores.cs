using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

namespace Emychess.Misc
{
    /// <summary>
    /// The "Puzzle Scores" wall board: the saved high scores of everybody in the instance, the best total on top.
    /// </summary>
    /// <remarks>
    /// VRChat sends the saved data of every player to all others, so this syncs nothing itself. The scores
    /// belong to the players and not to a table, so the board needs no connection to one.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PuzzleScores : UdonSharpBehaviour
    {
        [Header("One element per row, top to bottom")]
        [Tooltip("They are hidden while there is no player for them.")]
        public GameObject[] rows;
        public Text[] playerNames;
        public Text[] easyScores;
        public Text[] mediumScores;
        public Text[] hardScores;
        public Text[] totals;

        // Saved data also changes while a player drags a slider, and somebody who leaves is still listed at that moment.
        private const float RefreshDelay = 0.5f;
        private bool refreshing;

        public void OnEnable() { RefreshSoon(); }
        public override void OnPlayerRestored(VRCPlayerApi player) { RefreshSoon(); }
        public override void OnPlayerDataUpdated(VRCPlayerApi player, PlayerData.Info[] infos) { RefreshSoon(); }
        public override void OnPlayerLeft(VRCPlayerApi player) { RefreshSoon(); }

        private void RefreshSoon()
        {
            if (refreshing) return;
            refreshing = true;
            SendCustomEventDelayedSeconds(nameof(_Refresh), RefreshDelay);
        }

        public void _Refresh()
        {
            refreshing = false;
            VRCPlayerApi[] players = VRCPlayerApi.GetPlayers(new VRCPlayerApi[VRCPlayerApi.GetPlayerCount()]);
            VRCPlayerApi[] ranking = new VRCPlayerApi[players.Length];
            int[] rankingTotals = new int[players.Length];
            int ranked = 0;
            foreach (VRCPlayerApi player in players)
            {
                int total = GetTotal(player);
                if (total == 0) continue;
                int place = ranked++;
                for (; place > 0 && RanksAbove(player, total, ranking[place - 1], rankingTotals[place - 1]); place--)
                {
                    ranking[place] = ranking[place - 1];
                    rankingTotals[place] = rankingTotals[place - 1];
                }
                ranking[place] = player;
                rankingTotals[place] = total;
            }

            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].SetActive(i < ranked);
                if (i < ranked) ShowPlayer(i, ranking[i], rankingTotals[i]);
            }
        }

        /// <summary>With the same total, the lower id is on top, because the list of players can have another order for everybody.</summary>
        private bool RanksAbove(VRCPlayerApi player, int total, VRCPlayerApi other, int otherTotal)
        {
            return total > otherTotal || (total == otherTotal && player.playerId < other.playerId);
        }

        private int GetTotal(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player)) return 0;
            int total = 0;
            for (int i = 0; i < PuzzleRecords.Difficulties; i++) total += PuzzleRecords.Get(player, i);
            return total;
        }

        private void ShowPlayer(int row, VRCPlayerApi player, int total)
        {
            playerNames[row].text = player.displayName;
            easyScores[row].text = PuzzleRecords.Get(player, PuzzleRecords.Easy).ToString();
            mediumScores[row].text = PuzzleRecords.Get(player, PuzzleRecords.Medium).ToString();
            hardScores[row].text = PuzzleRecords.Get(player, PuzzleRecords.Hard).ToString();
            totals[row].text = total.ToString();
        }
    }
}
