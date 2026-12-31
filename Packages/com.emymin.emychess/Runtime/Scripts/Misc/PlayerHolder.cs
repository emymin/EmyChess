
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Emychess.Misc
{
    /// <summary>
    /// Stores a player reference using object ownership, to keep track of who's playing
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class PlayerHolder : UdonSharpBehaviour
    {
        /// <summary>
        /// Can't set owner on an object without any networked data on it, so I'm just gonna put a smol synced bool that doesn't do anything
        /// </summary>
        [UdonSynced]
        private bool _donotuse;

        [UdonSynced][HideInInspector] public int requesterPlayerId = -1;
        [UdonSynced][HideInInspector] public int requestNonce;

        /// <summary>Starts a durable seat request owned by the requesting player.</summary>
        public void _BeginSeatRequest()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;

            Networking.SetOwner(localPlayer, gameObject);
            requesterPlayerId = localPlayer.playerId;
            int nonce = Networking.GetServerTimeInMilliseconds();
            if (nonce == 0) nonce = 1;
            if (nonce == requestNonce) nonce++;
            requestNonce = nonce;
            _donotuse = !_donotuse;
            RequestSerialization();
        }

        /// <summary>Re-publishes the same request until ChessManager acknowledges it.</summary>
        public void _RetrySeatRequest()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;
            if (requesterPlayerId != localPlayer.playerId || requestNonce == 0)
            {
                _BeginSeatRequest();
                return;
            }

            Networking.SetOwner(localPlayer, gameObject);
            _donotuse = !_donotuse;
            RequestSerialization();
        }

        public void _SetOwner()
        {
            _BeginSeatRequest();
        }
        public VRCPlayerApi GetOwner()
        {
            return Networking.GetOwner(this.gameObject);
        }
    }
}
