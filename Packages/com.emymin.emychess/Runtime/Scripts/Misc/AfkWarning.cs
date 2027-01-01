using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

namespace Emychess.Misc
{
    /// <summary>
    /// The sign above the middle of the board that tells when the table waits for somebody who is away.
    /// While it shows, <see cref="ChessManager"/> lets everybody reset the table.
    /// </summary>
    /// <remarks>
    /// Every player counts the time alone, so it works while the player who is away owns the table or
    /// has a sleeping headset. Somebody who joins starts at zero and sees the sign later than the others.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class AfkWarning : UdonSharpBehaviour
    {
        public ChessManager chessManager;
        [Tooltip("Seconds without any click, trigger or grab until a player counts as away.")]
        public float afterSeconds = 180f;
        [Tooltip("Metres around the table within which a player's clicks and grabs count.")]
        public float tableRadius = 3f;

        public GameObject sign;
        [Header("One element per side of the sign")]
        public Text[] titles;
        public Text[] hints;

        [HideInInspector] public bool isShown;

        private const float CheckInterval = 1f;
        private const float NoticeInterval = 5f;
        private float lastInput;
        private float nextNotice;
        private int turn;

        public void Start()
        {
            lastInput = Time.time;
            sign.SetActive(false);
            SendCustomEventDelayedSeconds(nameof(_Check), CheckInterval);
        }

        public void _Check()
        {
            SendCustomEventDelayedSeconds(nameof(_Check), CheckInterval);

            int currentTurn = chessManager.GetTurn();
            if (currentTurn != turn || GetTitle() == "") lastInput = Time.time;
            turn = currentTurn;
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
            bool white = chessManager.IsAwaited(true);
            bool black = chessManager.IsAwaited(false);
            if (!white && !black) return "";
            VRCPlayerApi player = chessManager.GetPlayer(white);
            VRCPlayerApi other = chessManager.GetPlayer(!black);
            return player == other ? player.displayName + " is AFK" : player.displayName + " and " + other.displayName + " are AFK";
        }

        private void Refresh()
        {
            bool show = Time.time - lastInput >= afterSeconds;
            if (show)
            {
                string message = GetTitle();
                string hint = IsWaitingForLocalPlayer() ? "Click or grab anything to keep your seat" : "Anyone can hold Reset to free the table";
                foreach (Text title in titles) title.text = message;
                foreach (Text line in hints) line.text = hint;
            }
            if (show == isShown) return;
            isShown = show;
            sign.SetActive(show);
            chessManager._RefreshUI();
        }
    }
}
