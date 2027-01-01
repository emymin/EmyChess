using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

namespace Emychess.Misc
{
    /// <summary>
    /// The sign above the middle of the board that tells when the table waits for somebody who is away
    /// or disconnected. After a while <see cref="ChessManager"/> lets everybody reset the table.
    /// </summary>
    /// <remarks>
    /// Every player counts the time alone, so it works while the player who is away owns the table or
    /// has a sleeping headset. Somebody who joins starts at zero and sees the sign later than the others.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class AfkWarning : UdonSharpBehaviour
    {
        public ChessManager chessManager;
        [Tooltip("Seconds without any click, trigger or grab until a player counts as away. A disconnected player has the same time to come back. Then everybody can reset the table.")]
        public float afterSeconds = 180f;
        [Tooltip("Metres around the table within which a player's clicks and grabs count.")]
        public float tableRadius = 3f;

        public GameObject sign;
        [Header("One element per side of the sign")]
        public Text[] titles;
        public Text[] hints;

        /// <summary>The table has waited long enough, so everybody may reset it.</summary>
        [HideInInspector] public bool isOverdue;

        private const float CheckInterval = 1f;
        private const float NoticeInterval = 5f;
        private float lastInput;
        private float nextNotice;
        private int turn;
        private string title = "";

        public void Start()
        {
            lastInput = Time.time;
            sign.SetActive(false);
            SendCustomEventDelayedSeconds(nameof(_Check), CheckInterval);
        }

        public void _Check()
        {
            SendCustomEventDelayedSeconds(nameof(_Check), CheckInterval);

            // Every move and every other player to wait for starts the time again.
            int currentTurn = chessManager.GetTurn();
            string currentTitle = GetTitle();
            if (currentTurn != turn || currentTitle != title || currentTitle == "") lastInput = Time.time;
            turn = currentTurn;
            title = currentTitle;
            Refresh();
        }

        public override void InputUse(bool value, UdonInputEventArgs args) { if (value) NoticeInput(); }
        public override void InputGrab(bool value, UdonInputEventArgs args) { if (value) NoticeInput(); }

        /// <summary>Tells everybody that the player the table waits for is here.</summary>
        private void NoticeInput()
        {
            if (Time.time < nextNotice || !IsWaitingForLocalPlayer()) return;
            if (Vector3.Distance(Networking.LocalPlayer.GetPosition(), transform.position) > tableRadius) return;
            nextNotice = Time.time + NoticeInterval;
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayerIsHere));
        }

        public void PlayerIsHere()
        {
            lastInput = Time.time;
            Refresh();
        }

        /// <summary>A headset that wakes up has missed what the players did meanwhile.</summary>
        public override void OnPlayerSuspendChanged(VRCPlayerApi player)
        {
            if (Utilities.IsValid(player) && player.isLocal && !player.isSuspended) PlayerIsHere();
        }

        private bool IsWaitingForLocalPlayer()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            return (chessManager.IsAwaited(true) && chessManager.GetPlayer(true) == localPlayer) ||
                   (chessManager.IsAwaited(false) && chessManager.GetPlayer(false) == localPlayer);
        }

        /// <summary>Names the players the table waits for. Empty if there are none.</summary>
        private string GetTitle()
        {
            bool paused = chessManager.IsPaused();
            bool white = paused ? chessManager.IsSeatKept(true) : chessManager.IsAwaited(true);
            bool black = paused ? chessManager.IsSeatKept(false) : chessManager.IsAwaited(false);
            if (!white && !black) return "";
            string first = chessManager.GetSeatName(white);
            string second = chessManager.GetSeatName(!black);
            string names = first == second ? first : first + " and " + second;
            return names + (paused ? " disconnected" : first == second ? " is AFK" : " are AFK");
        }

        private string GetHint()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (chessManager.IsSeatKeptFor(localPlayer, true)) return "Press Play White to continue";
            if (chessManager.IsSeatKeptFor(localPlayer, false)) return "Press Play Black to continue";
            if (IsWaitingForLocalPlayer()) return "Click or grab anything to keep your seat";
            return isOverdue ? "Anyone can hold Reset to free the table" : "Game paused, their seat is kept";
        }

        private void Refresh()
        {
            bool wasOverdue = isOverdue;
            isOverdue = Time.time - lastInput >= afterSeconds;
            bool show = isOverdue || chessManager.IsPaused();
            sign.SetActive(show);
            if (show)
            {
                string hint = GetHint();
                foreach (Text line in titles) line.text = title;
                foreach (Text line in hints) line.text = hint;
            }
            if (isOverdue != wasOverdue) chessManager._RefreshUI();
        }
    }
}
