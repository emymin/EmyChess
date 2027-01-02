using JetBrains.Annotations;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// The "Match History" wall board. One board follows any number of chess tables, shows their last
    /// games with the newest on top, and exports one of them or all as PGN.
    /// </summary>
    /// <remarks>
    /// The owner of a table adds the game that ended there. Two tables that finish at the same moment can
    /// overwrite each other's list, so the owners keep comparing and the missing game is added again.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class MatchHistory : UdonSharpBehaviour
    {
        [Tooltip("The ChessManager of every chess table that belongs to this board.")]
        public ChessManager[] tables;

        [Header("One element per row, top to bottom")]
        public MatchRow[] rows;

        [Header("Export")]
        public GameObject list;
        public GameObject exportPage;
        public InputField exportField;
        public Text exportButtonLabel;

        private const float CheckInterval = 0.25f;
        // Control characters, because a player's name can hold any visible one.
        private const char GameSeparator = '\u001E';
        private const char FieldSeparator = '\u001F';

        /// <summary>Newest first. The fields of a game are White, Black, the result and the PGN.</summary>
        [UdonSynced] private string games = "";
        /// <summary>For each table, the id of the game that has been added already.</summary>
        [UdonSynced] private int[] addedGames = new int[0];
        private bool received;
        private float nextCheck;

        public void Start()
        {
            if (addedGames.Length != tables.Length) addedGames = new int[tables.Length];
            exportPage.SetActive(false);
            Refresh();
            // Until the list has arrived, a player who joins must not write one of their own.
            if (Networking.IsOwner(gameObject)) RequestSerialization();
        }

        public override void OnDeserialization()
        {
            received = true;
            Refresh();
        }

        public void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            if (!received && !Networking.IsOwner(gameObject)) return;

            for (int i = 0; i < tables.Length; i++)
            {
                ChessManager table = tables[i];
                if (table == null || table.gameId == 0 || !Networking.IsOwner(table.gameObject)) continue;
                if (table.pgnResult == "*" || addedGames[i] == table.gameId) continue;

                Networking.SetOwner(Networking.LocalPlayer, gameObject);
                AddGame(table);
                addedGames[i] = table.gameId;
                Refresh();
                RequestSerialization();
            }
        }

        /// <summary>Puts the last game of a table on top. The oldest one makes room if every row is used.</summary>
        private void AddGame(ChessManager table)
        {
            string game = table.pgnWhiteName + FieldSeparator + table.pgnBlackName + FieldSeparator +
                          table.pgnResult + FieldSeparator + table.ExportPgnWithoutClocks();
            string[] older = games.Split(GameSeparator);
            games = games == "" ? game : game + GameSeparator + Notation.Join(older, rows.Length - 1, GameSeparator.ToString());
        }

        private void Refresh()
        {
            string[] shown = games.Split(GameSeparator);
            for (int i = 0; i < rows.Length; i++) rows[i]._Show(i < shown.Length ? shown[i].Split(FieldSeparator) : new string[0]);
        }

        /// <summary>Opens the text box with every game, or goes back to the list.</summary>
        [PublicAPI] public void _ToggleExport()
        {
            if (exportPage.activeSelf)
            {
                ShowExportPage(false);
                return;
            }

            string pgn = "";
            foreach (string game in games.Split(GameSeparator))
            {
                if (game != "") pgn += (pgn == "" ? "" : "\n\n") + game.Split(FieldSeparator)[3];
            }
            _ExportPgn(pgn == "" ? "No finished games yet." : pgn);
        }

        /// <summary>Swaps the list for a text box with this PGN, for this player only.</summary>
        public void _ExportPgn(string pgn)
        {
            exportField.text = pgn;
            ShowExportPage(true);
        }

        private void ShowExportPage(bool visible)
        {
            exportPage.SetActive(visible);
            list.SetActive(!visible);
            exportButtonLabel.text = visible ? "Back to the list" : "Export all";
        }
    }
}
