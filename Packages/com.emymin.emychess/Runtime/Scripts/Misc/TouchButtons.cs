using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;

namespace Emychess.Misc
{
    /// <summary>
    /// Lets VR players use what is close to their hand with the trigger, instead of the laser pointer.
    /// Desktop players keep using the mouse.
    /// </summary>
    /// <remarks>
    /// The nearest control within reach of a hand gets the outline that VRChat gives to everything a player
    /// can use. Nothing happens from behind, or while that hand carries something.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class TouchButtons : UdonSharpBehaviour
    {
        [Tooltip("The canvases with the buttons. Each needs a collider, which carries the laser pointer and is switched off in VR.")]
        public RectTransform[] panels;

        [Header("Buttons, one entry each in all four lists")]
        public Button[] buttons;
        public UdonBehaviour[] targets;
        public string[] pressEvents;
        [Tooltip("Sent when the trigger is let go again. Empty for a button that is not held.")]
        public string[] releaseEvents;

        [Header("Sliders, they follow the hand while the trigger is held")]
        public Slider[] sliders;

        [Tooltip("Objects with an Interact event.")]
        public UdonBehaviour[] objects;

        [Tooltip("The hand that wears this view on its wrist cannot press the buttons on it. Can be empty.")]
        public BoardView2D view;

        [Tooltip("Played when a control is used. With the mouse or the laser pointer, the control plays it itself.")]
        public AudioSource clickSound;

        [Header("Distances in metres")]
        [Tooltip("How close a hand has to be.")]
        public float reach = 0.1f;
        [Tooltip("How far a hand may move away while it holds a button or a slider.")]
        public float holdReach = 0.2f;
        [Tooltip("How deep a hand may be inside a button. Deeper, it is behind it.")]
        public float maximumDepth = 0.05f;

        private const float SearchInterval = 0.05f;
        private const int None = -1;
        private VRCPlayerApi player;
        // All controls in one row: first the buttons, then the sliders, then the objects.
        private GameObject[] controls;
        private int firstObject;
        private Renderer[] outlines;
        private RectTransform[] areas;
        private float nextSearch;
        private int searchingHand;
        // One entry per hand.
        private int[] nearest = { None, None };
        private int[] held = { None, None };

        public void Start()
        {
            player = Networking.LocalPlayer;
            if (player == null || !player.IsUserInVR())
            {
                gameObject.SetActive(false);
                return;
            }
            foreach (RectTransform panel in panels) panel.GetComponent<Collider>().enabled = false;
            foreach (UdonBehaviour target in objects) target.GetComponent<Collider>().enabled = false;
            ListControls();
        }

        private void ListControls()
        {
            firstObject = buttons.Length + sliders.Length;
            controls = new GameObject[firstObject + objects.Length];
            for (int i = 0; i < buttons.Length; i++) controls[i] = buttons[i].gameObject;
            for (int i = 0; i < sliders.Length; i++) controls[buttons.Length + i] = sliders[i].gameObject;
            for (int i = 0; i < objects.Length; i++) controls[firstObject + i] = objects[i].gameObject;

            outlines = new Renderer[controls.Length];
            areas = new RectTransform[controls.Length];
            for (int i = 0; i < controls.Length; i++)
            {
                outlines[i] = controls[i].GetComponentInChildren<Renderer>(true);
                areas[i] = controls[i].GetComponent<RectTransform>();
            }
        }

        #region Finding what is close to a hand
        /// <summary>Runs after the avatars have moved, so that the hand is where the player sees it.</summary>
        public override void PostLateUpdate()
        {
            if (controls == null) return;
            UpdateHeld(0);
            UpdateHeld(1);
            if (Time.time < nextSearch) return;
            nextSearch = Time.time + SearchInterval;
            // One hand at a time, so that no frame has to do everything.
            searchingHand = 1 - searchingHand;
            if (held[searchingHand] == None) SetNearest(searchingHand, FindNearest(searchingHand));
        }

        private int FindNearest(int hand)
        {
            if (IsCarrying(hand)) return None;
            Vector3 point = GetHandPoint(hand);
            int found = None;
            float shortest = reach;
            for (int i = 0; i < controls.Length; i++)
            {
                if (!CanUse(i)) continue;
                float distance = GetDistance(i, point);
                if (distance > shortest || IsOnWrist(i, hand)) continue;
                shortest = distance;
                found = i;
            }
            return found;
        }

        /// <summary>
        /// A point half a hand in front of the knuckles. That is about where the index finger points, but
        /// it stays still while the finger pulls the trigger.
        /// </summary>
        private Vector3 GetHandPoint(int hand)
        {
            bool left = hand == 0;
            Vector3 wrist = player.GetBonePosition(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 knuckle = player.GetBonePosition(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            if (wrist != Vector3.zero && knuckle != Vector3.zero) return knuckle + (knuckle - wrist) * 0.5f;
            // This avatar has no fingers.
            return player.GetTrackingData(left
                ? VRCPlayerApi.TrackingDataType.LeftHand
                : VRCPlayerApi.TrackingDataType.RightHand).position;
        }

        private VRC_Pickup.PickupHand GetPickupHand(int hand)
        {
            return hand == 0 ? VRC_Pickup.PickupHand.Left : VRC_Pickup.PickupHand.Right;
        }

        private bool IsCarrying(int hand) { return player.GetPickupInHand(GetPickupHand(hand)) != null; }

        private bool CanUse(int control)
        {
            if (!controls[control].activeInHierarchy) return false;
            if (control >= firstObject) return !objects[control - firstObject].DisableInteractive;
            return IsSlider(control) ? sliders[control - buttons.Length].interactable : buttons[control].interactable;
        }

        /// <summary>
        /// How far the hand is from a control. The way beside a button counts twice, so that the button
        /// straight in front of the hand wins over one that stands closer, but next to it.
        /// </summary>
        private float GetDistance(int control, Vector3 point)
        {
            if (control >= firstObject) return Vector3.Distance(outlines[control].bounds.ClosestPoint(point), point);

            RectTransform area = areas[control];
            Vector3 local = area.InverseTransformPoint(point);
            float scale = area.lossyScale.x;
            if (local.z * scale > maximumDepth) return Mathf.Infinity;
            Vector2 size = area.sizeDelta;
            float besideX = Mathf.Max(0f, Mathf.Abs(local.x) - size.x * 0.5f);
            float besideY = Mathf.Max(0f, Mathf.Abs(local.y) - size.y * 0.5f);
            return new Vector3(besideX * 2f, besideY * 2f, local.z).magnitude * scale;
        }

        private bool IsOnWrist(int control, int hand)
        {
            return view != null && view.IsWornOn(GetPickupHand(hand)) && controls[control].transform.IsChildOf(view.face);
        }

        private void SetNearest(int hand, int control)
        {
            int before = nearest[hand];
            if (before == control) return;
            nearest[hand] = control;
            if (before != None && before != nearest[1 - hand]) InputManager.EnableObjectHighlight(outlines[before], false);
            if (control != None) InputManager.EnableObjectHighlight(outlines[control], true);
        }
        #endregion

        #region Using it
        /// <summary>VRChat calls this when the player pulls a trigger or lets go of it.</summary>
        public override void InputUse(bool pulled, UdonInputEventArgs args)
        {
            if (controls == null) return;
            int hand = args.handType == HandType.LEFT ? 0 : 1;
            Release(hand);
            if (!pulled) return;

            int control = FindNearest(hand);
            SetNearest(hand, control);
            if (control == None) return;
            player.PlayHapticEventInHand(GetPickupHand(hand), 0.05f, 0.5f, 0.5f);
            clickSound.Play();
            Use(hand, control);
        }

        private void Use(int hand, int control)
        {
            if (control >= firstObject)
            {
                objects[control - firstObject].SendCustomEvent("_interact");
                return;
            }
            if (IsSlider(control) || releaseEvents[control] != "") held[hand] = control;
            if (!IsSlider(control)) targets[control].SendCustomEvent(pressEvents[control]);
        }

        private bool IsSlider(int control) { return control >= buttons.Length && control < firstObject; }

        private void UpdateHeld(int hand)
        {
            int control = held[hand];
            if (control == None) return;
            Vector3 point = GetHandPoint(hand);
            if (IsCarrying(hand) || !CanUse(control) || GetDistance(control, point) > holdReach)
            {
                Release(hand);
                return;
            }
            if (IsSlider(control)) MoveSlider(control, point);
        }

        private void Release(int hand)
        {
            int control = held[hand];
            if (control == None) return;
            held[hand] = None;
            if (!IsSlider(control)) targets[control].SendCustomEvent(releaseEvents[control]);
        }

        private void MoveSlider(int control, Vector3 point)
        {
            RectTransform area = areas[control];
            float position = Mathf.Clamp01(area.InverseTransformPoint(point).x / area.sizeDelta.x + 0.5f);
            Slider slider = sliders[control - buttons.Length];
            slider.value = Mathf.Lerp(slider.minValue, slider.maxValue, position);
        }
        #endregion
    }
}
