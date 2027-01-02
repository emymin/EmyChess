using JetBrains.Annotations;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// The flat copy of the board that each player opens for themselves with "2D View". It can be
    /// carried, resized and worn on a wrist. Other players do not see it.
    /// </summary>
    /// <remarks>
    /// This behaviour sits on the parent of the view, which stays active while the view itself is closed.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class BoardView2D : UdonSharpBehaviour
    {
        public ChessManager chessManager;
        [Tooltip("The part that is grabbed. It has no picture of its own.")]
        public VRC_Pickup view;
        [Tooltip("The part that is seen. It follows the grabbed part and turns to the viewer, but is not its child: VRChat highlights whatever can be grabbed with all its children, and that would cover the picture.")]
        public Transform face;
        public Text openButtonLabel;
        [Tooltip("Tells a VR player who holds the view how to wear it.")]
        public Text wristHint;

        [Header("Squares and pieces: a1, a2 ... a8, b1 ... h8, seen from White")]
        public Image[] squares;
        public Image[] pieces;
        [Tooltip("Left to right.")]
        public Text[] fileLabels;
        [Tooltip("Top to bottom.")]
        public Text[] rankLabels;
        [Header("Pawn, knight, bishop, rook, queen, king")]
        public Sprite[] whiteSprites;
        public Sprite[] blackSprites;
        public Color lightSquare = new Color(0.933f, 0.933f, 0.824f, 1f);
        public Color darkSquare = new Color(0.463f, 0.588f, 0.337f, 1f);
        public Color lightLastMove = new Color(0.969f, 0.969f, 0.514f, 1f);
        public Color darkLastMove = new Color(0.733f, 0.796f, 0.271f, 1f);

        [Header("Size, as a multiple of the size it opens with")]
        public float minimumSize = 0.15f;
        public float maximumSize = 2f;
        [Tooltip("How much one press of + enlarges the view.")]
        public float sizeStep = 1.25f;

        [Header("VR hands")]
        [Tooltip("In VR the view can only be grabbed by a hand within this distance of it, in metres.")]
        public float grabDistance = 0.05f;
        [Tooltip("The view stays on the wrist when it is let go within this distance of it, in metres.")]
        public float wristDistance = 0.1f;

        private const float RefreshInterval = 0.25f;
        /// <summary>The letters of the pieces in the order of the sprites.</summary>
        private const string SpriteLetters = "PNBRQK";
        private Vector3 openPosition;
        private float size = 1f;
        private float nextRefresh;
        private string shownPosition = "";
        private Collider viewCollider;
        private bool open;
        private bool blackAtBottom;
        private bool held;
        private bool nearWrist;
        private bool worn;
        private VRCPlayerApi.TrackingDataType wrist;
        private Vector3 wornPosition;
        private Quaternion wornRotation;

        public void Start()
        {
            openPosition = view.transform.localPosition;
            viewCollider = view.GetComponent<Collider>();
            // In VR a hand has to be at the view, so no grab beam reaches for it. On desktop the mouse takes it from the seat.
            if (Networking.LocalPlayer.IsUserInVR()) view.proximity = grabDistance;
            view.gameObject.SetActive(false);
            face.gameObject.SetActive(false);
            wristHint.text = "";
        }

        [PublicAPI] public void _Toggle()
        {
            open = !open;
            if (view.IsHeld) view.Drop();
            ResetView();
            view.gameObject.SetActive(open);
            face.gameObject.SetActive(open);
            openButtonLabel.text = open ? "Close 2D View" : "2D View";
            if (open) RefreshBoard();
        }

        /// <summary>Back to its place beside the table, facing the player, in its first size and with White at the bottom.</summary>
        private void ResetView()
        {
            held = worn = nearWrist = blackAtBottom = false;
            wristHint.text = "";
            Resize(1f);
            view.transform.localPosition = openPosition;
            view.transform.rotation = Quaternion.LookRotation(view.transform.position - HeadPosition());
            FaceViewer();
        }

        [PublicAPI] public void _Larger() { Resize(size * sizeStep); }
        [PublicAPI] public void _Smaller() { Resize(size / sizeStep); }

        private void Resize(float newSize)
        {
            size = Mathf.Clamp(newSize, minimumSize, maximumSize);
            view.transform.localScale = Vector3.one * size;
            face.localScale = Vector3.one * size;
        }

        [PublicAPI] public void _Flip()
        {
            blackAtBottom = !blackAtBottom;
            RefreshBoard();
        }

        public void Update()
        {
            if (!open || Time.time < nextRefresh) return;
            nextRefresh = Time.time + RefreshInterval;
            RefreshBoard();
        }

        /// <summary>The side the player chose with Flip. While puzzles are solved it is always the side of the solver.</summary>
        private bool IsBlackAtBottom()
        {
            return chessManager.puzzles && chessManager.inProgress ? !chessManager.solverPlaysWhite : blackAtBottom;
        }

        private void LabelSquares()
        {
            bool turned = IsBlackAtBottom();
            for (int i = 0; i < 8; i++)
            {
                fileLabels[i].text = Notation.GetFileLetter(turned ? 7 - i : i);
                rankLabels[i].text = (turned ? i + 1 : 8 - i).ToString();
            }
        }

        /// <summary>Draws the position of the table, if it is not the one that is shown already.</summary>
        private void RefreshBoard()
        {
            string lastMove = chessManager.hasLastMove ? chessManager.lastMoveFrom + "-" + chessManager.lastMoveTo : "";
            bool turned = IsBlackAtBottom();
            string position = chessManager.syncedFen + lastMove + turned;
            if (position == shownPosition || chessManager.syncedFen == "") return;
            shownPosition = position;
            LabelSquares();

            string placement = Notation.ExpandPlacement(chessManager.syncedFen);
            for (int index = 0; index < squares.Length; index++)
            {
                int x = index / 8;
                int y = index % 8;
                int shownAt = turned ? 63 - index : index;
                bool marked = chessManager.hasLastMove && (index == chessManager.lastMoveFrom || index == chessManager.lastMoveTo);
                ShowSquare(squares[shownAt], GetSquareColor((x + y) % 2 != 0, marked));
                ShowPiece(pieces[shownAt], placement.Substring(Notation.GetPlacementIndex(x, y), 1));
            }
        }

        private Color GetSquareColor(bool light, bool marked)
        {
            if (light) return marked ? lightLastMove : lightSquare;
            return marked ? darkLastMove : darkSquare;
        }

        // Changing an image redraws the whole canvas, so only what is different gets touched.
        private void ShowSquare(Image square, Color color)
        {
            if (square.color != color) square.color = color;
        }

        private void ShowPiece(Image image, string symbol)
        {
            string letter = symbol.ToUpper();
            int type = SpriteLetters.IndexOf(letter);
            Sprite[] sprites = symbol == letter ? whiteSprites : blackSprites;
            Sprite sprite = type < 0 ? null : sprites[type];
            if (image.sprite == sprite) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        /// <summary>Runs after the avatars have moved, so that a worn view does not lag behind the arm.</summary>
        public override void PostLateUpdate()
        {
            if (!open) return;
            if (view.IsHeld) WhileHeld();
            else WhileFree();
            FaceViewer();
        }

        private void WhileFree()
        {
            if (held) LetGo();
            if (worn) FollowWrist();
            view.pickupable = CanBeGrabbed();
        }

        private bool CanBeGrabbed()
        {
            if (!Networking.LocalPlayer.IsUserInVR()) return true;
            // The arm that wears the view always touches it, so that hand cannot take it off.
            return IsNear(VRCPlayerApi.TrackingDataType.LeftHand) || IsNear(VRCPlayerApi.TrackingDataType.RightHand);
        }

        /// <summary>Whether the view sits on the wrist of this hand.</summary>
        public bool IsWornOn(VRC_Pickup.PickupHand hand)
        {
            return worn && (wrist == VRCPlayerApi.TrackingDataType.LeftHand) == (hand == VRC_Pickup.PickupHand.Left);
        }

        private bool IsNear(VRCPlayerApi.TrackingDataType hand)
        {
            return !(worn && hand == wrist) && DistanceTo(hand) <= grabDistance;
        }

        private float DistanceTo(VRCPlayerApi.TrackingDataType hand)
        {
            Vector3 position = Networking.LocalPlayer.GetTrackingData(hand).position;
            return Vector3.Distance(viewCollider.ClosestPoint(position), position);
        }

        private void WhileHeld()
        {
            if (!held) chessManager.board.clickSound.Play();
            held = true;
            worn = false;
            if (!Networking.LocalPlayer.IsUserInVR()) return;

            // It can only go on the arm that is not holding it.
            wrist = view.currentHand == VRC_Pickup.PickupHand.Left
                ? VRCPlayerApi.TrackingDataType.RightHand
                : VRCPlayerApi.TrackingDataType.LeftHand;
            nearWrist = DistanceTo(wrist) <= wristDistance;
            wristHint.text = nearWrist ? "Let go to wear it" : "Hold it to your other wrist to wear it";
        }

        private void LetGo()
        {
            chessManager.board.clickSound.Play();
            held = false;
            worn = nearWrist;
            nearWrist = false;
            wristHint.text = "";
            if (!worn) return;

            // Keep it the way the player placed it on the arm.
            VRCPlayerApi.TrackingData arm = Networking.LocalPlayer.GetTrackingData(wrist);
            Quaternion toArm = Quaternion.Inverse(arm.rotation);
            wornPosition = toArm * (view.transform.position - arm.position);
            wornRotation = toArm * view.transform.rotation;
        }

        private void FollowWrist()
        {
            VRCPlayerApi.TrackingData arm = Networking.LocalPlayer.GetTrackingData(wrist);
            view.transform.SetPositionAndRotation(arm.position + arm.rotation * wornPosition, arm.rotation * wornRotation);
        }

        private void FaceViewer()
        {
            bool behind = Vector3.Dot(view.transform.forward, view.transform.position - HeadPosition()) < 0f;
            face.SetPositionAndRotation(view.transform.position,
                view.transform.rotation * Quaternion.Euler(0f, behind ? 180f : 0f, 0f));
        }

        private Vector3 HeadPosition()
        {
            return Networking.LocalPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        }
    }
}
