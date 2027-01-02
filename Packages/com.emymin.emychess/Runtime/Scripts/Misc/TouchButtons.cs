using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

namespace Emychess.Misc
{
    /// <summary>
    /// Lets VR players press buttons with their index finger instead of the laser pointer.
    /// Desktop players keep using the mouse.
    /// </summary>
    /// <remarks>
    /// A button is pressed when the fingertip passes through its surface from the front. Nothing happens
    /// from behind, from the side, or while that hand carries something.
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
        [Tooltip("Sent when the finger leaves the button again. Empty for a button that is not held.")]
        public string[] releaseEvents;

        [Header("Sliders, moved with the finger on them")]
        public Slider[] sliders;

        [Tooltip("Objects with an Interact event. Touching one from any side does the same as clicking it.")]
        public UdonBehaviour[] objects;

        [Header("Distances in metres")]
        [Tooltip("How far in front of its surface a button already reacts.")]
        public float pressDistance = 0.01f;
        [Tooltip("How far the finger has to move away before the button can be pressed again.")]
        public float releaseDistance = 0.02f;
        [Tooltip("How far the finger may sink into a button that is held.")]
        public float maximumDepth = 0.15f;
        [Tooltip("How far beside a slider the finger still catches it.")]
        public float sliderMargin = 0.01f;

        // Only what is this close to a finger gets checked in every frame, and this is how often the rest is looked through.
        private const float NearDistance = 0.3f;
        private const float SearchInterval = 0.1f;
        private const int Hands = 2;
        private const int None = -1;
        private VRCPlayerApi player;
        private Renderer[] objectRenderers;
        // One entry per hand and panel or object: the finger is where a press can start.
        private bool[] inFront;
        private bool[] outside;
        private int[] nearPanels;
        private int[] nearObjects;
        private int nearPanelCount;
        private int nearObjectCount;
        private float nextSearch;
        private int[] heldButton = { None, None };
        private int[] heldSlider = { None, None };

        public void Start()
        {
            player = Networking.LocalPlayer;
            if (player == null || !player.IsUserInVR())
            {
                gameObject.SetActive(false);
                return;
            }

            inFront = new bool[Hands * panels.Length];
            outside = new bool[Hands * objects.Length];
            nearPanels = new int[panels.Length];
            nearObjects = new int[objects.Length];
            objectRenderers = new Renderer[objects.Length];
            for (int i = 0; i < panels.Length; i++) panels[i].GetComponent<Collider>().enabled = false;
            for (int i = 0; i < objects.Length; i++)
            {
                objects[i].GetComponent<Collider>().enabled = false;
                objectRenderers[i] = objects[i].GetComponent<Renderer>();
            }
        }

        /// <summary>Runs after the avatars have moved, so that the finger is where the player sees it.</summary>
        public override void PostLateUpdate()
        {
            bool search = Time.time >= nextSearch;
            if (!search && nearPanelCount == 0 && nearObjectCount == 0) return;

            Vector3 left = Fingertip(true);
            Vector3 right = Fingertip(false);
            if (search) FindNearby(left, right);
            UpdateHand(0, left);
            UpdateHand(1, right);
        }

        private void FindNearby(Vector3 left, Vector3 right)
        {
            nextSearch = Time.time + SearchInterval;
            nearPanelCount = 0;
            for (int i = 0; i < panels.Length; i++)
            {
                RectTransform panel = panels[i];
                float radius = panel.sizeDelta.magnitude * panel.lossyScale.z * 0.5f;
                if (IsNear(panel, radius, left, right))
                {
                    nearPanels[nearPanelCount] = i;
                    nearPanelCount++;
                    continue;
                }
                inFront[i] = false;
                inFront[panels.Length + i] = false;
            }
            nearObjectCount = 0;
            for (int i = 0; i < objects.Length; i++)
            {
                if (IsNear(objects[i].transform, 0f, left, right))
                {
                    nearObjects[nearObjectCount] = i;
                    nearObjectCount++;
                    continue;
                }
                outside[i] = false;
                outside[objects.Length + i] = false;
            }
        }

        private bool IsNear(Transform target, float radius, Vector3 left, Vector3 right)
        {
            if (!target.gameObject.activeInHierarchy) return false;
            Vector3 position = target.position;
            return Mathf.Min(Vector3.Distance(position, left), Vector3.Distance(position, right)) <= radius + NearDistance;
        }

        private void UpdateHand(int hand, Vector3 finger)
        {
            bool free = player.GetPickupInHand(PickupHand(hand)) == null;
            UpdateHeld(hand, finger, free);
            for (int i = 0; i < nearPanelCount; i++) CheckPanel(hand, finger, free, nearPanels[i]);
            for (int i = 0; i < nearObjectCount; i++) CheckObject(hand, finger, free, nearObjects[i]);
        }

