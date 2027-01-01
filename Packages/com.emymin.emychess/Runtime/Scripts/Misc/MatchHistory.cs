using JetBrains.Annotations;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// The "Match History" wall board. One board follows any number of chess tables, shows their last
    /// games with the newest on top, and exports them as one PGN.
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
        public GameObject[] rows;
        public Text[] whiteNames;
        public Text[] blackNames;
        public Text[] results;
        [Header("Colours of the result")]
        public Color whiteWinColor = Color.white;
        public Color blackWinColor = Color.black;
        public Color drawColor = Color.gray;

        [Header("Export")]
        public GameObject list;
        public GameObject exportPage;
        public InputField exportField;
        public Text exportButtonLabel;

        private const float CheckInterval = 0.25f;
        // Control characters, because a player's name can hold any visible one.
        private const char GameSeparator = '\u001E';
        private const char FieldSeparator = '\u001F';

        /// <summary>Newest first. The fields of a game are its id, White, Black, the result and the PGN.</summary>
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
                bool finished = table.pgnResult != "*";
                if (finished == (addedGames[i] == table.gameId)) continue;

                // A game that goes on after Undo is taken off the list until it ends again.
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
                games = WithoutGame(table.gameId.ToString(), finished ? Describe(table) : "");
                addedGames[i] = finished ? table.gameId : 0;
                Refresh();
                RequestSerialization();
            }
        }

        private string Describe(ChessManager table)
        {
            return table.gameId.ToString() + FieldSeparator + table.pgnWhiteName + FieldSeparator + table.pgnBlackName +
                   FieldSeparator + table.pgnResult + FieldSeparator + table.ExportPgnWithoutClocks();
        }

        /// <summary>The list without the given game, below a new one if there is one, cut to the number of rows.</summary>
        private string WithoutGame(string id, string newGame)
        {
            string result = newGame;
            int count = newGame == "" ? 0 : 1;
            foreach (string game in games.Split(GameSeparator))
            {
                if (game == "" || game.Split(FieldSeparator)[0] == id || count == rows.Length) continue;
                result += count == 0 ? game : GameSeparator + game;
                count++;
            }
            return result;
        }

        private void Refresh()
        {
            string[] shown = games.Split(GameSeparator);
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < shown.Length && shown[i] != "";
                rows[i].SetActive(used);
                if (!used) continue;
                string[] fields = shown[i].Split(FieldSeparator);
                whiteNames[i].text = fields[1];
                blackNames[i].text = fields[2];
                bool whiteWon = fields[3] == "1-0";
                bool blackWon = fields[3] == "0-1";
                results[i].text = whiteWon ? "[White Win]" : blackWon ? "[Black Win]" : "[Draw]";
                results[i].color = whiteWon ? whiteWinColor : blackWon ? blackWinColor : drawColor;
            }
        }

        /// <summary>Swaps the list for a text box with every game on it, for this player only.</summary>
        [PublicAPI] public void _ToggleExport()
        {
            bool export = !exportPage.activeSelf;
            exportPage.SetActive(export);
            list.SetActive(!export);
            exportButtonLabel.text = export ? "Back to the list" : "Export PGN";
            if (!export) return;

            string pgn = "";
            foreach (string game in games.Split(GameSeparator))
            {
                if (game != "") pgn += (pgn == "" ? "" : "\n\n") + game.Split(FieldSeparator)[4];
            }
            exportField.text = pgn == "" ? "No finished games yet." : pgn;
        }
    }
}
