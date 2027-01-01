
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;
using VRC.Udon;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;
using Emychess.Misc;
using Emychess.Interactions;
using JetBrains.Annotations;

namespace Emychess
{
    /// <summary>
    /// Manages game flow and UI
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class ChessManager : UdonSharpBehaviour
    {
        public Board board;
        public Timer timer;
        public PromotionPicker picker;

        /// <summary>
        /// An object of which its ownership represents the white player
        /// </summary>
        public PlayerHolder whitePlayerHolder;
        [UdonSynced][HideInInspector]
        public bool isWhiteRegistered;
        [UdonSynced][HideInInspector]
        public int whitePlayerId = -1;
        [UdonSynced][HideInInspector]
        public int whiteSeatRequestNonce;
        /// <summary>
        /// An object of which its ownership represents the black player
        /// </summary>
        public PlayerHolder blackPlayerHolder;
        [UdonSynced][HideInInspector]
        public bool isBlackRegistered;
        [UdonSynced][HideInInspector]
        public int blackPlayerId = -1;
        [UdonSynced][HideInInspector]
        public int blackSeatRequestNonce;
        [UdonSynced][HideInInspector]
        public bool inProgress;
        [UdonSynced][HideInInspector]
        public bool currentSide;
        [UdonSynced][HideInInspector]
        public bool anarchy;
        [UdonSynced] [HideInInspector]
        public byte whiteScore;
        [UdonSynced] [HideInInspector]
        public byte blackScore;
        /// <summary>0: no offer, 1: white offered, 2: black offered.</summary>
        [UdonSynced][HideInInspector]
        public byte drawOfferSide;

        /// <summary>
        /// Last completed move, encoded as board indices so late joiners receive
        /// the same board highlight without syncing another object.
        /// </summary>
        [UdonSynced][HideInInspector]
        public bool hasLastMove;
        [UdonSynced][HideInInspector]
        public byte lastMoveFrom;
        [UdonSynced][HideInInspector]
        public byte lastMoveTo;

        [Header("Network snapshot / PGN")]
        [UdonSynced][HideInInspector] public string syncedFen = "";
        [UdonSynced][HideInInspector] public string pgnMoveText = "";
        [UdonSynced][HideInInspector] public string pgnResult = "*";
        [UdonSynced][HideInInspector] public string pgnWhiteName = "";
        [UdonSynced][HideInInspector] public string pgnBlackName = "";
        [UdonSynced][HideInInspector] public int replayPly;
        [UdonSynced][HideInInspector] public int replayPlyCount;
        [UdonSynced][HideInInspector] public string replayFenHistory = "";
        [UdonSynced][HideInInspector] public string replayMoveHistory = "";
        [UdonSynced][HideInInspector] public string replayClockHistory = "";
        [UdonSynced][HideInInspector] public string whiteGraveyard = "";
        [UdonSynced][HideInInspector] public string blackGraveyard = "";
        [UdonSynced][HideInInspector] public int boardRevision;
        [UdonSynced][HideInInspector] public bool boardInitialized;
        [HideInInspector] public float boardScale = 1f;

        [Header("Player edges: element 0 is White, element 1 is Black")]
        public Text[] seatNames;
        public Text[] seatStatuses;
        public GameObject[] joinButtons;
        public GameObject[] startButtons;
        public GameObject[] leaveButtons;
        public GameObject[] drawButtons;
        public Text[] drawButtonLabels;
        public GameObject[] resignButtons;
        public GameObject[] rematchButtons;
        public GameObject[] endGameButtons;
        public GameObject[] drawPrompts;
        public Text[] drawPromptLabels;

        [Header("Game modes, across the middle of the board until the game starts")]
        public GameObject setupPanel;
        public GameObject standardModeMarker;
        public GameObject chess960Marker;
        public GameObject freePlacementMarker;

        [Header("Clock side: one page of the floating screen shows at a time")]
        [Tooltip("Buttons that change the time and the increment.")]
        public GameObject clockSetupButtons;
        public Text gameModeLabel;
        public GameObject clearBoardPanel;
        public GameObject restartButton;
        public Text restartLabel;

        [Header("Replay and PGN page")]
        public GameObject replayPanel;
        public Text replayStatusText;
        public Slider replaySlider;
        public Button replayFirstButton;
        public Button replayPreviousButton;
        public Button replayNextButton;
        public Button replayLastButton;
        public GameObject pgnPanel;
        [Tooltip("Import box and button, shown while a PGN can be loaded.")]
        public GameObject pgnImportControls;
        [Tooltip("Shown in their place while it cannot.")]
        public GameObject pgnImportClosed;
        public InputField pgnInputField;
        public InputField pgnOutputField;
        public Text pgnOutputText;
        [Tooltip("Messages for the player, such as why a PGN could not be read.")]
        public Text logText;

        [Header("Menu page")]
        public GameObject menuPanel;
        public GameObject undoButton;
        public GameObject endGameHoldButton;
        public Text endGameHoldLabel;
        public Text spectatorViewLabel;
        public Slider boardScaleSlider;
        public Text boardScaleLabel;
        public Slider spectatorScaleSlider;
        public Text spectatorScaleLabel;
        [Tooltip("Seconds Restart or End game must be held before it runs.")]
        public float destructiveActionHoldDuration = 1.25f;

        [Header("Local 2D spectator board")]
        public Image[] spectatorFrontSquares;
        public Image[] spectatorBackSquares;
        public Image[] spectatorFrontPieces;
        public Image[] spectatorBackPieces;
        public GameObject localSpectatorBoard;
        public Text spectatorFrontFlipLabel;
        public Text spectatorBackFlipLabel;
        public Text spectatorFrontWhiteName;
        public Text spectatorFrontBlackName;
        public Text spectatorBackWhiteName;
        public Text spectatorBackBlackName;
        public Image spectatorFrontEvalFill;
        public Image spectatorBackEvalFill;
        public Text spectatorFrontEvalText;
        public Text spectatorBackEvalText;
        public Text[] spectatorFrontFileLabels;
        public Text[] spectatorFrontRankLabels;
        public Text[] spectatorBackFileLabels;
        public Text[] spectatorBackRankLabels;
        public Sprite spectatorWhitePawn;
        public Sprite spectatorWhiteKnight;
        public Sprite spectatorWhiteBishop;
        public Sprite spectatorWhiteRook;
        public Sprite spectatorWhiteQueen;
        public Sprite spectatorWhiteKing;
        public Sprite spectatorBlackPawn;
        public Sprite spectatorBlackKnight;
        public Sprite spectatorBlackBishop;
        public Sprite spectatorBlackRook;
        public Sprite spectatorBlackQueen;
        public Sprite spectatorBlackKing;
        public Color spectatorLightSquare = new Color(0.933f, 0.933f, 0.824f, 1f);
        public Color spectatorDarkSquare = new Color(0.463f, 0.588f, 0.337f, 1f);
        public Color spectatorLightLastMove = new Color(0.965f, 0.902f, 0.420f, 1f);
        public Color spectatorDarkLastMove = new Color(0.765f, 0.722f, 0.275f, 1f);
        public float spectatorRefreshInterval = 0.12f;
        private float nextSpectatorRefreshTime;
        private int lastSpectatorStateHash;
        private bool spectatorStateInitialized;
        private bool spectatorBlackAtBottom;
        private bool localSpectatorVisible;
        private bool menuVisible;
        private VRC_Pickup localSpectatorPickup;

        [Tooltip("Miniature captured-piece objects. Their names must start with P, N, B, R or Q.")]
        public GameObject[] whiteGraveyardPieces;
        public GameObject[] blackGraveyardPieces;
        [Tooltip("Distance between captured pieces. They fill rows of eight.")]
        public float graveyardSpacing = 0.76f;

        [Header("Board resize")]
        [Tooltip("The playable Board transform only. The wooden setting and clock stay fixed.")]
        public Transform boardScaleRoot;
        public float minimumBoardScale = 0.6f;
        public float maximumBoardScale = 1f;

        [Header("SFX slots")]
        [Tooltip("One spatial AudioSource used for game-wide one-shot SFX.")]
        public AudioSource sfxAudioSource;
        public AudioClip gameStartSfx;
        public AudioClip checkSfx;
        public AudioClip winSfx;
        [Tooltip("Played when a game ends in checkmate. Falls back to Win SFX when empty.")]
        public AudioClip checkmateSfx;
        public AudioClip drawSfx;
        [Tooltip("Voice/SFX played when a player offers a draw. Falls back to Draw SFX when empty.")]
        public AudioClip offerDrawSfx;
        public AudioClip promotionSfx;
        public AudioClip invalidPgnSfx;

        [Header("Opening SFX Settings")]
        [UdonSynced]
        public bool enableOpeningSfx = true;

        [Header("Opening SFX - Open Games")]
        public AudioClip ruyLopezSfx;
        public AudioClip italianGameSfx;
        public AudioClip scotchGameSfx;
        public AudioClip viennaGameSfx;
        public AudioClip kingsGambitSfx;
        public AudioClip petrovsDefenseSfx;
        public AudioClip philidorDefenseSfx;
        public AudioClip bishopsOpeningSfx;
        public AudioClip ponzianiOpeningSfx;
        public AudioClip danishGambitSfx;
        public AudioClip evansGambitSfx;

        [Header("Opening SFX - Semi-Open Games")]
        public AudioClip sicilianDefenseSfx;
        public AudioClip frenchDefenseSfx;
        public AudioClip caroKannDefenseSfx;
        public AudioClip alekhinesDefenseSfx;
        public AudioClip pircDefenseSfx;
        public AudioClip modernDefenseSfx;
        public AudioClip scandinavianDefenseSfx;
        public AudioClip nimzowitschDefenseSfx;

        [Header("Opening SFX - Closed Games")]
        public AudioClip queensGambitDeclinedSfx;
        public AudioClip queensGambitAcceptedSfx;
        public AudioClip slavDefenseSfx;
        public AudioClip semiSlavDefenseSfx;
        public AudioClip londonSystemSfx;
        public AudioClip colleSystemSfx;
        public AudioClip blackmarDiemerGambitSfx;

        [Header("Opening SFX - Indian and Semi-Closed")]
        public AudioClip nimzoIndianDefenseSfx;
        public AudioClip kingsIndianDefenseSfx;
        public AudioClip grunfeldDefenseSfx;
        public AudioClip queensIndianDefenseSfx;
        public AudioClip bogoIndianDefenseSfx;
        public AudioClip benoniDefenseSfx;
        public AudioClip benkoGambitSfx;
        public AudioClip dutchDefenseSfx;
        public AudioClip trompowskyAttackSfx;

        [Header("Opening SFX - Flank Openings")]
        public AudioClip englishOpeningSfx;
        public AudioClip retiOpeningSfx;
        public AudioClip birdsOpeningSfx;
        public AudioClip larsensOpeningSfx;
        public AudioClip kingsIndianAttackSfx;
        public AudioClip sokolskyOpeningSfx;

        [Header("Opening SFX - Unorthodox")]
        public AudioClip grobsAttackSfx;
        public AudioClip borgDefenseSfx;
        public AudioClip stGeorgeDefenseSfx;
        public AudioClip owensDefenseSfx;
        public AudioClip englundGambitSfx;

        [UdonSynced][HideInInspector] public byte detectedOpeningSfxIndex;
        private byte lastPlayedOpeningSfxIndex;

        private string pendingSan = "";
        [UdonSynced][HideInInspector] public int halfmoveClock;
        [UdonSynced][HideInInspector] public int fullmoveNumber = 1;
        private bool importingPgn;
        private bool replayModeVisible;
        private int lastAppliedFromIndex;
        private int lastAppliedToIndex;
        private Transform cachedBoardScaleTarget;
        private Vector3 originalBoardLocalScale;
        private Vector3 originalBoardLocalPosition;
        private Vector3 originalBoardWorldCenter;
        private Renderer cachedBoardRenderer;
        private bool hasOriginalBoardScale;
        private bool boardScalePersistenceReady;
        private bool boardScaleChangedBeforeRestore;
        private bool serializationRetryQueued;
        private byte serializationRetryCount;
        private int appliedBoardRevision = -1;
        private bool boardIntegrityCheckQueued;
        private byte boardIntegrityPassesRemaining;
        private bool replaySnapshotRefreshQueued;
        private byte replaySnapshotRefreshPassesRemaining;
        private bool replaySerializationQueued;
        private float replaySerializationNotBefore;
        private byte pendingRegistrationSide;
        private byte registrationRequestAttempts;
        private byte destructiveHoldAction;
        private float destructiveHoldStartedAt;
        private Text destructiveHoldLabel;
        private string destructiveHoldIdleText = "";
        /// <summary>Length of the longest opening listed in <see cref="DetectOpeningSfx"/>.</summary>
        private const int LongestOpeningPlies = 8;
        private const string BoardScalePlayerDataKey = "EmyChess.BoardScale.v1";
        private const float ReplaySerializationDebounceSeconds = 0.08f;
        private const float RegistrationInitialDelaySeconds = 0.35f;
        private const float RegistrationRetryDelaySeconds = 0.75f;
        private const byte MaximumRegistrationRequestAttempts = 12;

        [Header("Local 2D viewer size")]
        [Tooltip("Local-only scale for the handheld 2D board. 20% is a readable hand-held default.")]
        public float localSpectatorScale = 0.2f;
        [Tooltip("Allows a compact wrist-sized board while keeping its controls usable.")]
        public float minimumLocalSpectatorScale = 0.08f;
        public float maximumLocalSpectatorScale = 1.4f;
        private Vector3 originalLocalSpectatorScale;
        private bool hasOriginalLocalSpectatorScale;



        
        public GameOverMessage gameOverMessage;

        [Header("Eval Bar")]
        [Tooltip("Image with type=Filled, method=Horizontal, origin=Left. 1=white, 0=black.")]
        public Image evalBarFill;
        public Text evalBarText;
        public int evalBarMaxRange = 15;
        [Tooltip("Seconds used to animate the bar to its new evaluation.")]
        public float evalBarAnimationDuration = 0.4f;

        private float evalBarAnimationStart;
        private float evalBarAnimationTarget;
        private float evalBarAnimationElapsed;
        private bool evalBarAnimationInitialized;
        private bool evalBarAnimating;

        private const string StandardStartRank = "RNBQKBNR";
        /// <summary>Chess 960 is selected: random starting positions, and the king castles by moving onto its rook.</summary>
        [UdonSynced][HideInInspector] public bool chess960;
        /// <summary>White's first rank at the start of the game, a-file first. Black mirrors it.</summary>
        [UdonSynced][HideInInspector] public string startRank = StandardStartRank;
        private bool startPositionSafetyPending;
        private int startPositionSafetyPasses;

        public GameObject anarchyControls_black;
        public GameObject anarchyControl_white;
        public UdonBehaviour endTurnButton_black;
        public UdonBehaviour endTurnButton_white;
        public PiecePlacer blackPiecePlacer;
        public PiecePlacer whitePiecePlacer;
        



        

        public void _RefreshUI()
        {
            ApplyBoardScale();
            RefreshReplayUI();
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            VRCPlayerApi currentPlayer = GetPlayer(currentSide);
            bool isPlayerWhite = (localPlayer == whitePlayer);
            bool isPlayerBlack = (localPlayer == blackPlayer);

            // Cek apakah sedang melihat history di tengah pertandingan
            bool isViewingHistory = IsReplayAnalysisActive();
            bool gameHasEnded = gameOverMessage != null && gameOverMessage.gameOverState != 0;
            bool localPlayerIsRegistered = isPlayerWhite || isPlayerBlack;
            RefreshTableUI(localPlayer, localPlayerIsRegistered, gameHasEnded, isViewingHistory);
            UpdateSpectatorPlayerLabels();

            anarchyControls_black.SetActive(anarchy && inProgress && !gameHasEnded);
            anarchyControl_white.SetActive(anarchy && inProgress && !gameHasEnded);
            endTurnButton_black.DisableInteractive = !(isPlayerBlack&&(!currentSide)&&inProgress&&!gameHasEnded&&!isViewingHistory&&!anarchy);
            endTurnButton_white.DisableInteractive = !(isPlayerWhite&&currentSide&&inProgress&&!gameHasEnded&&!isViewingHistory&&!anarchy);
            blackPiecePlacer.SetEnabled(localPlayerIsRegistered&&anarchy&&inProgress&&!gameHasEnded&&!isViewingHistory);
            blackPiecePlacer._Refresh();
            whitePiecePlacer.SetEnabled(localPlayerIsRegistered&&anarchy&&inProgress&&!gameHasEnded&&!isViewingHistory);
            whitePiecePlacer._Refresh();

            board._RefreshPositionIndicators();

            if (gameHasEnded)
                board._AllPiecesUngrabbable();
            else if (anarchy && localPlayerIsRegistered && !isViewingHistory)
                board._SetAllPiecesGrabbable(true);
            else if (isViewingHistory)
                board._SetSidePiecesGrabbable(currentSide, localPlayerIsRegistered);
            else
                board._SetPiecesGrabbable(currentPlayer, currentSide);

            RefreshGraveyardUI();

            // Update eval bar (hitung material langsung)
            _RefreshEvalBar();

        }

        private void _RefreshEvalBar()
        {
            int whiteMat = 0;
            int blackMat = 0;

            Piece[] pieces = board.GetAllPieces();
            foreach (Piece piece in pieces)
            {
                int value = GetPieceValue(piece.type);
                if (piece.white)
                    whiteMat += value;
                else
                    blackMat += value;
            }

            int eval = whiteMat - blackMat;

            // Map eval ke 0-1 fill. 0.5 = seimbang.
            float clampMax = evalBarMaxRange > 0 ? (float)evalBarMaxRange : 15f;
            float normalized = Mathf.Clamp((float)eval / clampMax, -1f, 1f);
            float fill = 0.5f + normalized * 0.5f;

            SetEvalBarTarget(fill);

            string displayValue;
            if (eval > 0) displayValue = "+" + eval;
            else if (eval < 0) displayValue = eval.ToString();
            else displayValue = "0";
            evalBarText.text = displayValue;
            if (spectatorFrontEvalText != null) spectatorFrontEvalText.text = displayValue;
            if (spectatorBackEvalText != null) spectatorBackEvalText.text = displayValue;
        }

        private void SetEvalBarTarget(float target)
        {
            target = Mathf.Clamp01(target);
            if (!evalBarAnimationInitialized)
            {
                evalBarAnimationStart = evalBarFill.fillAmount;
                evalBarAnimationTarget = evalBarAnimationStart;
                evalBarAnimationInitialized = true;
            }

            // _RefreshUI can run repeatedly without the evaluation changing.
            // Only restart the curve when there is an actual new target.
            if (Mathf.Abs(target - evalBarAnimationTarget) < 0.0001f) return;

            evalBarAnimationStart = evalBarFill.fillAmount;
            evalBarAnimationTarget = target;
            evalBarAnimationElapsed = 0f;
            evalBarAnimating = true;

            if (evalBarAnimationDuration <= 0f)
            {
                ApplyEvalBarFill(target);
                evalBarAnimating = false;
            }
        }

        private void ApplyEvalBarFill(float amount)
        {
            amount = Mathf.Clamp01(amount);
            ApplyEvalBarFillToImage(evalBarFill, amount);
            ApplyEvalBarFillToImage(spectatorFrontEvalFill, amount);
            ApplyEvalBarFillToImage(spectatorBackEvalFill, amount);
        }

        private void ApplyEvalBarFillToImage(Image fillImage, float amount)
        {
            if (fillImage == null) return;
            fillImage.fillAmount = amount;

            // White occupies the right side, black the left. Resize the solid
            // white image directly so its rounded parent mask keeps clean edges.
            RectTransform fillRect = fillImage.rectTransform;
            fillRect.anchorMin = new Vector2(1f - amount, 0f);
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }

        public void Update()
        {
            UpdateDestructiveActionHold();

            if (Time.time >= nextSpectatorRefreshTime)
            {
                // Checking a small integer hash is much cheaper than dirtying two
                // complete world-space canvases on every polling interval.
                float interval = spectatorRefreshInterval < 0.25f ? 0.25f : spectatorRefreshInterval;
                nextSpectatorRefreshTime = Time.time + interval;
                int stateHash = GetSpectatorStateHash();
                if (!spectatorStateInitialized || stateHash != lastSpectatorStateHash)
                {
                    spectatorStateInitialized = true;
                    lastSpectatorStateHash = stateHash;
                    RefreshSpectator2DBoard();
                }
            }

            if (!evalBarAnimating) return;

            evalBarAnimationElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(evalBarAnimationElapsed / evalBarAnimationDuration);

            // Cubic Bezier with control values at the start and end creates
            // a clean ease-in/ease-out motion without overshooting the score.
            float inverseT = 1f - t;
            float easedFill =
                inverseT * inverseT * inverseT * evalBarAnimationStart +
                3f * inverseT * inverseT * t * evalBarAnimationStart +
                3f * inverseT * t * t * evalBarAnimationTarget +
                t * t * t * evalBarAnimationTarget;
            ApplyEvalBarFill(easedFill);

            if (t >= 1f)
            {
                ApplyEvalBarFill(evalBarAnimationTarget);
                evalBarAnimating = false;
            }
        }

        public void RefreshSpectator2DBoard()
        {
            if (board == null || spectatorFrontPieces == null || spectatorBackPieces == null) return;

            int fromIndex = hasLastMove ? lastMoveFrom : -1;
            int toIndex = hasLastMove ? lastMoveTo : -1;
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    int sourceIndex = x * 8 + y;
                    int displayIndex = spectatorBlackAtBottom ? 63 - sourceIndex : sourceIndex;
                    bool light = ((x + y) & 1) != 0;
                    Color squareColor = light ? spectatorLightSquare : spectatorDarkSquare;
                    if (sourceIndex == fromIndex || sourceIndex == toIndex)
                        squareColor = light ? spectatorLightLastMove : spectatorDarkLastMove;

                    SetSpectatorSquareColor(spectatorFrontSquares, displayIndex, squareColor);
                    SetSpectatorSquareColor(spectatorBackSquares, displayIndex, squareColor);
                    Piece piece = board.GetPiece(x, y);
                    Sprite pieceSprite = piece == null ? null : GetSpectatorPieceSprite(piece);
                    SetSpectatorPiece(spectatorFrontPieces, displayIndex, pieceSprite);
                    SetSpectatorPiece(spectatorBackPieces, displayIndex, pieceSprite);
                }
            }
            UpdateSpectatorPlayerLabels();
            UpdateSpectatorControlLabels();
        }

        private void UpdateSpectatorPlayerLabels()
        {
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            string whiteName = whitePlayer == null ? "White" : "White  " + whitePlayer.displayName;
            string blackName = blackPlayer == null ? "Black" : "Black  " + blackPlayer.displayName;
            if (spectatorFrontWhiteName != null) spectatorFrontWhiteName.text = whiteName;
            if (spectatorFrontBlackName != null) spectatorFrontBlackName.text = blackName;
            if (spectatorBackWhiteName != null) spectatorBackWhiteName.text = whiteName;
            if (spectatorBackBlackName != null) spectatorBackBlackName.text = blackName;
            PositionSpectatorNames(spectatorFrontWhiteName, spectatorFrontBlackName);
            PositionSpectatorNames(spectatorBackWhiteName, spectatorBackBlackName);
            UpdateSpectatorCoordinates(spectatorFrontFileLabels, spectatorFrontRankLabels);
            UpdateSpectatorCoordinates(spectatorBackFileLabels, spectatorBackRankLabels);
        }

        private void PositionSpectatorNames(Text whiteName, Text blackName)
        {
            if (whiteName != null) whiteName.rectTransform.anchoredPosition = new Vector2(-245f, spectatorBlackAtBottom ? 424f : -424f);
            if (blackName != null) blackName.rectTransform.anchoredPosition = new Vector2(-245f, spectatorBlackAtBottom ? -424f : 424f);
        }

        private void UpdateSpectatorCoordinates(Text[] files, Text[] ranks)
        {
            for (int i = 0; i < 8; i++)
            {
                if (files != null && i < files.Length && files[i] != null)
                    files[i].text = "abcdefgh".Substring(spectatorBlackAtBottom ? 7 - i : i, 1);
                if (ranks != null && i < ranks.Length && ranks[i] != null)
                    ranks[i].text = spectatorBlackAtBottom ? (i + 1).ToString() : (8 - i).ToString();
            }
        }

        public void _ToggleSpectatorOrientation()
        {
            spectatorBlackAtBottom = !spectatorBlackAtBottom;
            spectatorStateInitialized = false;
            RefreshSpectator2DBoard();
        }

        public void _ToggleLocal2DView()
        {
            if (localSpectatorBoard == null) return;
            localSpectatorVisible = !localSpectatorVisible;
            localSpectatorBoard.SetActive(localSpectatorVisible);
            if (localSpectatorVisible)
            {
                ApplyLocalSpectatorScale();
                _EnableLocal2DGrab();
                ConfigureLocalSpectatorPassThrough();
                SendCustomEventDelayedFrames(nameof(_RefreshLocalSpectatorPassThrough), 1);
                SendCustomEventDelayedFrames(nameof(_RefreshLocalSpectatorPassThrough), 10);
            }
            UpdateSpectatorControlLabels();
            _RefreshUI();
        }

        public void _DisableLocal2DGrab()
        {
            CacheLocalSpectatorPickup();
            if (localSpectatorPickup != null) localSpectatorPickup.pickupable = false;
        }

        public void _EnableLocal2DGrab()
        {
            CacheLocalSpectatorPickup();
            if (localSpectatorPickup != null) localSpectatorPickup.pickupable = true;
        }

        private void CacheLocalSpectatorPickup()
        {
            if (localSpectatorPickup != null || localSpectatorBoard == null) return;
            localSpectatorPickup = (VRC_Pickup)localSpectatorBoard.GetComponent(typeof(VRC_Pickup));
        }

        private void CacheOriginalLocalSpectatorScale()
        {
            if (hasOriginalLocalSpectatorScale || localSpectatorBoard == null) return;
            originalLocalSpectatorScale = localSpectatorBoard.transform.localScale;
            hasOriginalLocalSpectatorScale = true;
        }

        private void ApplyLocalSpectatorScale()
        {
            CacheOriginalLocalSpectatorScale();
            if (!hasOriginalLocalSpectatorScale) return;
            localSpectatorScale = Mathf.Clamp(localSpectatorScale,
                minimumLocalSpectatorScale, maximumLocalSpectatorScale);
            localSpectatorBoard.transform.localScale = originalLocalSpectatorScale * localSpectatorScale;
        }

        public void SetLocalSpectatorScale(float scale)
        {
            localSpectatorScale = Mathf.Clamp(scale, minimumLocalSpectatorScale, maximumLocalSpectatorScale);
            ApplyLocalSpectatorScale();
        }

        public void _RefreshLocalSpectatorPassThrough()
        {
            if (!localSpectatorVisible || localSpectatorBoard == null) return;
            ConfigureLocalSpectatorPassThrough();
        }

        private void UpdateSpectatorControlLabels()
        {
            string flipLabel = spectatorBlackAtBottom ? "Black at bottom" : "White at bottom";
            if (spectatorFrontFlipLabel != null) spectatorFrontFlipLabel.text = flipLabel;
            if (spectatorBackFlipLabel != null) spectatorBackFlipLabel.text = flipLabel;
            spectatorViewLabel.text = localSpectatorVisible ? "Close 2D View" : "2D View";
        }

        private void ConfigureLocalSpectatorPassThrough()
        {
            if (localSpectatorBoard == null) return;
            Collider[] viewerColliders = localSpectatorBoard.GetComponentsInChildren<Collider>(true);
            Collider[] tableColliders = transform.root.GetComponentsInChildren<Collider>(true);
            for (int viewerIndex = 0; viewerIndex < viewerColliders.Length; viewerIndex++)
            {
                Collider viewerCollider = viewerColliders[viewerIndex];
                if (viewerCollider == null) continue;
                viewerCollider.isTrigger = true;
                for (int tableIndex = 0; tableIndex < tableColliders.Length; tableIndex++)
                {
                    Collider tableCollider = tableColliders[tableIndex];
                    if (tableCollider == null || tableCollider == viewerCollider) continue;
                    if (tableCollider.transform.IsChildOf(localSpectatorBoard.transform)) continue;
                    Physics.IgnoreCollision(viewerCollider, tableCollider, true);
                }
            }
        }

        private int GetSpectatorStateHash()
        {
            if (board == null || spectatorFrontPieces == null || spectatorBackPieces == null) return 0;
            int hash = hasLastMove ? 17 + lastMoveFrom * 67 + lastMoveTo * 131 : 1;
            hash = hash * 31 + (spectatorBlackAtBottom ? 1 : 0);
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 8; y++)
                {
                    Piece piece = board.GetPiece(x, y);
                    int pieceCode = 0;
                    if (piece != null)
                    {
                        pieceCode = piece.white ? 16 : 32;
                        if (piece.type == "pawn") pieceCode += 1;
                        else if (piece.type == "knight") pieceCode += 2;
                        else if (piece.type == "bishop") pieceCode += 3;
                        else if (piece.type == "rook") pieceCode += 4;
                        else if (piece.type == "queen") pieceCode += 5;
                        else if (piece.type == "king") pieceCode += 6;
                    }
                    hash = hash * 31 + pieceCode;
                }
            }
            return hash;
        }

        private void SetSpectatorSquareColor(Image[] squares, int index, Color color)
        {
            if (squares == null || index < 0 || index >= squares.Length) return;
            Image square = squares[index];
            if (square != null && square.color != color) square.color = color;
        }

        private void SetSpectatorPiece(Image[] images, int index, Sprite sprite)
        {
            if (images == null || index < 0 || index >= images.Length) return;
            Image image = images[index];
            if (image == null) return;
            if (image.sprite != sprite) image.sprite = sprite;
            bool shouldEnable = sprite != null;
            if (image.enabled != shouldEnable) image.enabled = shouldEnable;
        }

        private Sprite GetSpectatorPieceSprite(Piece piece)
        {
            if (piece.white)
            {
                if (piece.type == "pawn") return spectatorWhitePawn;
                if (piece.type == "knight") return spectatorWhiteKnight;
                if (piece.type == "bishop") return spectatorWhiteBishop;
                if (piece.type == "rook") return spectatorWhiteRook;
                if (piece.type == "queen") return spectatorWhiteQueen;
                if (piece.type == "king") return spectatorWhiteKing;
            }
            else
            {
                if (piece.type == "pawn") return spectatorBlackPawn;
                if (piece.type == "knight") return spectatorBlackKnight;
                if (piece.type == "bishop") return spectatorBlackBishop;
                if (piece.type == "rook") return spectatorBlackRook;
                if (piece.type == "queen") return spectatorBlackQueen;
                if (piece.type == "king") return spectatorBlackKing;
            }
            return null;
        }

        /// <summary>Relative piece value, used for the score and the evaluation bar.</summary>
        public int GetPieceValue(string type)
        {
            if (type == "pawn") return 1;
            if (type == "knight") return 3;
            if (type == "bishop") return 3;
            if (type == "rook") return 5;
            if (type == "queen") return 9;
            return 0;
        }

        private void RefreshReplayUI()
        {
            replayStatusText.text = replayPly + " / " + replayPlyCount;
            // Go to zero first: lowering the maximum below the current value would fire the slider event.
            replaySlider.SetValueWithoutNotify(0f);
            replaySlider.maxValue = Mathf.Max(1, replayPlyCount);
            replaySlider.SetValueWithoutNotify(replayPly);
            bool canControl = isRegistered(Networking.LocalPlayer) && replayPlyCount > 0;
            replaySlider.interactable = canControl;
            replayFirstButton.interactable = canControl && replayPly > 0;
            replayPreviousButton.interactable = canControl && replayPly > 0;
            replayNextButton.interactable = canControl && replayPly < replayPlyCount;
            replayLastButton.interactable = canControl && replayPly < replayPlyCount;
        }

        private void RefreshGraveyardUI()
        {
            RefreshGraveyardModels(whiteGraveyardPieces, whiteGraveyard);
            RefreshGraveyardModels(blackGraveyardPieces, blackGraveyard);
        }

        private void RefreshGraveyardModels(GameObject[] models, string captured)
        {
            if (models == null) return;
            int pawn = CountMarker(captured, "P");
            int knight = CountMarker(captured, "N");
            int bishop = CountMarker(captured, "B");
            int rook = CountMarker(captured, "R");
            int queen = CountMarker(captured, "Q");
            int slot = 0;
            foreach (GameObject model in models)
            {
                if (model == null || model.name.Length == 0) continue;
                string marker = model.name.Substring(0, 1);
                bool active = false;
                if (marker == "P" && pawn > 0) { pawn--; active = true; }
                else if (marker == "N" && knight > 0) { knight--; active = true; }
                else if (marker == "B" && bishop > 0) { bishop--; active = true; }
                else if (marker == "R" && rook > 0) { rook--; active = true; }
                else if (marker == "Q" && queen > 0) { queen--; active = true; }
                model.SetActive(active);
                if (!active) continue;
                Vector3 position = model.transform.localPosition;
                position.x = -(slot / 8) * graveyardSpacing;
                position.z = (3.5f - slot % 8) * graveyardSpacing;
                model.transform.localPosition = position;
                slot++;
            }
        }

        private int CountMarker(string value, string marker)
        {
            if (value == null || value == "") return 0;
            int count = 0;
            for (int i = 0; i < value.Length; i++)
                if (value.Substring(i, 1) == marker) count++;
            return count;
        }

        /// <summary>Shows each player only the buttons they can use right now.</summary>
        private void RefreshTableUI(VRCPlayerApi localPlayer, bool localIsSeated, bool gameHasEnded, bool isViewingHistory)
        {
            bool bothSeated = GetPlayer(true) != null && GetPlayer(false) != null;
            bool canAct = inProgress && !gameHasEnded && !isViewingHistory;
            for (int seat = 0; seat < seatNames.Length; seat++)
            {
                bool white = seat == 0;
                VRCPlayerApi player = GetPlayer(white);
                bool mine = player != null && player == localPlayer;
                bool drawOfferedToMe = mine && canAct && drawOfferSide == (white ? 2 : 1);

                seatNames[seat].text = player == null ? "" : player.displayName;
                seatStatuses[seat].text = GetSeatStatus(white, mine, bothSeated, gameHasEnded, isViewingHistory);
                joinButtons[seat].SetActive(player == null && !inProgress);
                startButtons[seat].SetActive(mine && !inProgress && bothSeated);
                leaveButtons[seat].SetActive(mine && !inProgress);
                drawButtons[seat].SetActive(mine && canAct && !anarchy && !drawOfferedToMe);
                drawButtonLabels[seat].text = drawOfferSide == 0 ? "Offer draw" : "Cancel offer";
                resignButtons[seat].SetActive(mine && canAct);
                rematchButtons[seat].SetActive(mine && inProgress && gameHasEnded);
                endGameButtons[seat].SetActive(mine && inProgress && gameHasEnded);
                drawPrompts[seat].SetActive(drawOfferedToMe);
                VRCPlayerApi opponent = GetPlayer(!white);
                drawPromptLabels[seat].text = (opponent == null ? "Your opponent" : opponent.displayName) + " offers a draw";
            }

            bool replayPage = replayModeVisible || (inProgress && isViewingHistory);
            menuPanel.SetActive(menuVisible);
            pgnPanel.SetActive(replayModeVisible && !menuVisible);
            bool canImport = CanImportPgn();
            pgnImportControls.SetActive(canImport);
            pgnImportClosed.SetActive(!canImport);
            replayPanel.SetActive(replayPage && !menuVisible);
            setupPanel.SetActive(!inProgress && !replayPage);
            clockSetupButtons.SetActive(!inProgress);
            gameModeLabel.text = !inProgress ? "" : anarchy ? "Free placement" : chess960 ? "Chess 960" : "Standard mode";
            clearBoardPanel.SetActive(anarchy && canAct && localIsSeated && !replayPage && !menuVisible);
            standardModeMarker.SetActive(!anarchy && !chess960);
            chess960Marker.SetActive(chess960);
            freePlacementMarker.SetActive(anarchy);
            restartButton.SetActive(localIsSeated && canAct);
            undoButton.SetActive(localIsSeated && inProgress && replayPlyCount > 0 && replayPly == replayPlyCount);
            endGameHoldButton.SetActive(localIsSeated && inProgress);
            boardScaleLabel.text = "Board size " + Mathf.RoundToInt(boardScale * 100f) + "%";
            boardScaleSlider.interactable = localIsSeated || !inProgress;
            spectatorScaleLabel.text = "2D board size " + Mathf.RoundToInt(localSpectatorScale * 100f) + "%";
            timer._SetStartingTimes(inProgress ? GetStartingTime(true) : 0f, inProgress ? GetStartingTime(false) : 0f);
        }

        private string GetSeatStatus(bool white, bool mine, bool bothSeated, bool gameHasEnded, bool isViewingHistory)
        {
            if (GetPlayer(white) == null || gameHasEnded || isViewingHistory) return "";
            if (!inProgress) return !mine ? "" : bothSeated ? "Ready to start" : "Waiting for an opponent";
            if (anarchy || currentSide != white) return "";
            return mine ? "Your move" : "To move";
        }

        [PublicAPI] public void _ToggleMenu()
        {
            menuVisible = !menuVisible;
            _RefreshUI();
        }

        public bool IsGameFinished()
        {
            return gameOverMessage != null && gameOverMessage.gameOverState != 0;
        }

        private bool CanLocalResetGame()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            return inProgress && localPlayer != null && isRegistered(localPlayer) && !IsReplayAnalysisActive();
        }

        private bool CanLocalEndGame()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            return localPlayer != null && isRegistered(localPlayer);
        }

        private void BeginDestructiveActionHold(byte action, Text label, string idleText)
        {
            if ((action == 1 && !CanLocalResetGame()) || (action == 2 && !CanLocalEndGame())) return;
            destructiveHoldAction = action;
            destructiveHoldStartedAt = Time.time;
            destructiveHoldLabel = label;
            destructiveHoldIdleText = idleText;
            if (destructiveHoldLabel != null) destructiveHoldLabel.text = "Hold 0%";
        }

        private void UpdateDestructiveActionHold()
        {
            if (destructiveHoldAction == 0) return;
            float duration = destructiveActionHoldDuration < 0.5f ? 0.5f : destructiveActionHoldDuration;
            float progress = Mathf.Clamp01((Time.time - destructiveHoldStartedAt) / duration);
            if (destructiveHoldLabel != null)
                destructiveHoldLabel.text = "Hold " + Mathf.RoundToInt(progress * 100f) + "%";
            if (progress < 1f) return;

            byte completedAction = destructiveHoldAction;
            CancelDestructiveActionHold();
            if (completedAction == 1) _ResetGame();
            else if (completedAction == 2) _EndGame();
        }

        private void CancelDestructiveActionHold()
        {
            if (destructiveHoldLabel != null) destructiveHoldLabel.text = destructiveHoldIdleText;
            destructiveHoldAction = 0;
            destructiveHoldStartedAt = 0f;
            destructiveHoldLabel = null;
            destructiveHoldIdleText = "";
        }

        [PublicAPI] public void _BeginRestartHold() { BeginDestructiveActionHold(1, restartLabel, "Restart"); }
        [PublicAPI] public void _BeginEndGameHold() { BeginDestructiveActionHold(2, endGameHoldLabel, "End game"); }
        [PublicAPI] public void _CancelDestructiveActionHold() { CancelDestructiveActionHold(); }

        private string GraveyardSymbol(string type)
        {
            if (type == "pawn") return "P";
            if (type == "knight") return "N";
            if (type == "bishop") return "B";
            if (type == "rook") return "R";
            if (type == "queen") return "Q";
            return "K";
        }

        public void RecordCapturedPiece(string type, bool wasWhite)
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            string marker = GraveyardSymbol(type) + " ";
            if (wasWhite) whiteGraveyard += marker;
            else blackGraveyard += marker;
            RefreshGraveyardUI();
            RequestSerialization();
        }

        public void RestoreCapturedPiece(string type, bool wasWhite)
        {
            string marker = GraveyardSymbol(type) + " ";
            string graveyard = wasWhite ? whiteGraveyard : blackGraveyard;
            int markerIndex = graveyard.IndexOf(marker);
            if (markerIndex < 0) return;

            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            graveyard = graveyard.Substring(0, markerIndex) + graveyard.Substring(markerIndex + marker.Length);
            if (wasWhite) whiteGraveyard = graveyard;
            else blackGraveyard = graveyard;

            int value = GetPieceValue(type);
            if (wasWhite) blackScore = (byte)Mathf.Max(0, blackScore - value);
            else whiteScore = (byte)Mathf.Max(0, whiteScore - value);
            RefreshGraveyardUI();
            RequestSerialization();
        }

        public bool IsReplayAnalysisActive()
        {
            if (replayPlyCount <= 0) return false;
            bool gameFinished = !inProgress || pgnResult != "*" ||
                                (gameOverMessage != null && gameOverMessage.gameOverState != 0);
            return replayPly < replayPlyCount || gameFinished;
        }

        public void _EndReplayAnalysisTurn()
        {
            if (!IsReplayAnalysisActive()) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            currentSide = !currentSide;
            board._RegenerateGrid();
            UpdateBoardSnapshot();
            board._RefreshPositionIndicators();
            _RefreshUI();
            QueueReplaySerialization();
        }

        public void RefreshPiecePlacerPieceCount()
        {
            blackPiecePlacer._Refresh();
            whitePiecePlacer._Refresh();
        }


        public void Start()
        {
            replayModeVisible = false;
            localSpectatorVisible = false;
            if (localSpectatorBoard != null) localSpectatorBoard.SetActive(false);
            UpdateSpectatorControlLabels();
            CacheOriginalBoardScale();
            if (boardScale <= 0f) boardScale = 1f;
            ApplyBoardScale();
            if (Networking.IsMaster && !boardInitialized)
            {
                Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
                isWhiteRegistered = false;
                isBlackRegistered = false;
                whitePlayerId = -1;
                blackPlayerId = -1;
                board._ResetBoard();
                inProgress = false;
                currentSide = true;
                ResetGameRecord();
                boardInitialized = true;
                UpdateBoardSnapshot();
                RequestSerialization();
            }
            _RefreshUI();
            SetLogText("");
        }
        public override void OnDeserialization()
        {
            board.CancelDesktopMoveSelection();
            _PlayDetectedOpeningSfx();

            // Replay is represented by one authoritative manager FEN. Applying it
            // immediately avoids showing every older per-piece packet while the
            // client catches up to the newest replay ply.
            bool replaySnapshot = UsesManagerSnapshotDuringReplay();
            // Close the chooser if another player's action took the pawn away.
            if (ApplySyncedBoardSnapshot(replaySnapshot) && board.GetPawnAwaitingPromotion() == null) picker._Hide();
            _RefreshUI();
            if (replaySnapshot)
            {
                QueueReplaySnapshotRefresh();
                return;
            }

            // Keep the slower convergence passes for live pool/piece traffic,
            // but the manager revision above has already appeared this frame.
            QueueBoardIntegrityCheck();
        }

        public override void OnPostSerialization(SerializationResult result)
        {
            if (result.success)
            {
                serializationRetryCount = 0;
                serializationRetryQueued = false;
                return;
            }

            if (serializationRetryQueued || serializationRetryCount >= 3) return;
            serializationRetryCount++;
            serializationRetryQueued = true;
            SendCustomEventDelayedSeconds(nameof(_RetryFailedSerialization), 0.5f);
        }

        public void _RetryFailedSerialization()
        {
            serializationRetryQueued = false;
            if (Networking.IsOwner(gameObject)) RequestSerialization();
        }

        public void _LateRefresh()
        {
            board._RegenerateGrid();
            ApplyLateJoinSnapshotIfNeeded();
            _RefreshUI();
        }

        /// <summary>
        /// During replay, manager FEN is the only network authority for piece
        /// placement. Per-piece sync belongs to the live position and may arrive
        /// later than a replay command.
        /// </summary>
        public bool UsesManagerSnapshotDuringReplay()
        {
            return boardInitialized && syncedFen != null && syncedFen != "" && IsReplayAnalysisActive();
        }

        /// <summary>Coalesces stale per-piece callbacks into one near-immediate FEN rebuild.</summary>
        public void QueueReplaySnapshotRefresh()
        {
            if (!UsesManagerSnapshotDuringReplay()) return;
            replaySnapshotRefreshPassesRemaining = 2;
            if (replaySnapshotRefreshQueued) return;
            replaySnapshotRefreshQueued = true;
            SendCustomEventDelayedFrames(nameof(_RunReplaySnapshotRefresh), 1);
        }

        public void _RunReplaySnapshotRefresh()
        {
            replaySnapshotRefreshQueued = false;
            if (!UsesManagerSnapshotDuringReplay())
            {
                replaySnapshotRefreshPassesRemaining = 0;
                return;
            }

            ApplySyncedBoardSnapshot(true);
            _RefreshUI();
            if (replaySnapshotRefreshPassesRemaining > 0) replaySnapshotRefreshPassesRemaining--;
            if (replaySnapshotRefreshPassesRemaining == 0) return;
            replaySnapshotRefreshQueued = true;
            SendCustomEventDelayedFrames(nameof(_RunReplaySnapshotRefresh), 2);
        }

        /// <summary>
        /// Coalesces the burst of manager, pool and per-piece deserializations.
        /// Several spaced passes are intentional: VRChat may deliver a valid FEN
        /// snapshot before an older pooled-piece update reaches this client.
        /// </summary>
        public void QueueBoardIntegrityCheck()
        {
            boardIntegrityPassesRemaining = 4;
            if (boardIntegrityCheckQueued) return;
            boardIntegrityCheckQueued = true;
            SendCustomEventDelayedFrames(nameof(_RunBoardIntegrityCheck), 12);
        }

        public void _RunBoardIntegrityCheck()
        {
            boardIntegrityCheckQueued = false;
            _LateRefresh();
            if (boardIntegrityPassesRemaining > 0) boardIntegrityPassesRemaining--;
            if (boardIntegrityPassesRemaining == 0) return;
            boardIntegrityCheckQueued = true;
            SendCustomEventDelayedFrames(nameof(_RunBoardIntegrityCheck), 12);
        }

        private bool ApplySyncedBoardSnapshot(bool force)
        {
            if (!boardInitialized || syncedFen == null || syncedFen == "") return false;
            string[] fenParts = syncedFen.Split(' ');
            string expectedPlacement = fenParts.Length > 0 ? fenParts[0] : "";
            bool needsApply = force || appliedBoardRevision != boardRevision ||
                              (expectedPlacement != "" && board.GetPiecePlacement() != expectedPlacement);
            if (needsApply)
            {
                if (!board._ApplyCachedFENLocal(syncedFen))
                    return false;
            }
            appliedBoardRevision = boardRevision;
            spectatorStateInitialized = false;
            board._RefreshPositionIndicators();
            RefreshSpectator2DBoard();
            return true;
        }

        private void ApplyLateJoinSnapshotIfNeeded()
        {
            if (ApplySyncedBoardSnapshot(false)) return;
            if (!boardInitialized || syncedFen == null || syncedFen == "") return;

            // Pool/object sync can arrive after the manager. Retry once more
            // without marking this revision as applied.
            SendCustomEventDelayedFrames(nameof(_LateRefresh), 30);
        }

        /// <summary>
        /// Uses a trailing-edge debounce so a quick 3-4-5-6 replay burst sends
        /// only the newest board revision instead of filling VRChat's manual-sync
        /// queue with obsolete intermediate boards.
        /// </summary>
        private void QueueReplaySerialization()
        {
            replaySerializationNotBefore = Time.time + ReplaySerializationDebounceSeconds;
            if (replaySerializationQueued) return;
            replaySerializationQueued = true;
            SendCustomEventDelayedSeconds(nameof(_FlushReplaySerialization), ReplaySerializationDebounceSeconds);
        }

        public void _FlushReplaySerialization()
        {
            float remaining = replaySerializationNotBefore - Time.time;
            if (remaining > 0.005f)
            {
                SendCustomEventDelayedSeconds(nameof(_FlushReplaySerialization), remaining);
                return;
            }

            replaySerializationQueued = false;
            if (Networking.IsOwner(gameObject)) RequestSerialization();
        }

        private void ApplyBoardScale()
        {
            CacheOriginalBoardScale();
            float scaleMultiplier = Mathf.Clamp(boardScale, minimumBoardScale, maximumBoardScale);
            cachedBoardScaleTarget.localPosition = originalBoardLocalPosition;
            // Resize only the board footprint. Keeping the original Y scale prevents
            // the board, pieces, and captured-piece display from sinking or flattening.
            cachedBoardScaleTarget.localScale = new Vector3(
                originalBoardLocalScale.x * scaleMultiplier,
                originalBoardLocalScale.y,
                originalBoardLocalScale.z * scaleMultiplier);
            if (board != null)
            {
                Piece[] pieces = board.GetAllPieces();
                foreach (Piece piece in pieces)
                {
                    if (piece != null) piece._ApplyBoardScaleCompensation(scaleMultiplier);
                }
            }
            if (cachedBoardRenderer != null)
            {
                Vector3 offset = originalBoardWorldCenter - cachedBoardRenderer.bounds.center;
                offset.y = 0f; // only anchor horizontally, keep vertical position unchanged
                cachedBoardScaleTarget.position += offset;
            }
            boardScaleSlider.minValue = minimumBoardScale;
            boardScaleSlider.maxValue = maximumBoardScale;
            boardScaleSlider.SetValueWithoutNotify(boardScale);
            spectatorScaleSlider.minValue = minimumLocalSpectatorScale;
            spectatorScaleSlider.maxValue = maximumLocalSpectatorScale;
            spectatorScaleSlider.SetValueWithoutNotify(localSpectatorScale);
        }

        private void CacheOriginalBoardScale()
        {
            if (hasOriginalBoardScale) return;
            cachedBoardScaleTarget = boardScaleRoot;
            if (cachedBoardScaleTarget == null && board != null)
                cachedBoardScaleTarget = board.transform;
            if (cachedBoardScaleTarget == null) cachedBoardScaleTarget = transform;
            // Board and wooden border are siblings under the imported ChessSet root.
            // Scale that shared root so the frame always follows the playable squares.
            if (board != null && cachedBoardScaleTarget == board.transform &&
                cachedBoardScaleTarget.parent != null)
                cachedBoardScaleTarget = cachedBoardScaleTarget.parent;
            originalBoardLocalScale = cachedBoardScaleTarget.localScale;
            originalBoardLocalPosition = cachedBoardScaleTarget.localPosition;
            cachedBoardRenderer = board == null ? null : board.board_renderer;
            if (cachedBoardRenderer != null) originalBoardWorldCenter = cachedBoardRenderer.bounds.center;
            hasOriginalBoardScale = true;
        }

        public void SetBoardScale(float scale)
        {
            boardScale = Mathf.Clamp(scale, minimumBoardScale, maximumBoardScale);
            ApplyBoardScale();
            if (boardScalePersistenceReady)
                PlayerData.SetFloat(BoardScalePlayerDataKey, boardScale);
            else
                boardScaleChangedBeforeRestore = true;
        }

        /// <summary>Loads the local player's persistent board-size preference.</summary>
        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (player == null || !player.isLocal) return;

            boardScalePersistenceReady = true;
            if (boardScaleChangedBeforeRestore)
            {
                PlayerData.SetFloat(BoardScalePlayerDataKey, boardScale);
            }
            else if (PlayerData.HasKey(player, BoardScalePlayerDataKey))
            {
                boardScale = Mathf.Clamp(PlayerData.GetFloat(player, BoardScalePlayerDataKey),
                    minimumBoardScale, maximumBoardScale);
            }
            ApplyBoardScale();
        }

        [PublicAPI] public void _OnBoardScaleSliderChanged()
        {
            SetBoardScale(boardScaleSlider.value);
            _RefreshUI();
        }
        [PublicAPI] public void _OnSpectatorScaleSliderChanged()
        {
            SetLocalSpectatorScale(spectatorScaleSlider.value);
            _RefreshUI();
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (Networking.IsOwner(gameObject))
            {
                ClearStalePlayerSlots();
                if (boardInitialized) UpdateBoardSnapshot();
                RequestSerialization();
            }
            Piece[] pieces = board.GetAllPieces();
            foreach (Piece piece in pieces)
            {
                if (Networking.IsOwner(piece.gameObject)) piece._RequestSerialization();
            }
        }

        /// <summary>
        /// Get player registered for the specified side
        /// </summary>
        /// <param name="white"></param>
        /// <returns></returns>
        public VRCPlayerApi GetPlayer(bool white)
        {
            bool registered = white ? isWhiteRegistered : isBlackRegistered;
            int playerId = white ? whitePlayerId : blackPlayerId;
            if (!registered || playerId < 0) return null;
            VRCPlayerApi player = VRCPlayerApi.GetPlayerById(playerId);
            return Utilities.IsValid(player) ? player : null;
        }

        private bool ClearStalePlayerSlots()
        {
            bool changed = false;
            if (!isWhiteRegistered || GetPlayer(true) == null)
            {
                if (isWhiteRegistered || whitePlayerId != -1) changed = true;
                isWhiteRegistered = false;
                whitePlayerId = -1;
            }
            if (!isBlackRegistered || GetPlayer(false) == null)
            {
                if (isBlackRegistered || blackPlayerId != -1) changed = true;
                isBlackRegistered = false;
                blackPlayerId = -1;
            }
            return changed;
        }

        /// <summary>
        /// Register the local player as the specified side
        /// </summary>
        /// <param name="white"></param>
        public void _RegisterPlayer(bool white)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;
            VRCPlayerApi occupiedPlayer = GetPlayer(white);
            if (occupiedPlayer != null && occupiedPlayer != localPlayer) return;

            // PlayerHolder carries a serialized player id + nonce. ChessManager
            // remains authoritative and acknowledges the request by syncing the
            // seat fields, so a delayed ownership packet cannot register stale data.
            PlayerHolder targetHolder = white ? whitePlayerHolder : blackPlayerHolder;
            targetHolder._BeginSeatRequest();

            if (Networking.IsOwner(gameObject))
            {
                if (white) CommitWhiteRegistrationOwner();
                else CommitBlackRegistrationOwner();
            }
            else
            {
                pendingRegistrationSide = white ? (byte)1 : (byte)2;
                registrationRequestAttempts = 0;
                SetLogText(white ? "Requesting White seat..." : "Requesting Black seat...");
                if (white) SendCustomEventDelayedSeconds(nameof(_SendWhiteRegistrationRequest), RegistrationInitialDelaySeconds);
                else SendCustomEventDelayedSeconds(nameof(_SendBlackRegistrationRequest), RegistrationInitialDelaySeconds);
            }
            _RefreshUI();
        }

        public void _SendWhiteRegistrationRequest()
        {
            SendRegistrationRequest(true);
        }

        public void _SendBlackRegistrationRequest()
        {
            SendRegistrationRequest(false);
        }

        private void SendRegistrationRequest(bool white)
        {
            byte side = white ? (byte)1 : (byte)2;
            if (pendingRegistrationSide != side) return;

            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer))
            {
                pendingRegistrationSide = 0;
                return;
            }
            if (GetPlayer(white) == localPlayer)
            {
                pendingRegistrationSide = 0;
                registrationRequestAttempts = 0;
                SetLogText(white ? "Joined White." : "Joined Black.");
                return;
            }
            if (registrationRequestAttempts >= MaximumRegistrationRequestAttempts)
            {
                pendingRegistrationSide = 0;
                SetLogText("Seat request timed out. Please try again.");
                return;
            }

            PlayerHolder targetHolder = white ? whitePlayerHolder : blackPlayerHolder;
            targetHolder._RetrySeatRequest();
            SendCustomNetworkEvent(NetworkEventTarget.Owner,
                white ? nameof(CommitWhiteRegistrationOwner) : nameof(CommitBlackRegistrationOwner));
            registrationRequestAttempts++;
            SendCustomEventDelayedSeconds(
                white ? nameof(_SendWhiteRegistrationRequest) : nameof(_SendBlackRegistrationRequest),
                RegistrationRetryDelaySeconds);
        }

        [PublicAPI] public void CommitWhiteRegistrationOwner()
        {
            CommitRegistrationOwner(true);
        }

        [PublicAPI] public void CommitBlackRegistrationOwner()
        {
            CommitRegistrationOwner(false);
        }

        private void CommitRegistrationOwner(bool white)
        {
            if (!Networking.IsOwner(gameObject)) return;

            PlayerHolder holder = white ? whitePlayerHolder : blackPlayerHolder;
            int nonce = holder.requestNonce;
            int consumedNonce = white ? whiteSeatRequestNonce : blackSeatRequestNonce;
            if (nonce == 0 || nonce == consumedNonce) return;

            VRCPlayerApi requester = VRCPlayerApi.GetPlayerById(holder.requesterPlayerId);
            if (!Utilities.IsValid(requester) || holder.GetOwner() != requester) return;

            // Consume every fully delivered request, including a request for an
            // occupied seat, so a later network event cannot replay stale data.
            if (white) whiteSeatRequestNonce = nonce;
            else blackSeatRequestNonce = nonce;

            VRCPlayerApi occupiedPlayer = GetPlayer(white);
            if (occupiedPlayer != null && occupiedPlayer != requester)
            {
                RequestSerialization();
                return;
            }

            if (white)
            {
                isWhiteRegistered = true;
                whitePlayerId = requester.playerId;
            }
            else
            {
                isBlackRegistered = true;
                blackPlayerId = requester.playerId;
            }
            _RefreshUI();
            RequestSerialization();
        }
        /// <summary>
        /// Registers the local player as white, unregisters if they're already registered
        /// </summary>
        [PublicAPI] public void _RegisterWhite()
        {
            if (isWhiteRegistered && GetPlayer(true) == Networking.LocalPlayer) { _UnRegisterPlayer(true); } else { _RegisterPlayer(true); }
        }
        /// <summary>
        /// Registers the local player as black, unregisters if they're already registered
        /// </summary>
        [PublicAPI] public void _RegisterBlack()
        {
            if (isBlackRegistered && GetPlayer(false) == Networking.LocalPlayer) { _UnRegisterPlayer(false); } else { _RegisterPlayer(false); }
        }
        public bool isRegistered(VRCPlayerApi player)
        {
            return (isWhiteRegistered && (GetPlayer(true) == player)) || (isBlackRegistered && (GetPlayer(false) == player));
        }
        /// <summary>Lets a seated player choose the mode of the next game; the table's owner applies it.</summary>
        private void RequestGameMode(string ownerEvent)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (inProgress || startPositionSafetyPending || localPlayer == null || !isRegistered(localPlayer)) return;
            if (Networking.IsOwner(gameObject)) SendCustomEvent(ownerEvent);
            else SendCustomNetworkEvent(NetworkEventTarget.Owner, ownerEvent);
        }

        /// <summary>
        /// Selects a mode and sets up its starting position. Chess 960 draws a new
        /// position each time; choosing another mode again changes nothing.
        /// </summary>
        private void ApplyGameModeOwner(bool freePlacement, bool randomStart)
        {
            if (!Networking.IsOwner(gameObject) || inProgress || startPositionSafetyPending) return;
            if (!randomStart && !chess960 && anarchy == freePlacement) return;
            board.currentRules.SetAnarchy(freePlacement);
            anarchy = freePlacement;
            chess960 = randomStart;
            ChooseStartRank();
            // The previous game ends here: its record would treat the new position as a replay.
            ResetGameRecord();
            currentSide = true;
            board._ResetBoard();
            UpdateBoardSnapshot();
            _RefreshUI();
            RequestSerialization();
        }

        private void ChooseStartRank()
        {
            startRank = chess960 ? board.currentRules.GetChess960Rank(UnityEngine.Random.Range(0, 960)) : StandardStartRank;
        }

        [PublicAPI] public void SetStandardGameModeOwner() { ApplyGameModeOwner(false, false); }
        [PublicAPI] public void SetChess960GameModeOwner() { ApplyGameModeOwner(false, true); }
        [PublicAPI] public void SetFreePlacementGameModeOwner() { ApplyGameModeOwner(true, false); }
        [PublicAPI] public void _SetStandardGameMode() { RequestGameMode(nameof(SetStandardGameModeOwner)); }
        [PublicAPI] public void _SetChess960GameMode() { RequestGameMode(nameof(SetChess960GameModeOwner)); }
        [PublicAPI] public void _SetFreePlacementGameMode() { RequestGameMode(nameof(SetFreePlacementGameModeOwner)); }

        /// <summary>
        /// Free Placement has no turns, so every change publishes the position itself.
        /// Other clients rebuild their board from it and would undo the change otherwise.
        /// </summary>
        public void PublishFreePlacement()
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            UpdateBoardSnapshot();
            RequestSerialization();
        }

        /// <summary>Start an empty setup position while keeping Free Placement active.</summary>
        [PublicAPI] public void _ClearFreePlacementBoard()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || !anarchy || localPlayer == null || !isRegistered(localPlayer) || IsReplayAnalysisActive()) return;

            Networking.SetOwner(localPlayer, this.gameObject);
            board._ClearBoard();
            hasLastMove = false;
            whiteScore = blackScore = 0;
            whiteGraveyard = "";
            blackGraveyard = "";
            drawOfferSide = 0;
            pendingSan = "";
            pgnMoveText = "";
            pgnResult = "*";
            halfmoveClock = 0;
            fullmoveNumber = 1;
            replayPly = 0;
            replayPlyCount = 0;
            replayMoveHistory = "";
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            gameOverMessage._Reset();
            picker._Hide();
            SetLogText("Board cleared. Place pieces to create a new position.");
            UpdateBoardSnapshot();
            _RefreshUI();
            RequestSerialization();
        }

        /// <summary>
        /// Unregister the local player from the specified side
        /// </summary>
        /// <param name="white"></param>
        public void _UnRegisterPlayer(bool white)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;
            VRCPlayerApi seatedPlayer = GetPlayer(white);
            if (seatedPlayer != localPlayer) return;

            if (Networking.IsOwner(gameObject))
            {
                if (white) CommitWhiteUnregisterOwner();
                else CommitBlackUnregisterOwner();
            }
            else
            {
                if (white) SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(CommitWhiteUnregisterOwner));
                else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(CommitBlackUnregisterOwner));
            }
        }

        [PublicAPI] public void CommitWhiteUnregisterOwner()
        {
            if (!Networking.IsOwner(gameObject)) return;
            isWhiteRegistered = false;
            whitePlayerId = -1;
            _RefreshUI();
            RequestSerialization();
        }

        [PublicAPI] public void CommitBlackUnregisterOwner()
        {
            if (!Networking.IsOwner(gameObject)) return;
            isBlackRegistered = false;
            blackPlayerId = -1;
            _RefreshUI();
            RequestSerialization();
        }
        /// <summary>
        /// There's a text UI component in the interface that can be used for debugging, but as of right now it's unused
        /// </summary>
        /// <param name="text"></param>
        public void SetLogText(string text)
        {
            logText.text = text;
        }

        public void RecordLastMove(int fromX, int fromY, int toX, int toY)
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            lastMoveFrom = (byte)board.GridToIndex(fromX, fromY);
            lastMoveTo = (byte)board.GridToIndex(toX, toY);
            hasLastMove = true;
            RequestSerialization();
        }

        public void ClearPositionIndicators()
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            hasLastMove = false;
            board._ClearIndicators();
            RequestSerialization();
        }

        private string PieceLetter(string type)
        {
            if (type == "knight") return "N";
            if (type == "bishop") return "B";
            if (type == "rook") return "R";
            if (type == "queen") return "Q";
            if (type == "king") return "K";
            return "";
        }

        public string BuildSan(Piece piece, int toX, int toY, bool capture)
        {
            Piece castlingRook = board.currentRules.GetCastlingRookForMove(piece, toX, toY, board.grid, board);
            if (castlingRook != null) return castlingRook.x > piece.x ? "O-O" : "O-O-O";
            string san = PieceLetter(piece.type);
            if (piece.type == "pawn")
            {
                if (capture) san += ((char)('a' + piece.x)).ToString();
            }
            else
            {
                bool sameFile = false;
                bool sameRank = false;
                bool ambiguous = false;
                Piece[] pieces = board.GetAllPieces();
                foreach (Piece other in pieces)
                {
                    if (other == piece || other.white != piece.white || other.type != piece.type) continue;
                    Vector2[] moves = board.currentRules.GetAllLegalMoves(other, board);
                    foreach (Vector2 move in moves)
                    {
                        if (move == board.currentRules.legalMovesEndMarker) break;
                        if (move != board.currentRules.legalMovesIgnoreMarker && (int)move.x == toX && (int)move.y == toY)
                        {
                            ambiguous = true;
                            if (other.x == piece.x) sameFile = true;
                            if (other.y == piece.y) sameRank = true;
                        }
                    }
                }
                if (ambiguous)
                {
                    if (!sameFile) san += ((char)('a' + piece.x)).ToString();
                    else if (!sameRank) san += (piece.y + 1).ToString();
                    else san += ((char)('a' + piece.x)).ToString() + (piece.y + 1).ToString();
                }
            }
            if (capture) san += "x";
            san += ((char)('a' + toX)).ToString() + (toY + 1).ToString();
            return san;
        }

        public void PrepareMoveRecord(string san, bool pawnMove, bool capture)
        {
            pendingSan = san;
            halfmoveClock = pawnMove || capture ? 0 : halfmoveClock + 1;
        }

        public void SetPendingPromotion(string type)
        {
            pendingSan += "=" + PieceLetter(type);
        }

        /// <summary>Publishes the pawn-on-last-rank state while its owner chooses a piece.</summary>
        public void SnapshotPendingPromotion()
        {
            UpdateBoardSnapshot();
            if (IsReplayAnalysisActive()) QueueReplaySerialization();
            else RequestSerialization();
        }

        private void CommitPendingMove(bool check, bool checkmate)
        {
            if (pendingSan == "" || importingPgn) return;
            if (checkmate) pendingSan += "#";
            else if (check) pendingSan += "+";

            // _EndTurn has already switched the active side (and applied any
            // Fischer increment), so the other side is the player who just
            // moved. Record that player's remaining clock in standard PGN
            // annotation form before adding the move to the output.
            string moveText = pendingSan + GetPgnClockAnnotation(!currentSide);
            if (!currentSide)
            {
                if (pgnMoveText != "") pgnMoveText += " ";
                pgnMoveText += fullmoveNumber.ToString() + ". " + moveText;
            }
            else
            {
                pgnMoveText += " " + moveText;
                fullmoveNumber++;
            }
            pendingSan = "";
        }

        /// <summary>Returns the PGN clock annotation for the player who just moved.</summary>
        private string GetPgnClockAnnotation(bool movedWhite)
        {
            if (timer == null) return "";
            float remainingSeconds = movedWhite ? timer.timeWhite : timer.timeBlack;
            return " { [%clk " + FormatPgnClock(remainingSeconds) + "] }";
        }

        /// <summary>Formats a remaining clock in the PGN H:MM:SS clock format.</summary>
        private string FormatPgnClock(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.RoundToInt(seconds));
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            int remainingSeconds = totalSeconds % 60;
            return hours.ToString() + ":" + minutes.ToString("D2") + ":" + remainingSeconds.ToString("D2");
        }

        public void UpdateBoardSnapshot()
        {
            board._RegenerateGrid();
            syncedFen = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            boardRevision++;
            SetPgnOutput(ExportPGN());
        }

        private string EscapePgnTag(string value)
        {
            if (value == null) return "";
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        /// <summary>White's first rank from a FEN.</summary>
        private string GetFirstRank(string fen)
        {
            string placement = fen.Split(' ')[0];
            return placement.Substring(placement.LastIndexOf('/') + 1);
        }

        private string GetPgnResult()
        {
            if (IsGameFinished())
                return ResultForTerminalState(gameOverMessage.gameOverState, gameOverMessage.winningSide);
            return pgnResult == "" ? "*" : pgnResult;
        }

        private void SetPgnOutput(string value)
        {
            pgnOutputField.text = value;
            pgnOutputText.text = value;
        }

        private string WrapPgnMovetext(string movetext)
        {
            string[] tokens = movetext.Split(' ');
            string output = "";
            string line = "";
            foreach (string token in tokens)
            {
                if (token == "") continue;
                if (line == "") line = token;
                else if (line.Length + token.Length + 1 <= 80) line += " " + token;
                else
                {
                    if (output != "") output += "\n";
                    output += line;
                    line = token;
                }
            }
            if (line != "")
            {
                if (output != "") output += "\n";
                output += line;
            }
            return output;
        }

        public string ExportPGN()
        {
            string result = GetPgnResult();
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            string whiteName = whitePlayer == null ? (pgnWhiteName == "" ? "White" : pgnWhiteName) : whitePlayer.displayName;
            string blackName = blackPlayer == null ? (pgnBlackName == "" ? "Black" : pgnBlackName) : blackPlayer.displayName;
            string moves = pgnMoveText.Trim();
            string movetext = WrapPgnMovetext(moves == "" ? result : moves + " " + result);
            // Only a game that began from a shuffled first rank needs to state its start.
            string startFen = replayFenHistory.Split('|')[0];
            string firstRank = GetFirstRank(startFen);
            bool shuffled = firstRank != StandardStartRank && board.currentRules.IsChess960Rank(firstRank);
            string setup = shuffled ? "[Variant \"Chess960\"]\n[SetUp \"1\"]\n[FEN \"" + startFen + "\"]\n" : "";
            return "[Event \"VRChat EmyChess\"]\n" +
                   "[Site \"VRChat\"]\n" +
                   "[Date \"????.??.??\"]\n" +
                   "[Round \"?\"]\n" +
                   "[White \"" + EscapePgnTag(whiteName) + "\"]\n" +
                   "[Black \"" + EscapePgnTag(blackName) + "\"]\n" +
                   "[Result \"" + result + "\"]\n" +
                   "[Mode \"OTB\"]\n" + setup +
                   "[PlyCount \"" + replayPlyCount.ToString() + "\"]\n\n" + movetext;
        }

        private string ResultForTerminalState(byte state, bool winningSide)
        {
            if (state == 1 || state == 3 || state == 4) return winningSide ? "1-0" : "0-1";
            if (state == 2 || state == 5 || state == 6 || state == 7 || state == 8) return "1/2-1/2";
            return "*";
        }

        /// <summary>
        /// Keeps the PGN result on every client, so it survives End Game and does
        /// not depend on whether the manager or the game-over message syncs first.
        /// </summary>
        public void SetFinalResult(byte state, bool winningSide)
        {
            pgnResult = ResultForTerminalState(state, winningSide);
        }

        [PublicAPI] public void _ExportPGNToUI()
        {
            SetPgnOutput(ExportPGN());
            SetLogText("PGN exported.");
        }

        [PublicAPI] public void _ImportPGNFromUI()
        {
            string pgn = pgnInputField.text;
            if (pgn == null || pgn.Trim() == "")
            {
                SetLogText("Paste PGN into the import box first.");
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayInvalidPgnSfx));
                return;
            }
            ImportPGN(pgn);
        }

        private string StripSanSuffix(string san)
        {
            while (san.Length > 0)
            {
                char c = san[san.Length - 1];
                if (c == '+' || c == '#' || c == '!' || c == '?') san = san.Substring(0, san.Length - 1);
                else break;
            }
            return san;
        }

        private bool IsPgnResult(string token)
        {
            return token == "1-0" || token == "0-1" || token == "1/2-1/2" || token == "*";
        }

        private string ExtractPgnTag(string pgn, string tagName)
        {
            string marker = "[" + tagName;
            int start = pgn.IndexOf(marker);
            if (start < 0) return "";
            int quote = pgn.IndexOf('"', start + marker.Length);
            if (quote < 0) return "";
            string result = "";
            bool escaped = false;
            for (int i = quote + 1; i < pgn.Length; i++)
            {
                char c = pgn[i];
                if (escaped) { result += c; escaped = false; continue; }
                if (c == '\\') { escaped = true; continue; }
                if (c == '"') return result;
                result += c;
            }
            return "";
        }

        private string CleanPgnMovetext(string pgn)
        {
            string cleaned = "";
            bool inTag = false;
            bool inBrace = false;
            bool inLineComment = false;
            int variationDepth = 0;
            for (int i = 0; i < pgn.Length; i++)
            {
                char c = pgn[i];
                if (inLineComment)
                {
                    if (c == '\n' || c == '\r') { inLineComment = false; cleaned += " "; }
                    continue;
                }
                if (inTag)
                {
                    if (c == ']') { inTag = false; cleaned += " "; }
                    continue;
                }
                if (inBrace)
                {
                    if (c == '}') { inBrace = false; cleaned += " "; }
                    continue;
                }
                if (c == '[') { inTag = true; continue; }
                if (c == '{') { inBrace = true; continue; }
                if (c == ';') { inLineComment = true; continue; }
                if (c == '(') { variationDepth++; continue; }
                if (c == ')') { if (variationDepth > 0) variationDepth--; continue; }
                if (variationDepth > 0) continue;

                // Clipboard text from browsers/chat apps can contain NBSP or a BOM.
                bool whitespace = c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\u00A0' || c == '\uFEFF';
                if (whitespace)
                {
                    if (cleaned.Length > 0 && cleaned[cleaned.Length - 1] != ' ') cleaned += " ";
                }
                else cleaned += c;
            }
            return cleaned.Trim();
        }

        private string CanonicalSan(string token)
        {
            if (token.StartsWith("0-0-0")) return "O-O-O" + token.Substring(5);
            if (token.StartsWith("0-0")) return "O-O" + token.Substring(3);
            return token;
        }

        private bool IsSideToMoveInCheck()
        {
            Piece king = currentSide ? board.whiteKing : board.blackKing;
            return king != null && king.gameObject.activeInHierarchy &&
                   board.currentRules.isKingInCheck(king.GetVec(), board.grid, board,
                       board.PawnThatDidADoublePushLastRound, currentSide);
        }

        private bool ApplySan(string originalSan, bool white)
        {
            board._RegenerateGrid();
            string san = StripSanSuffix(originalSan);
            if (san == "O-O" || san == "0-0" || san == "O-O-O" || san == "0-0-0")
            {
                Piece king = white ? board.whiteKing : board.blackKing;
                Piece castlingRook = board.currentRules.GetCastlingRook(king, san.Length == 3 ? 1 : -1, board.grid, board);
                if (castlingRook == null) return false;
                int fromX = king.x;
                int targetX = board.currentRules.GetCastlingTargetFile(king, castlingRook, board);
                if (board.currentRules.Move(king, targetX, king.y, board) == 0) return false;
                lastAppliedFromIndex = board.GridToIndex(fromX, king.y);
                lastAppliedToIndex = board.GridToIndex(king.x == fromX ? targetX : king.x, king.y);
                board._RegenerateGrid();
                return true;
            }

            string promotionType = "";
            int equals = san.IndexOf('=');
            if (equals >= 0 && equals + 1 < san.Length)
            {
                char promotion = san[equals + 1];
                promotionType = promotion == 'Q' ? "queen" : promotion == 'R' ? "rook" : promotion == 'B' ? "bishop" : promotion == 'N' ? "knight" : "";
                if (promotionType == "") return false;
                san = san.Substring(0, equals);
            }
            else if (san.Length >= 3)
            {
                char last = san[san.Length - 1];
                char rank = san[san.Length - 2];
                if ((rank == '1' || rank == '8') && (last == 'Q' || last == 'R' || last == 'B' || last == 'N'))
                {
                    promotionType = last == 'Q' ? "queen" : last == 'R' ? "rook" : last == 'B' ? "bishop" : "knight";
                    san = san.Substring(0, san.Length - 1);
                }
            }
            if (san.Length < 2) return false;
            int toX = san[san.Length - 2] - 'a';
            int toY = san[san.Length - 1] - '1';
            if (!board.isValidCoordinate(toX, toY)) return false;

            string type = "pawn";
            int cursor = 0;
            char first = san[0];
            if (first == 'N') { type = "knight"; cursor = 1; }
            else if (first == 'B') { type = "bishop"; cursor = 1; }
            else if (first == 'R') { type = "rook"; cursor = 1; }
            else if (first == 'Q') { type = "queen"; cursor = 1; }
            else if (first == 'K') { type = "king"; cursor = 1; }
            if (type == "pawn" && (toY == 0 || toY == 7) && promotionType == "") return false;

            int wantedFile = -1;
            int wantedRank = -1;
            for (int i = cursor; i < san.Length - 2; i++)
            {
                char c = san[i];
                if (c >= 'a' && c <= 'h') wantedFile = c - 'a';
                else if (c >= '1' && c <= '8') wantedRank = c - '1';
            }

            Piece candidate = null;
            int matches = 0;
            Piece[] pieces = board.GetAllPieces();
            foreach (Piece piece in pieces)
            {
                if (piece.white != white || piece.type != type) continue;
                if (wantedFile >= 0 && piece.x != wantedFile) continue;
                if (wantedRank >= 0 && piece.y != wantedRank) continue;
                Vector2[] legalMoves = board.currentRules.GetAllLegalMoves(piece, board);
                foreach (Vector2 move in legalMoves)
                {
                    if (move == board.currentRules.legalMovesEndMarker) break;
                    if (move != board.currentRules.legalMovesIgnoreMarker && (int)move.x == toX && (int)move.y == toY)
                    {
                        candidate = piece;
                        matches++;
                        break;
                    }
                }
            }
            if (matches != 1 || candidate == null) return false;
            lastAppliedFromIndex = board.GridToIndex(candidate.x, candidate.y);
            lastAppliedToIndex = board.GridToIndex(toX, toY);
            if (board.currentRules.Move(candidate, toX, toY, board) == 0) return false;
            if (promotionType != "")
            {
                if (candidate.type != "pawn" || (candidate.y != 0 && candidate.y != 7)) return false;
                int px = candidate.x;
                int py = candidate.y;
                candidate._ReturnToPool();
                if (board._SpawnPiece(px, py, white, promotionType) == null) return false;
            }
            board._RegenerateGrid();
            return true;
        }

        /// <summary>Forgets the previous game: moves, result, history, score, captures and counters.</summary>
        private void ResetGameRecord()
        {
            hasLastMove = false;
            drawOfferSide = 0;
            whiteScore = blackScore = 0;
            whiteGraveyard = "";
            blackGraveyard = "";
            pendingSan = "";
            pgnMoveText = "";
            pgnResult = "*";
            pgnWhiteName = "";
            pgnBlackName = "";
            replayPly = 0;
            replayPlyCount = 0;
            replayFenHistory = "";
            replayMoveHistory = "";
            replayClockHistory = "";
            halfmoveClock = 0;
            fullmoveNumber = 1;
        }

        private bool FailPgnImport(string message)
        {
            importingPgn = false;
            ResetGameRecord();
            board._ResetBoard();
            currentSide = true;
            inProgress = false;
            UpdateBoardSnapshot();
            _RefreshUI();
            RequestSerialization();
            return RejectPgn(message);
        }

        private bool RejectPgn(string message)
        {
            SetLogText(message);
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayInvalidPgnSfx));
            return false;
        }

        /// <summary>
        /// A PGN replaces the board, so it can only be loaded while no game is on.
        /// Once someone sits at the table, only the seated players can load one.
        /// </summary>
        private bool CanImportPgn()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (inProgress || startPositionSafetyPending || localPlayer == null) return false;
            return isRegistered(localPlayer) || (!isWhiteRegistered && !isBlackRegistered);
        }

        public bool ImportPGN(string pgn)
        {
            if (!CanImportPgn())
            {
                SetLogText("A PGN can only be imported when nobody is playing.");
                return false;
            }
            if (pgn == null || pgn.Trim() == "") return RejectPgn("Invalid PGN: empty input.");
            string importedRank = StandardStartRank;
            string setup = ExtractPgnTag(pgn, "FEN").Split(' ')[0];
            if (setup != "")
            {
                importedRank = GetFirstRank(setup);
                if (!board.currentRules.IsChess960Rank(importedRank) || setup != board.currentRules.GetStartPlacement(importedRank))
                    return RejectPgn("Invalid PGN: the game must begin from a standard or Chess 960 starting position.");
            }
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            startRank = importedRank;
            chess960 = importedRank != StandardStartRank;
            importingPgn = true;
            anarchy = false;
            board.currentRules.SetAnarchy(false);
            // Clear the last result and history first: while they are set, moves
            // count as replay analysis and captures are not recorded.
            gameOverMessage._Reset();
            picker._Hide();
            ResetGameRecord();
            board._ResetBoard();
            currentSide = true;
            inProgress = true;
            pgnWhiteName = ExtractPgnTag(pgn, "White");
            pgnBlackName = ExtractPgnTag(pgn, "Black");

            board._RegenerateGrid();
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayClockHistory = GetClockSnapshot();
            string cleaned = CleanPgnMovetext(pgn);

            string[] tokens = cleaned.Split(' ');
            bool side = true;
            int ply = 0;
            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                if (token == "" || token.StartsWith("$")) continue;
                int dot = token.LastIndexOf('.');
                if (dot >= 0) token = token.Substring(dot + 1);
                if (token == "") continue;
                if (token == "e.p." || token == "ep") continue;
                // The imported position is a playable starting point, so its
                // historical result no longer applies.
                if (IsPgnResult(token)) break;
                token = CanonicalSan(token);
                int piecesBefore = board.GetPieceCount();
                if (!ApplySan(token, side))
                {
                    return FailPgnImport("Invalid PGN at ply " + (ply + 1) + ": " + token);
                }
                if (side)
                {
                    if (pgnMoveText != "") pgnMoveText += " ";
                    pgnMoveText += (ply / 2 + 1).ToString() + ". " + token;
                }
                else pgnMoveText += " " + token;
                bool pawnMove = token[0] >= 'a' && token[0] <= 'h';
                bool capture = board.GetPieceCount() < piecesBefore;
                halfmoveClock = pawnMove || capture ? 0 : halfmoveClock + 1;
                if (!side) fullmoveNumber++;
                side = !side;
                currentSide = side;
                replayFenHistory += "|" + board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
                replayClockHistory += "|" + GetClockSnapshot();
                replayMoveHistory += lastAppliedFromIndex + "," + lastAppliedToIndex + ";";
                ply++;
            }
            if (ply == 0)
            {
                return FailPgnImport("Invalid PGN: no moves found.");
            }
            replayPlyCount = ply;
            replayPly = ply;
            // Fill empty seats with the importer so the position is immediately
            // playable even when they imported it alone. Existing players keep
            // their seats, so a two-player table continues normally.
            if (!isWhiteRegistered) _RegisterPlayer(true);
            if (!isBlackRegistered) _RegisterPlayer(false);
            RestoreReplayIndicator(replayPly);
            // Nobody can continue from checkmate, stalemate or a dead position.
            int endState = board._CheckIfGameOver(currentSide, IsSideToMoveInCheck());
            if (endState != 0) gameOverMessage._SetGameOverMessage(endState, !currentSide);
            importingPgn = false;
            UpdateBoardSnapshot();
            board._RefreshPositionIndicators();
            _RefreshUI();
            RequestSerialization();
            SetLogText("PGN imported: " + ply + " plies.");
            return true;
        }

        private string ReplayPieceSymbol(Piece piece)
        {
            string symbol = piece.type == "pawn" ? "p" : piece.type == "knight" ? "n" :
                piece.type == "bishop" ? "b" : piece.type == "rook" ? "r" :
                piece.type == "queen" ? "q" : "k";
            return piece.white ? symbol.ToUpper() : symbol;
        }

        private string ReplaySymbolType(string symbol)
        {
            string lower = symbol.ToLower();
            if (lower == "p") return "pawn";
            if (lower == "n") return "knight";
            if (lower == "b") return "bishop";
            if (lower == "r") return "rook";
            if (lower == "q") return "queen";
            return "king";
        }

        private string[] ExpandReplayPlacement(string placement)
        {
            string[] squares = new string[64];
            int x = 0;
            int y = 7;
            string placementOnly = placement.Split(' ')[0];
            for (int i = 0; i < placementOnly.Length; i++)
            {
                char c = placementOnly[i];
                if (c == '/') { x = 0; y--; continue; }
                if (c >= '1' && c <= '8') { x += c - '0'; continue; }
                if (board.isValidCoordinate(x, y)) squares[board.GridToIndex(x, y)] = c.ToString();
                x++;
            }
            return squares;
        }

        private bool ApplyReplayPlacement(string placement)
        {
            string[] target = ExpandReplayPlacement(placement);
            Piece[] pieces = board.GetAllPieces();
            bool[] used = new bool[pieces.Length];
            bool[] filled = new bool[64];

            // Preserve every piece that is already on the correct square.
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece piece = pieces[i];
                int index = board.GridToIndex(piece.x, piece.y);
                if (target[index] != null && target[index] == ReplayPieceSymbol(piece))
                {
                    used[i] = true;
                    filled[index] = true;
                }
            }

            // Reuse matching active pieces for changed squares. Adjacent replay
            // steps normally update only the moved and captured pieces.
            for (int index = 0; index < 64; index++)
            {
                if (filled[index] || target[index] == null) continue;
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (used[i] || ReplayPieceSymbol(pieces[i]) != target[index]) continue;
                    int x = index / 8;
                    int y = index % 8;
                    pieces[i]._SetPosition(x, y);
                    used[i] = true;
                    filled[index] = true;
                    break;
                }
            }

            for (int i = 0; i < pieces.Length; i++)
                if (!used[i]) pieces[i]._ReturnToPool();

            for (int index = 0; index < 64; index++)
            {
                if (filled[index] || target[index] == null) continue;
                int x = index / 8;
                int y = index % 8;
                string symbol = target[index];
                bool white = symbol == symbol.ToUpper();
                if (board._SpawnPiece(x, y, white, ReplaySymbolType(symbol)) == null) return false;
            }

            board._RegenerateGrid();

            // Castling and en passant rights are part of the position too.
            string[] fenParts = placement.Split(' ');
            foreach (Piece p in board.GetAllPieces()) p.hasMoved = board.HasMovedInFEN(p, fenParts[2]);
            board.SetEnPassantFromFEN(fenParts[3]);

            return true;
        }

        private void RestoreReplayIndicator(int targetPly)
        {
            hasLastMove = false;
            board.PawnThatDidADoublePushLastRound = null;
            if (targetPly <= 0 || replayMoveHistory == "") return;
            string[] moves = replayMoveHistory.Split(';');
            if (targetPly - 1 >= moves.Length || moves[targetPly - 1] == "") return;
            string[] squares = moves[targetPly - 1].Split(',');
            if (squares.Length < 2) return;
            lastMoveFrom = (byte)int.Parse(squares[0]);
            lastMoveTo = (byte)int.Parse(squares[1]);
            hasLastMove = true;

            Piece lastPiece = board.GetGridPiece(lastMoveTo / 8, lastMoveTo % 8, board.grid);
            if (lastPiece != null && lastPiece.type == "pawn" && Mathf.Abs((lastMoveTo % 8) - (lastMoveFrom % 8)) == 2)
                board.PawnThatDidADoublePushLastRound = lastPiece;
        }

        private int CountReplayPieces(string placement)
        {
            string[] squares = ExpandReplayPlacement(placement);
            int count = 0;
            foreach (string square in squares)
                if (square != null && square != "") count++;
            return count;
        }

        private Vector2 GetReplayMoveSquares(int ply)
        {
            if (ply <= 0 || replayMoveHistory == "") return new Vector2(-1f, -1f);
            string[] moves = replayMoveHistory.Split(';');
            if (ply - 1 >= moves.Length || moves[ply - 1] == "") return new Vector2(-1f, -1f);
            string[] squares = moves[ply - 1].Split(',');
            if (squares.Length < 2) return new Vector2(-1f, -1f);
            return new Vector2(int.Parse(squares[0]), int.Parse(squares[1]));
        }

        private void PlayReplayStepSfx(int previousPly, int targetPly, string[] snapshots)
        {
            if (previousPly == targetPly || snapshots == null || snapshots.Length < 2) return;

            int transitionPly = targetPly > previousPly ? targetPly : previousPly;
            transitionPly = Mathf.Clamp(transitionPly, 1, snapshots.Length - 1);
            Vector2 moveSquares = GetReplayMoveSquares(transitionPly);
            int fromIndex = (int)moveSquares.x;
            int toIndex = (int)moveSquares.y;
            if (fromIndex < 0 || toIndex < 0) return;

            bool movingForward = targetPly > previousPly;
            int soundIndex = movingForward ? toIndex : fromIndex;
            Piece soundPiece = board.GetGridPiece(soundIndex / 8, soundIndex % 8, board.grid);
            bool wasCapture = CountReplayPieces(snapshots[transitionPly]) <
                              CountReplayPieces(snapshots[transitionPly - 1]);
            if (soundPiece != null)
            {
                soundPiece.SendCustomNetworkEvent(NetworkEventTarget.All,
                    wasCapture ? nameof(soundPiece.PieceCapturedAudio) : nameof(soundPiece.PieceMovedAudio));
            }

            string[] before = ExpandReplayPlacement(snapshots[transitionPly - 1]);
            string[] after = ExpandReplayPlacement(snapshots[transitionPly]);
            string beforePiece = before[fromIndex];
            string afterPiece = after[toIndex];
            if (beforePiece != null && afterPiece != null &&
                beforePiece.ToLower() == "p" && afterPiece.ToLower() != "p")
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayPromotionSfx));

            if (IsSideToMoveInCheck())
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayCheckSfx));
        }

        private bool ReplayToPly(int requestedPly)
        {
            if (!isRegistered(Networking.LocalPlayer)) return false;
            if (replayPlyCount <= 0 || replayFenHistory == "") return false;
            int targetPly = Mathf.Clamp(requestedPly, 0, replayPlyCount);
            string[] snapshots = replayFenHistory.Split('|');
            if (targetPly >= snapshots.Length) return false;
            if (!IsReplayAnalysisActive() && board.GetPawnAwaitingPromotion() != null)
            {
                SetLogText("Finish the promotion first.");
                return false;
            }
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            int previousPly = replayPly;

            bool wasInProgress = inProgress;
            importingPgn = true;
            // Jangan matikan game saat replay di tengah pertandingan
            if (!wasInProgress) inProgress = false;
            pendingSan = "";
            // Replay is a local reconstruction followed by one manager snapshot.
            // Do not move/return/spawn networked pieces for every replay click:
            // those per-piece packets are what made other clients catch up ply by ply.
            if (!board._ApplyCachedFENLocal(snapshots[targetPly]))
            {
                importingPgn = false;
                SetLogText("Replay failed to restore ply " + targetPly + ".");
                return false;
            }

            replayPly = targetPly;
            currentSide = targetPly % 2 == 0;
            fullmoveNumber = targetPly / 2 + 1;
            RestoreReplayIndicator(targetPly);
            importingPgn = false;
            UpdateBoardSnapshot();
            _RefreshUI();
            PlayReplayStepSfx(previousPly, targetPly, snapshots);
            QueueReplaySerialization();
            SetLogText("PGN replay: " + replayPly + " / " + replayPlyCount);
            return true;
        }

        [PublicAPI] public void _ReplayFirst()
        {
            ReplayToPly(0);
        }

        [PublicAPI] public void _ReplayPrevious()
        {
            ReplayToPly(replayPly - 1);
        }

        [PublicAPI] public void _ReplayNext()
        {
            ReplayToPly(replayPly + 1);
        }

        [PublicAPI] public void _ReplayLast()
        {
            ReplayToPly(replayPlyCount);
        }

        [PublicAPI] public void _OnReplaySliderChanged()
        {
            int ply = Mathf.RoundToInt(replaySlider.value);
            if (ply != replayPly) ReplayToPly(ply);
        }

        [PublicAPI] public void _ToggleReplayMode()
        {
            replayModeVisible = !replayModeVisible;
            menuVisible = false;
            _RefreshUI();
        }

        private string GetOpeningSequence()
        {
            string sequence = "";
            // Clock notes such as { [%clk 0:05:00] } are not part of the opening.
            string[] tokens = CleanPgnMovetext(pgnMoveText).Split(' ');
            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                if (token == "" || token.Contains(".")) continue;
                token = CanonicalSan(token).Replace("+", "").Replace("#", "");
                if (token != "") sequence += (sequence == "" ? "" : " ") + token;
            }
            return sequence;
        }

        private bool MatchOpening(string sequence, string pattern, byte index, string openingName)
        {
            if (sequence != pattern) return false;
            detectedOpeningSfxIndex = index;
            SetLogText("Opening detected: " + openingName);
            RequestSerialization();
            _PlayDetectedOpeningSfx();
            return true;
        }

        private void DetectOpeningSfx()
        {
            if (!enableOpeningSfx || importingPgn || anarchy || chess960 || pgnMoveText == "") return;
            if (replayPlyCount >= LongestOpeningPlies) return; // counts the plies before this move
            string s = GetOpeningSequence();

            if (MatchOpening(s, "e4 e5 Nf3 Nc6 Bb5", 1, "Ruy Lopez")) return;
            if (MatchOpening(s, "e4 e5 Nf3 Nc6 Bc4", 2, "Italian Game")) return;
            if (MatchOpening(s, "e4 e5 Nf3 Nc6 d4", 3, "Scotch Game")) return;
            if (MatchOpening(s, "e4 e5 Nc3 Nf6 f4", 4, "Vienna Gambit")) return;
            if (MatchOpening(s, "e4 e5 f4", 5, "King's Gambit")) return;
            if (MatchOpening(s, "e4 e5 Nf3 Nf6 Nxe5", 6, "Petrov's Defense")) return;
            if (MatchOpening(s, "e4 e5 Nf3 d6 d4", 7, "Philidor Defense")) return;
            if (MatchOpening(s, "e4 e5 Bc4 Nf6 d3", 8, "Bishop's Opening")) return;
            if (MatchOpening(s, "e4 e5 Nf3 Nc6 c3", 9, "Ponziani Opening")) return;
            if (MatchOpening(s, "e4 e5 d4 exd4 c3", 10, "Danish Gambit")) return;
            if (MatchOpening(s, "e4 e5 Nf3 Nc6 Bc4 Bc5 b4", 11, "Evans Gambit")) return;

            if (MatchOpening(s, "e4 c5 Nf3 d6 d4", 12, "Sicilian Defense") ||
                MatchOpening(s, "e4 c5 Nf3 Nc6 d4", 12, "Sicilian Defense")) return;
            if (MatchOpening(s, "e4 e6 d4 d5 Nc3", 13, "French Defense") ||
                MatchOpening(s, "e4 e6 d4 d5 e5", 13, "French Defense")) return;
            if (MatchOpening(s, "e4 c6 d4 d5 Nc3", 14, "Caro-Kann Defense")) return;
            if (MatchOpening(s, "e4 Nf6 e5 Nd5 d4", 15, "Alekhine's Defense")) return;
            if (MatchOpening(s, "e4 d6 d4 Nf6 Nc3", 16, "Pirc Defense")) return;
            if (MatchOpening(s, "e4 g6 d4 Bg7 Nc3", 17, "Modern Defense")) return;
            if (MatchOpening(s, "e4 d5 exd5 Qxd5 Nc3", 18, "Scandinavian Defense")) return;
            if (MatchOpening(s, "e4 Nc6 d4 d5 e5", 19, "Nimzowitsch Defense")) return;

            if (MatchOpening(s, "d4 d5 c4 e6", 20, "Queen's Gambit Declined")) return;
            if (MatchOpening(s, "d4 d5 c4 dxc4", 21, "Queen's Gambit Accepted")) return;
            if (MatchOpening(s, "d4 d5 c4 c6 Nf3", 22, "Slav Defense")) return;
            if (MatchOpening(s, "d4 d5 c4 c6 Nf3 Nf6 Nc3 e6", 23, "Semi-Slav Defense")) return;
            if (MatchOpening(s, "d4 d5 Bf4 Nf6 e3", 24, "London System")) return;
            if (MatchOpening(s, "d4 d5 Nf3 Nf6 e3", 25, "Colle System")) return;
            if (MatchOpening(s, "d4 d5 e4 dxe4 Nc3", 26, "Blackmar-Diemer Gambit")) return;

            if (MatchOpening(s, "d4 Nf6 c4 e6 Nc3 Bb4", 27, "Nimzo-Indian Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 g6 Nc3 Bg7", 28, "King's Indian Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 g6 Nc3 d5", 29, "Grunfeld Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 e6 Nf3 b6", 30, "Queen's Indian Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 e6 Nf3 Bb4", 31, "Bogo-Indian Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 c5 d5", 32, "Benoni Defense")) return;
            if (MatchOpening(s, "d4 Nf6 c4 c5 d5 b5", 33, "Benko Gambit")) return;
            if (MatchOpening(s, "d4 f5 c4 Nf6 g3", 34, "Dutch Defense")) return;
            if (MatchOpening(s, "d4 Nf6 Bg5 Ne4 Bf4", 35, "Trompowsky Attack")) return;

            if (MatchOpening(s, "c4 e5 Nc3 Nf6 Nf3", 36, "English Opening") ||
                MatchOpening(s, "c4 c5 Nc3 Nf6 Nf3", 36, "English Opening")) return;
            if (MatchOpening(s, "Nf3 d5 c4 d4 g3", 37, "Reti Opening") ||
                MatchOpening(s, "Nf3 d5 c4 d4 b4", 37, "Reti Opening")) return;
            if (MatchOpening(s, "f4 d5 Nf3 Nf6 e3", 38, "Bird's Opening")) return;
            if (MatchOpening(s, "b3 e5 Bb2 Nc6 e3", 39, "Larsen's Opening")) return;
            if (MatchOpening(s, "Nf3 d5 g3 Nf6 Bg2", 40, "King's Indian Attack")) return;
            if (MatchOpening(s, "b4 e5 Bb2 f6 e4", 41, "Sokolsky Opening")) return;

            if (MatchOpening(s, "g4 d5 Bg2 c6 h3", 42, "Grob's Attack")) return;
            if (MatchOpening(s, "e4 g5 d4 Bg7 Nc3", 43, "Borg Defense")) return;
            if (MatchOpening(s, "e4 a6 d4 b5 Nf3", 44, "St. George Defense")) return;
            if (MatchOpening(s, "e4 b6 d4 Bb7 Bd3", 45, "Owens Defense")) return;
            MatchOpening(s, "d4 e5", 46, "Englund Gambit");
        }

        private AudioClip GetDetectedOpeningClip()
        {
            if (detectedOpeningSfxIndex == 1) return ruyLopezSfx;
            if (detectedOpeningSfxIndex == 2) return italianGameSfx;
            if (detectedOpeningSfxIndex == 3) return scotchGameSfx;
            if (detectedOpeningSfxIndex == 4) return viennaGameSfx;
            if (detectedOpeningSfxIndex == 5) return kingsGambitSfx;
            if (detectedOpeningSfxIndex == 6) return petrovsDefenseSfx;
            if (detectedOpeningSfxIndex == 7) return philidorDefenseSfx;
            if (detectedOpeningSfxIndex == 8) return bishopsOpeningSfx;
            if (detectedOpeningSfxIndex == 9) return ponzianiOpeningSfx;
            if (detectedOpeningSfxIndex == 10) return danishGambitSfx;
            if (detectedOpeningSfxIndex == 11) return evansGambitSfx;
            if (detectedOpeningSfxIndex == 12) return sicilianDefenseSfx;
            if (detectedOpeningSfxIndex == 13) return frenchDefenseSfx;
            if (detectedOpeningSfxIndex == 14) return caroKannDefenseSfx;
            if (detectedOpeningSfxIndex == 15) return alekhinesDefenseSfx;
            if (detectedOpeningSfxIndex == 16) return pircDefenseSfx;
            if (detectedOpeningSfxIndex == 17) return modernDefenseSfx;
            if (detectedOpeningSfxIndex == 18) return scandinavianDefenseSfx;
            if (detectedOpeningSfxIndex == 19) return nimzowitschDefenseSfx;
            if (detectedOpeningSfxIndex == 20) return queensGambitDeclinedSfx;
            if (detectedOpeningSfxIndex == 21) return queensGambitAcceptedSfx;
            if (detectedOpeningSfxIndex == 22) return slavDefenseSfx;
            if (detectedOpeningSfxIndex == 23) return semiSlavDefenseSfx;
            if (detectedOpeningSfxIndex == 24) return londonSystemSfx;
            if (detectedOpeningSfxIndex == 25) return colleSystemSfx;
            if (detectedOpeningSfxIndex == 26) return blackmarDiemerGambitSfx;
            if (detectedOpeningSfxIndex == 27) return nimzoIndianDefenseSfx;
            if (detectedOpeningSfxIndex == 28) return kingsIndianDefenseSfx;
            if (detectedOpeningSfxIndex == 29) return grunfeldDefenseSfx;
            if (detectedOpeningSfxIndex == 30) return queensIndianDefenseSfx;
            if (detectedOpeningSfxIndex == 31) return bogoIndianDefenseSfx;
            if (detectedOpeningSfxIndex == 32) return benoniDefenseSfx;
            if (detectedOpeningSfxIndex == 33) return benkoGambitSfx;
            if (detectedOpeningSfxIndex == 34) return dutchDefenseSfx;
            if (detectedOpeningSfxIndex == 35) return trompowskyAttackSfx;
            if (detectedOpeningSfxIndex == 36) return englishOpeningSfx;
            if (detectedOpeningSfxIndex == 37) return retiOpeningSfx;
            if (detectedOpeningSfxIndex == 38) return birdsOpeningSfx;
            if (detectedOpeningSfxIndex == 39) return larsensOpeningSfx;
            if (detectedOpeningSfxIndex == 40) return kingsIndianAttackSfx;
            if (detectedOpeningSfxIndex == 41) return sokolskyOpeningSfx;
            if (detectedOpeningSfxIndex == 42) return grobsAttackSfx;
            if (detectedOpeningSfxIndex == 43) return borgDefenseSfx;
            if (detectedOpeningSfxIndex == 44) return stGeorgeDefenseSfx;
            if (detectedOpeningSfxIndex == 45) return owensDefenseSfx;
            if (detectedOpeningSfxIndex == 46) return englundGambitSfx;
            return null;
        }

        [PublicAPI] public void _PlayDetectedOpeningSfx()
        {
            if (detectedOpeningSfxIndex == 0)
            {
                lastPlayedOpeningSfxIndex = 0;
                return;
            }
            if (!enableOpeningSfx || detectedOpeningSfxIndex == lastPlayedOpeningSfxIndex) return;
            lastPlayedOpeningSfxIndex = detectedOpeningSfxIndex;
            PlaySfx(GetDetectedOpeningClip());
        }

        public void PlayGameStartSfx() { PlaySfx(gameStartSfx); }
        public void PlayCheckSfx() { PlaySfx(checkSfx); }
        public void PlayWinSfx() { PlaySfx(winSfx); }
        public void PlayCheckmateSfx() { PlaySfx(checkmateSfx != null ? checkmateSfx : winSfx); }
        public void PlayDrawSfx() { PlaySfx(drawSfx); }
        public void PlayOfferDrawSfx() { PlaySfx(offerDrawSfx != null ? offerDrawSfx : drawSfx); }
        public void PlayPromotionSfx() { PlaySfx(promotionSfx); }
        public void PlayInvalidPgnSfx() { PlaySfx(invalidPgnSfx); }
        private void PlaySfx(AudioClip clip) { if (sfxAudioSource != null && clip != null) sfxAudioSource.PlayOneShot(clip, 0.5f); }
        private bool CheckThreefoldRepetition()
        {
            if (replayPlyCount <= 0 || replayFenHistory == "") return false;
            string[] snapshots = replayFenHistory.Split('|');
            if (snapshots.Length == 0) return false;
            
            string currentFenFull = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            string currentFenKey = GetFenKey(currentFenFull);

            int count = 1;
            int checkLimit = Mathf.Min(halfmoveClock, snapshots.Length);
            for (int i = snapshots.Length - 1; i >= snapshots.Length - checkLimit; i--)
            {
                if (i < 0) break;
                if (GetFenKey(snapshots[i]) == currentFenKey)
                {
                    count++;
                }
            }
            return count >= 3;
        }

        private string GetFenKey(string fen)
        {
            string[] parts = fen.Split(' ');
            if (parts.Length >= 4)
            {
                return parts[0] + " " + parts[1] + " " + parts[2] + " " + parts[3];
            }
            return fen;
        }

        [PublicAPI] public void _EndTurn()
        {
            if (!inProgress || IsGameFinished() || IsReplayAnalysisActive()) return;
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            currentSide = !currentSide;
            if (GetPlayer(currentSide) == null)
            {
                EndGameInternal(true);
                return;
            }
            // An offer lapses once the invited opponent answers with a move.
            if (drawOfferSide == (currentSide ? 1 : 2)) drawOfferSide = 0;
            timer._SwitchSide();
            bool checkedKing = false;
            bool checkmate = false;
            if (!board.currentRules.anarchy)
            {
                Piece currentKing = currentSide ? board.whiteKing : board.blackKing;
                if (currentKing!=null)
                {
                    bool isKingInCheck = board.currentRules.isKingInCheck(currentKing.GetVec(), board.grid, board, board.PawnThatDidADoublePushLastRound, currentSide);
                    checkedKing = isKingInCheck;
                    //if (isKingInCheck) { board.SetIndicator(currentKing.x, currentKing.y, 2); Debug.Log("King is in check"); } //TODO king in check should be moved to the refreshUI
                    int endState = board._CheckIfGameOver(currentSide, isKingInCheck);
                    if (endState == 0)
                    {
                        if (halfmoveClock >= 100) endState = 7;
                        else if (CheckThreefoldRepetition()) endState = 6;
                    }

                    if (endState != 0)
                    {
                        bool winningSide = !currentSide;
                        gameOverMessage._SetGameOverMessage(endState, winningSide);
                        checkmate = endState == 1;
                        SendCustomNetworkEvent(NetworkEventTarget.All, checkmate ? nameof(PlayCheckmateSfx) : nameof(PlayDrawSfx));
                    }
                    else
                    {
                        gameOverMessage._Reset();
                    }
                }
            }

            CommitPendingMove(checkedKing, checkmate);
            DetectOpeningSfx();
            if (checkedKing && !checkmate) SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayCheckSfx));

            // Catat posisi untuk replay di tengah pertandingan
            replayFenHistory += "|" + board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayMoveHistory += lastMoveFrom + "," + lastMoveTo + ";";
            replayClockHistory += "|" + GetClockSnapshot();
            replayPlyCount++;
            replayPly = replayPlyCount;
            // ExportPGN includes PlyCount, so publish the snapshot after the
            // replay counters have advanced for this move.
            UpdateBoardSnapshot();

            _RefreshUI();
            RequestSerialization();
        }

        /// <summary>
        /// Completes a Standard move exactly once. A duplicate completion is
        /// ignored after currentSide has already advanced to the opponent.
        /// </summary>
        public void CompleteStandardTurn(bool movedWhite)
        {
            if (!inProgress || board.currentRules.anarchy || currentSide != movedWhite) return;
            _EndTurn();
        }
        public void AddScore(int score,bool white)
        {
            
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            if (white) { whiteScore += (byte)score; }
            else { blackScore += (byte)score; }
            //RequestSerialization();
        }

        /// <summary>Resigns the local registered player and awards the game to the opponent.</summary>
        [PublicAPI] public void _Resign()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || !isRegistered(localPlayer) || gameOverMessage.gameOverState != 0) return;

            bool localPlayerIsWhite = GetPlayer(true) == localPlayer;
            bool winningSide = !localPlayerIsWhite;
            Networking.SetOwner(localPlayer, this.gameObject);
            drawOfferSide = 0;
            pgnResult = winningSide ? "1-0" : "0-1";
            gameOverMessage._SetGameOverMessage(4, winningSide);
            UpdateBoardSnapshot();
            _RefreshUI();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayWinSfx));
            RequestSerialization();
        }

        /// <summary>Offers or cancels a draw. The invited player uses the dedicated prompt.</summary>
        [PublicAPI] public void _OfferDraw()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || !isRegistered(localPlayer) || gameOverMessage.gameOverState != 0) return;

            byte localSide = GetPlayer(true) == localPlayer ? (byte)1 : (byte)2;
            Networking.SetOwner(localPlayer, this.gameObject);
            if (drawOfferSide == 0)
            {
                drawOfferSide = localSide;
                SetLogText("Draw offered.");
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayOfferDrawSfx));
            }
            else if (drawOfferSide == localSide)
            {
                drawOfferSide = 0;
                SetLogText("Draw offer cancelled.");
            }
            else SetLogText("Answer the draw offer first.");
            _RefreshUI();
            RequestSerialization();
        }

        [PublicAPI] public void _AcceptDraw()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || gameOverMessage.gameOverState != 0 || drawOfferSide == 0)
            {
                SetLogText("Draw offer is no longer active.");
                return;
            }
            byte localSide = GetInvitedDrawSide(localPlayer);
            if (localSide == 0 || localSide == drawOfferSide)
            {
                SetLogText("Only the invited opponent can accept this draw.");
                return;
            }

            drawPrompts[localSide - 1].SetActive(false);
            SetLogText("Accepting draw...");
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(AcceptDrawOwner));
        }

        [PublicAPI] public void AcceptDrawOwner()
        {
            if (!inProgress || drawOfferSide == 0 || gameOverMessage.gameOverState != 0) return;
            drawOfferSide = 0;
            pgnResult = "1/2-1/2";
            SetLogText("Draw accepted.");
            gameOverMessage._SetGameOverMessage(5, false);
            UpdateBoardSnapshot();
            _RefreshUI();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayDrawSfx));
            RequestSerialization();
        }

        [PublicAPI] public void _DeclineDraw()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || drawOfferSide == 0)
            {
                SetLogText("Draw offer is no longer active.");
                return;
            }
            byte localSide = GetInvitedDrawSide(localPlayer);
            if (localSide == 0 || localSide == drawOfferSide)
            {
                SetLogText("Only the invited opponent can decline this draw.");
                return;
            }

            drawPrompts[localSide - 1].SetActive(false);
            SetLogText("Declining draw...");
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(DeclineDrawOwner));
        }

        private byte GetInvitedDrawSide(VRCPlayerApi player)
        {
            // ClientSim can register the same local player in both seats. Resolve
            // against the side opposite the active offer instead of always
            // preferring White when both player references are identical.
            if (drawOfferSide == 1 && GetPlayer(false) == player) return 2;
            if (drawOfferSide == 2 && GetPlayer(true) == player) return 1;
            return 0;
        }

        [PublicAPI] public void DeclineDrawOwner()
        {
            if (!inProgress || drawOfferSide == 0) return;
            drawOfferSide = 0;
            SetLogText("Draw offer declined.");
            _RefreshUI();
            RequestSerialization();
        }

        [PublicAPI] public void _UndoLastMove()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || !isRegistered(localPlayer) ||
                replayPlyCount <= 0 || replayFenHistory == "" || replayPly != replayPlyCount) return;

            string[] snapshots = replayFenHistory.Split('|');
            // A pawn waiting for its promotion is not a recorded ply yet, so only
            // that unfinished move is taken back.
            bool promotionPending = board.GetPawnAwaitingPromotion() != null;
            int targetPly = promotionPending ? replayPlyCount : replayPlyCount - 1;
            if (targetPly < 0 || replayPlyCount >= snapshots.Length) return;

            string currentFen = board.GetPiecePlacement();
            string targetFen = snapshots[targetPly];
            Networking.SetOwner(localPlayer, gameObject);
            importingPgn = true;
            if (!ApplyReplayPlacement(targetFen))
            {
                importingPgn = false;
                SetLogText("Undo failed to restore the previous position.");
                return;
            }
            importingPgn = false;

            RestoreCapturedStateForUndo(currentFen, targetFen);
            replayFenHistory = JoinHistory(snapshots, targetPly + 1, "|");
            string[] moves = replayMoveHistory == "" ? new string[0] : replayMoveHistory.Split(';');
            replayMoveHistory = JoinHistory(moves, targetPly, ";");
            if (replayMoveHistory != "") replayMoveHistory += ";";
            if (!promotionPending) TrimLastPgnMove();
            RestoreClockForUndo(targetPly);
            picker._Hide();

            replayPlyCount = targetPly;
            replayPly = targetPly;
            currentSide = targetPly % 2 == 0;
            string[] fenParts = targetFen.Split(' ');
            halfmoveClock = fenParts.Length > 4 ? int.Parse(fenParts[4]) : 0;
            fullmoveNumber = fenParts.Length > 5 ? int.Parse(fenParts[5]) : targetPly / 2 + 1;
            pgnResult = "*";
            drawOfferSide = 0;
            pendingSan = "";
            gameOverMessage._Reset();
            RestoreReplayIndicator(targetPly);
            UpdateBoardSnapshot();
            board._RefreshPositionIndicators();
            _RefreshUI();
            SetLogText("Undid the previous move.");
            RequestSerialization();
        }

        private string JoinHistory(string[] values, int count, string separator)
        {
            string result = "";
            int maximum = Mathf.Min(count, values.Length);
            for (int i = 0; i < maximum; i++)
            {
                if (values[i] == "") continue;
                if (result != "") result += separator;
                result += values[i];
            }
            return result;
        }

        private void TrimLastPgnMove()
        {
            if (pgnMoveText == "") return;
            string[] tokens = pgnMoveText.Split(' ');
            int lastSanTokenIndex = -1;
            int lastSanOrdinal = -1;
            int sanCount = 0;
            bool insideComment = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                string value = tokens[i].Trim();
                if (value == "") continue;
                if (insideComment)
                {
                    if (value.EndsWith("}")) insideComment = false;
                    continue;
                }
                if (value.StartsWith("{"))
                {
                    if (!value.EndsWith("}")) insideComment = true;
                    continue;
                }
                if (value.EndsWith(".")) continue;
                lastSanTokenIndex = i;
                lastSanOrdinal = sanCount;
                sanCount++;
            }

            if (lastSanTokenIndex < 0) return;
            int removeFrom = lastSanTokenIndex;
            // A white move begins with its move number; remove that number too.
            if (lastSanOrdinal % 2 == 0)
            {
                for (int i = lastSanTokenIndex - 1; i >= 0; i--)
                {
                    if (tokens[i].Trim().EndsWith("."))
                    {
                        removeFrom = i;
                        break;
                    }
                }
            }

            pgnMoveText = "";
            for (int i = 0; i < removeFrom; i++)
            {
                string value = tokens[i].Trim();
                if (value == "") continue;
                if (pgnMoveText != "") pgnMoveText += " ";
                pgnMoveText += value;
            }
        }

        private int CountFenSymbol(string fen, string symbol)
        {
            string placement = fen.Split(' ')[0];
            int count = 0;
            for (int i = 0; i < placement.Length; i++)
                if (placement.Substring(i, 1) == symbol) count++;
            return count;
        }

        private void RestoreCapturedStateForUndo(string currentFen, string targetFen)
        {
            // Only the opponent of the side that moved can have lost a piece. The
            // mover's own pawn also reappears when a promotion is taken back.
            bool capturedWhite = targetFen.Split(' ')[1] == "b";
            string symbols = capturedWhite ? "P,N,B,R,Q" : "p,n,b,r,q";
            foreach (string symbol in symbols.Split(','))
            {
                if (CountFenSymbol(targetFen, symbol) > CountFenSymbol(currentFen, symbol))
                {
                    RestoreCapturedPiece(ReplaySymbolType(symbol), capturedWhite);
                    return;
                }
            }
        }

        private string GetClockSnapshot()
        {
            if (timer == null) return "0,0,1,0";
            return Mathf.RoundToInt(timer.timeWhite * 1000f) + "," + Mathf.RoundToInt(timer.timeBlack * 1000f) + "," +
                (timer.isCurrentSideWhite ? "1" : "0") + "," + (timer.isStarted ? "1" : "0");
        }

        private void RestoreClockForUndo(int targetPly)
        {
            if (timer == null || replayClockHistory == "") return;
            string[] clocks = replayClockHistory.Split('|');
            if (targetPly >= clocks.Length) return;
            string[] values = clocks[targetPly].Split(',');
            if (values.Length >= 4)
                timer._RestoreClockState(int.Parse(values[0]) / 1000f, int.Parse(values[1]) / 1000f, values[2] == "1", values[3] == "1");
            replayClockHistory = JoinHistory(clocks, targetPly + 1, "|");
        }

        /// <summary>Seconds a side had on the clock when the current game started.</summary>
        private float GetStartingTime(bool white)
        {
            string[] clock = replayClockHistory.Split('|')[0].Split(',');
            return clock.Length < 2 ? 0f : int.Parse(clock[white ? 0 : 1]) / 1000f;
        }

        /// <summary>Ends the game and starts a new one with the same players and time control.</summary>
        [PublicAPI] public void _ResetGame()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || localPlayer == null || !isRegistered(localPlayer)) return;
            float whiteTime = GetStartingTime(true);
            float blackTime = GetStartingTime(false);
            EndGameInternal(false);
            timer._SetTime(whiteTime, true);
            timer._SetTime(blackTime, false);
            _StartGame();
        }

        [PublicAPI] public void _StartGame()
        {
            if (startPositionSafetyPending || inProgress) return;
            if (Networking.IsOwner(gameObject)) StartGameOwner();
            else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(StartGameOwner));
        }

        [PublicAPI] public void StartGameOwner()
        {
            if (!Networking.IsOwner(gameObject) || startPositionSafetyPending || inProgress) return;
            ClearStalePlayerSlots();
            if (GetPlayer(true) == null || GetPlayer(false) == null)
            {
                SetLogText("Start cancelled: both player seats must be valid.");
                _RefreshUI();
                RequestSerialization();
                return;
            }

            replayModeVisible = false;
            menuVisible = false;
            inProgress = false;
            currentSide=true;
            ResetGameRecord();
            board._ResetBoard();
            detectedOpeningSfxIndex = 0;
            lastPlayedOpeningSfxIndex = 0;
            board._RegenerateGrid();
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            gameOverMessage._Reset();
            if (timer.isStarted) { timer._ResetTimer(0); }
            startPositionSafetyPending = true;
            startPositionSafetyPasses = 4;
            _StabilizeStartingPosition();
            RequestSerialization();
        }

        public void _StabilizeStartingPosition()
        {
            if (!Networking.IsOwner(gameObject) || !startPositionSafetyPending) return;
            ClearStalePlayerSlots();
            if (GetPlayer(true) == null || GetPlayer(false) == null)
            {
                startPositionSafetyPending = false;
                startPositionSafetyPasses = 0;
                inProgress = false;
                timer._ResetTimer(0);
                board._ResetBoard();
                board._RegenerateGrid();
                SetLogText("Start cancelled: a player seat became invalid.");
                _RefreshUI();
                RequestSerialization();
                return;
            }

            board._RegenerateGrid();
            string startPlacement = board.currentRules.GetStartPlacement(startRank);
            if (board.GetPiecePlacement() != startPlacement)
            {
                board.ReadFENString(startPlacement);
                board._RegenerateGrid();
            }

            Piece[] pieces = board.GetAllPieces();
            foreach (Piece piece in pieces)
            {
                piece._StabilizeBoardPosition();
                piece._RequestSerialization();
            }
            board._RegenerateGrid();

            startPositionSafetyPasses--;
            if (startPositionSafetyPasses > 0)
            {
                SendCustomEventDelayedFrames(nameof(_StabilizeStartingPosition), 12);
                return;
            }

            startPositionSafetyPending = false;
            if (board.GetPiecePlacement() != startPlacement)
            {
                SetLogText("Start cancelled: board position could not be stabilized.");
                board._ResetBoard();
                _RefreshUI();
                RequestSerialization();
                return;
            }

            inProgress = true;
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            pgnWhiteName = whitePlayer == null ? "White" : whitePlayer.displayName;
            pgnBlackName = blackPlayer == null ? "Black" : blackPlayer.displayName;
            timer._StartCountDown(true);
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayClockHistory = GetClockSnapshot();
            _RefreshUI();
            UpdateBoardSnapshot();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayGameStartSfx));
            RequestSerialization();
        }
        [PublicAPI] public void _EndGame()
        {
            if (!CanLocalEndGame()) return;
            EndGameInternal(true);
        }

        private void EndGameInternal(bool clearPlayers)
        {

            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            startPositionSafetyPending = false;
            startPositionSafetyPasses = 0;
            inProgress = false;
            hasLastMove = false;
            drawOfferSide = 0;
            ChooseStartRank(); // a rematch in Chess 960 gets a new position
            board._ClearBoard();
            timer._ResetTimer(0);
            gameOverMessage._Reset();
            picker._Hide();
            if (clearPlayers)
            {
                isWhiteRegistered = false;
                isBlackRegistered = false;
                whitePlayerId = -1;
                blackPlayerId = -1;
            }
            UpdateBoardSnapshot();
            _RefreshUI();
            RequestSerialization();

        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            if (!Networking.IsOwner(gameObject)) return;

            if (!Utilities.IsValid(player))
            {
                if (ClearStalePlayerSlots())
                {
                    if (inProgress) EndGameInternal(true);
                    else
                    {
                        _RefreshUI();
                        RequestSerialization();
                    }
                }
                return;
            }

            bool wasWhite = isWhiteRegistered && whitePlayerId == player.playerId;
            bool wasBlack = isBlackRegistered && blackPlayerId == player.playerId;
            if (!wasWhite && !wasBlack)
            {
                if (ClearStalePlayerSlots())
                {
                    _RefreshUI();
                    RequestSerialization();
                }
                return;
            }

            if (wasWhite)
            {
                isWhiteRegistered = false;
                whitePlayerId = -1;
            }
            if (wasBlack)
            {
                isBlackRegistered = false;
                blackPlayerId = -1;
            }

            if (inProgress) EndGameInternal(true);
            else
            {
                _RefreshUI();
                RequestSerialization();
            }
        }
    }
}
