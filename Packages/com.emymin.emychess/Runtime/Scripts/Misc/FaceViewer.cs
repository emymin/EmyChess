using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// Turns its object to the side of the table from which the local player looks, so that everybody
    /// reads the signs above the board from the front.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class FaceViewer : UdonSharpBehaviour
    {
        [Tooltip("Metres from the middle line within which it keeps its side, so that it stays calm for somebody who stands there.")]
        public float margin = 0.2f;

        private const float CheckInterval = 0.25f;
        private bool turned;

        public void Start()
        {
            _Check();
        }

        public void _Check()
        {
            SendCustomEventDelayedSeconds(nameof(_Check), CheckInterval);
            if (Networking.LocalPlayer == null) return;
            Vector3 head = Networking.LocalPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            float side = Vector3.Dot(head - transform.position, transform.parent.forward);
            if (Mathf.Abs(side) < margin || turned == (side < 0f)) return;
            turned = !turned;
            transform.localRotation = Quaternion.Euler(0f, turned ? 180f : 0f, 0f);
        }
    }
}
