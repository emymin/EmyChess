using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Emychess.Interactions
{
    /// <summary>A local desktop-only interaction collider for one legal destination square.</summary>
    // The prefab keeps each target inactive until Board exposes a selected piece's legal moves.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class LegalMoveTarget : UdonSharpBehaviour
    {
        [HideInInspector] public Board board;
        [HideInInspector] public int x;
        [HideInInspector] public int y;

        public override void Interact()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (localPlayer == null || localPlayer.IsUserInVR() || board == null) return;
            board.TryDesktopMove(x, y);
        }
    }
}
