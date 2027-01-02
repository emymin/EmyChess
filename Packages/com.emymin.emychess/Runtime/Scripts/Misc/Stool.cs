using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// A stool in front of one seat that lifts short players to the board. A slider on the table
    /// sets its height for everybody.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class Stool : UdonSharpBehaviour
    {
        [Tooltip("Height in centimetres. The maximum of the slider is as high as the stool goes.")]
        public Slider slider;
        public Text label;
        [Tooltip("The slider and its label. ChessManager hides them while somebody else has the seat.")]
        public GameObject controls;

        [Header("What players stand on, hidden while the stool is down")]
        public GameObject step;
        [Tooltip("One unit high. It is stretched from the floor to the plate.")]
        public BoxCollider body;
        public Transform plate;

        [Tooltip("Metres per second. Slow enough to be comfortable in VR.")]
        public float speed = 0.25f;
        [Tooltip("Layers that count as floor: Default and Environment.")]
        public LayerMask floorLayers = 2049;

        private const float MetresPerCentimetre = 0.01f;
        private const float FloorSearchDistance = 3f;
        // How deep the feet may sink into the rising stool before the player is lifted.
        private const float SinkTolerance = 0.02f;

        [UdonSynced] private int chosenHeight;
        private float height;

        public void Start()
        {
            FindFloor();
            ShowChosenHeight();
            Place();
        }

        /// <summary>The stool stands on the floor, however high the table was placed.</summary>
        private void FindFloor()
        {
            Vector3 start = transform.position;
            start.y = controls.transform.position.y;
            RaycastHit hit;
            if (Physics.Raycast(start, Vector3.down, out hit, FloorSearchDistance, floorLayers.value, QueryTriggerInteraction.Ignore))
                transform.position = hit.point;
        }

        public void _OnSliderChanged() { SetHeight(Mathf.RoundToInt(slider.value)); }

        public void _Lower() { SetHeight(0); }

        private void SetHeight(int centimetres)
        {
            if (centimetres == chosenHeight) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            chosenHeight = centimetres;
            RequestSerialization();
            ShowChosenHeight();
        }

        public override void OnDeserialization() { ShowChosenHeight(); }

        private void ShowChosenHeight()
        {
            slider.SetValueWithoutNotify(chosenHeight);
            label.text = chosenHeight == 0 ? "Stool" : "Stool " + chosenHeight + " cm";
        }

        public void Update()
        {
            float target = chosenHeight * MetresPerCentimetre;
            if (height == target) return;
            height = Mathf.MoveTowards(height, target, speed * Time.deltaTime);
            Place();
            LiftPlayer();
        }

        private void Place()
        {
            float units = height / transform.lossyScale.y;
            step.SetActive(height > 0f);
            body.transform.localScale = new Vector3(1f, units, 1f);
            plate.localPosition = new Vector3(0f, units, 0f);
        }

        /// <summary>
        /// Keeps the local player on top in case the collider rises through them. Everybody
        /// does this for themselves, and it never turns the view.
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
