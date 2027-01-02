using JetBrains.Annotations;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace Emychess.Misc
{
    /// <summary>One finished game on the <see cref="MatchHistory"/> board, with a button for its PGN.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class MatchRow : UdonSharpBehaviour
    {
        public MatchHistory history;
        [Tooltip("Everything on the row. It is hidden while there is no game for it.")]
        public GameObject content;
        public Text whiteName;
        public Text blackName;
        public Text result;
        [Header("Colours of the result")]
        public Color whiteWinColor = Color.white;
        public Color blackWinColor = Color.black;
        public Color drawColor = Color.gray;

        private string pgn = "";

        /// <param name="game">White, Black, the result and the PGN. Anything shorter hides the row.</param>
        public void _Show(string[] game)
        {
            bool used = game.Length == 4;
            content.SetActive(used);
            if (!used) return;
            whiteName.text = game[0];
            blackName.text = game[1];
            bool whiteWon = game[2] == "1-0";
            bool blackWon = game[2] == "0-1";
            result.text = whiteWon ? "[White Win]" : blackWon ? "[Black Win]" : "[Draw]";
            result.color = whiteWon ? whiteWinColor : blackWon ? blackWinColor : drawColor;
            pgn = game[3];
        }

        [PublicAPI] public void _Export()
        {
            history._ExportPgn(pgn);
        }
    }
}
