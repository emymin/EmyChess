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
        [Tooltip("The view itself: the object that is opened, grabbed and resized.")]
        public VRC_Pickup view;
        [Tooltip("The part that turns around, so that the view can be read from both sides.")]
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
        public Color lightLastMove = new Color(0.965f, 0.902f, 0.420f, 1f);
        public Color darkLastMove = new Color(0.765f, 0.722f, 0.275f, 1f);

        [Header("Size, as a multiple of the size it opens with")]
        public float minimumSize = 0.15f;
        public float maximumSize = 2f;
        [Tooltip("How much one press of + enlarges the view.")]
        public float sizeStep = 1.25f;

        [Header("Wrist")]
        [Tooltip("The view stays on the wrist when it is let go within this distance of it, in metres.")]
        public float wristDistance = 0.1f;

        private const float RefreshInterval = 0.25f;
        private string[] spriteTypes = { "pawn", "knight", "bishop", "rook", "queen", "king" };
        private Vector3 openPosition;
        private float size = 1f;
        private float nextRefresh;
        private bool open;
        private bool blackAtBottom;
        private bool turnedAround;
        private bool held;
        private bool nearWrist;
        private bool worn;
        private VRCPlayerApi.TrackingDataType wrist;
        private Vector3 wornPosition;
        private Quaternion wornRotation;

        public void Start()
        {
            openPosition = view.transform.localPosition;
            view.gameObject.SetActive(false);
            wristHint.text = "";
        }

        [PublicAPI] public void _Toggle()
        {
            open = !open;
            if (view.IsHeld) view.Drop();
            held = worn = false;
            wristHint.text = "";
            view.gameObject.SetActive(open);
            openButtonLabel.text = open ? "Close 2D View" : "2D View";
            if (!open) return;

            // It always opens at its place beside the table, facing whoever opened it.
            view.transform.localPosition = openPosition;
            view.transform.rotation = Quaternion.LookRotation(view.transform.position - HeadPosition());
            RefreshBoard();
        }

        [PublicAPI] public void _Larger() { Resize(size * sizeStep); }
        [PublicAPI] public void _Smaller() { Resize(size / sizeStep); }

        private void Resize(float newSize)
        {
            size = Mathf.Clamp(newSize, minimumSize, maximumSize);
            view.transform.localScale = Vector3.one * size;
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

        private void RefreshBoard()
        {
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    int index = x * 8 + y;
                    bool lastMove = chessManager.hasLastMove &&
                                    (index == chessManager.lastMoveFrom || index == chessManager.lastMoveTo);
                    bool light = ((x + y) & 1) != 0;
                    Color color = light ? (lastMove ? lightLastMove : lightSquare) : (lastMove ? darkLastMove : darkSquare);
                    Sprite sprite = SpriteOf(chessManager.board.GetPiece(x, y));

                    // Changing an image redraws the whole canvas, so only touch what is different.
                    int shownAt = blackAtBottom ? 63 - index : index;
                    Image square = squares[shownAt];
                    if (square.color != color) square.color = color;
                    Image piece = pieces[shownAt];
                    if (piece.sprite != sprite) piece.sprite = sprite;
                    if (piece.enabled != (sprite != null)) piece.enabled = sprite != null;
                }
            }
            for (int i = 0; i < 8; i++)
            {
                fileLabels[i].text = "abcdefgh".Substring(blackAtBottom ? 7 - i : i, 1);
                rankLabels[i].text = (blackAtBottom ? i + 1 : 8 - i).ToString();
            }
        }

        private Sprite SpriteOf(Piece piece)
        {
            if (piece == null) return null;
            Sprite[] sprites = piece.white ? whiteSprites : blackSprites;
            for (int i = 0; i < spriteTypes.Length; i++)
            {
                if (spriteTypes[i] == piece.type) return sprites[i];
            }
            return null;
        }

        /// <summary>Runs after the avatars have moved, so that a worn view does not lag behind the arm.</summary>
        public override void PostLateUpdate()
        {
            if (!open) return;
            if (view.IsHeld) WhileHeld();
            else if (held) LetGo();
            else if (worn) FollowWrist();
            FaceViewer();
        }

        private void WhileHeld()
        {
            held = true;
            worn = false;
            if (!Networking.LocalPlayer.IsUserInVR()) return;

            // It can only go on the arm that is not holding it.
            wrist = view.currentHand == VRC_Pickup.PickupHand.Left
                ? VRCPlayerApi.TrackingDataType.RightHand
                : VRCPlayerApi.TrackingDataType.LeftHand;
            Vector3 wristPosition = Networking.LocalPlayer.GetTrackingData(wrist).position;
            Vector3 nearestPoint = view.GetComponent<Collider>().ClosestPoint(wristPosition);
            nearWrist = Vector3.Distance(nearestPoint, wristPosition) <= wristDistance;
            wristHint.text = nearWrist ? "Let go to wear it" : "Hold it to your other wrist to wear it";
        }

        private void LetGo()
        {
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
            if (behind == turnedAround) return;
            turnedAround = behind;
            face.localRotation = Quaternion.Euler(0f, behind ? 180f : 0f, 0f);
        }

        private Vector3 HeadPosition()
        {
            return Networking.LocalPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        }
    }
}