        private Vector3 Fingertip(bool left)
        {
            Vector3 lastJoint = player.GetBonePosition(left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
            Vector3 jointBefore = player.GetBonePosition(left ? HumanBodyBones.LeftIndexIntermediate : HumanBodyBones.RightIndexIntermediate);
            if (lastJoint == Vector3.zero || jointBefore == Vector3.zero)
            {
                // An avatar without fingers touches with its hand.
                return player.GetTrackingData(left
                    ? VRCPlayerApi.TrackingDataType.LeftHand
                    : VRCPlayerApi.TrackingDataType.RightHand).position;
            }
            // Avatars have no bone at the tip, which is about as far from the last joint as the joint before it.
            return lastJoint + (lastJoint - jointBefore);
        }

        private VRC_Pickup.PickupHand PickupHand(int hand)
        {
            return hand == 0 ? VRC_Pickup.PickupHand.Left : VRC_Pickup.PickupHand.Right;
        }

        private void UpdateHeld(int hand, Vector3 finger, bool free)
        {
            int button = heldButton[hand];
            if (button != None && !(free && CanPress(buttons[button]) && IsOn(ButtonArea(button), finger, 0f)))
            {
                heldButton[hand] = None;
                targets[button].SendCustomEvent(releaseEvents[button]);
            }

            int slider = heldSlider[hand];
            if (slider == None) return;
            if (free && CanPress(sliders[slider]) && IsOn(SliderArea(slider), finger, sliderMargin)) MoveSlider(slider, finger);
            else heldSlider[hand] = None;
        }

        private void CheckPanel(int hand, Vector3 finger, bool free, int i)
        {
            int entry = hand * panels.Length + i;
            RectTransform panel = panels[i];
            if (!panel.gameObject.activeInHierarchy)
            {
                inFront[entry] = false;
                return;
            }

            float depth = Depth(panel, finger);
            if (depth < -releaseDistance) inFront[entry] = true;
            if (depth < -pressDistance || !inFront[entry]) return;

            // The finger has just passed through the surface.
            inFront[entry] = false;
            if (free && IsOn(panel, finger, 0f)) Press(hand, finger, panel);
        }

        private void Press(int hand, Vector3 finger, Transform panel)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (!buttons[i].transform.IsChildOf(panel) || !CanPress(buttons[i]) || !IsOn(ButtonArea(i), finger, 0f)) continue;
                if (releaseEvents[i] != "") heldButton[hand] = i;
                Pulse(hand);
                targets[i].SendCustomEvent(pressEvents[i]);
                return;
            }
            for (int i = 0; i < sliders.Length; i++)
            {
                if (!sliders[i].transform.IsChildOf(panel) || !CanPress(sliders[i]) || !IsOn(SliderArea(i), finger, sliderMargin)) continue;
                heldSlider[hand] = i;
                Pulse(hand);
                MoveSlider(i, finger);
                return;
            }
        }

        private void CheckObject(int hand, Vector3 finger, bool free, int i)
        {
            int entry = hand * objects.Length + i;
            bool active = objects[i].gameObject.activeInHierarchy;
            if (!active || !objectRenderers[i].bounds.Contains(finger))
            {
                outside[entry] = active;
                return;
            }
            if (!outside[entry]) return;

            outside[entry] = false;
            if (!free || objects[i].DisableInteractive) return;
            Pulse(hand);
            objects[i].SendCustomEvent("_interact");
        }

        private RectTransform ButtonArea(int i) { return buttons[i].GetComponent<RectTransform>(); }

        private RectTransform SliderArea(int i) { return sliders[i].GetComponent<RectTransform>(); }

        private bool CanPress(Selectable control)
        {
            return control.interactable && control.gameObject.activeInHierarchy;
        }

        /// <summary>How far the finger is behind the surface. Negative in front of it, where it can be read.</summary>
        private float Depth(RectTransform area, Vector3 finger)
        {
            return area.InverseTransformPoint(finger).z * area.lossyScale.z;
        }

        private bool IsOn(RectTransform area, Vector3 finger, float margin)
        {
            Vector3 point = area.InverseTransformPoint(finger);
            Vector2 size = area.sizeDelta;
            float scale = area.lossyScale.z;
            float depth = point.z * scale;
            return depth >= -releaseDistance && depth <= maximumDepth
                && Mathf.Abs(point.x) * scale <= size.x * 0.5f * scale + margin
                && Mathf.Abs(point.y) * scale <= size.y * 0.5f * scale + margin;
        }

        private void MoveSlider(int i, Vector3 finger)
        {
            RectTransform area = SliderArea(i);
            float position = Mathf.Clamp01(area.InverseTransformPoint(finger).x / area.sizeDelta.x + 0.5f);
            Slider slider = sliders[i];
            slider.value = slider.minValue + (slider.maxValue - slider.minValue) * position;
        }

        private void Pulse(int hand)
        {
            player.PlayHapticEventInHand(PickupHand(hand), 0.05f, 0.5f, 0.5f);
        }
    }
}
