using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// A stool in front of one seat that lifts short players to the board. Nobody sees it, it is
    /// only a collider. Nothing of it is synced: a slider on the table sets its height for the
    /// local player alone, and nobody else can stand on it or bump into it.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class Stool : UdonSharpBehaviour
    {
        [Tooltip("Height in centimetres. The maximum of the slider is as high as the stool goes.")]
        public Slider slider;
        public Text label;

        [Tooltip("What players stand on. It is one unit high and gets stretched up from the floor. Inactive while the stool is down.")]
        public BoxCollider body;

        [Tooltip("Metres per second. Slow enough to be comfortable in VR.")]
        public float speed = 0.25f;
        [Tooltip("Layers that count as floor: Default and Environment.")]
        public LayerMask floorLayers = 2049;

        private const float MetresPerCentimetre = 0.01f;
        private const float FloorSearchDistance = 3f;
        // How deep the feet may sink into the rising stool before the player is lifted.
        private const float SinkTolerance = 0.02f;

        private float chosenHeight;
        private float height;

        public void Start()
        {
            FindFloor();
            _Lower();
            Place();
        }

        /// <summary>The stool stands on the floor, however high the table was placed.</summary>
        private void FindFloor()
        {
            Vector3 start = transform.position;
            start.y = slider.transform.position.y;
            RaycastHit hit;
            if (Physics.Raycast(start, Vector3.down, out hit, FloorSearchDistance, floorLayers.value, QueryTriggerInteraction.Ignore))
                transform.position = hit.point;
        }

        public void _OnSliderChanged()
        {
            int centimetres = Mathf.RoundToInt(slider.value);
            chosenHeight = centimetres * MetresPerCentimetre;
            label.text = centimetres == 0 ? "Stool" : "Stool " + centimetres + " cm";
        }

        public void _Lower()
        {
            slider.SetValueWithoutNotify(0f);
            _OnSliderChanged();
        }

        public void Update()
        {
            if (height == chosenHeight) return;
            height = Mathf.MoveTowards(height, chosenHeight, speed * Time.deltaTime);
            Place();
            LiftPlayer();
        }

        private void Place()
        {
            body.gameObject.SetActive(height > 0f);
            body.transform.localScale = new Vector3(1f, height / transform.lossyScale.y, 1f);
        }

        /// <summary>
        /// Keeps the local player on top in case the collider rises through them. It never
        /// turns the view.
        /// </summary>
        private void LiftPlayer()
        {
            VRCPlayerApi player = Networking.LocalPlayer;
            if (!Utilities.IsValid(player)) return;

            Vector3 feet = transform.InverseTransformPoint(player.GetPosition());
            if (Mathf.Abs(feet.x) > body.size.x * 0.5f || Mathf.Abs(feet.z) > body.size.z * 0.5f) return;
            float feetHeight = feet.y * transform.lossyScale.y;
            if (feetHeight < -SinkTolerance || feetHeight > height - SinkTolerance) return;

            VRCPlayerApi.TrackingData origin = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Origin);
            player.TeleportTo(origin.position + Vector3.up * (height - feetHeight), origin.rotation,
                VRC_SceneDescriptor.SpawnOrientation.AlignRoomWithSpawnPoint, true);
        }
    }
}
