using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// Carries a player's request for a seat to the owner of the table. Being the owner of this object
    /// proves who asks.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class PlayerHolder : UdonSharpBehaviour
    {
        [UdonSynced][HideInInspector] public int requesterPlayerId = -1;
        /// <summary>Tells one request from another. 0 as long as there was none.</summary>
        [UdonSynced][HideInInspector] public int requestNonce;

        public void _BeginSeatRequest()
        {
            int nonce = Networking.GetServerTimeInMilliseconds();
            if (nonce == 0 || nonce == requestNonce) nonce++;
            requestNonce = nonce;
            requesterPlayerId = Networking.LocalPlayer.playerId;
            Send();
        }

        /// <summary>Sends the same request again, or a new one if somebody else has asked meanwhile.</summary>
        public void _RetrySeatRequest()
        {
            if (requesterPlayerId == Networking.LocalPlayer.playerId) Send();
            else _BeginSeatRequest();
        }

        private void Send()
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            RequestSerialization();
        }
    }
}
