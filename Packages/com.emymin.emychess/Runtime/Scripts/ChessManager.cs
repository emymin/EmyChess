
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
        public string whitePlayerName = "";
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
        public string blackPlayerName = "";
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
        /// <summary>
        /// Server time at which the game on the table began, which tells one game from another.
        /// 0 while there is none to record: before the start, after an import and in Free Placement.
        /// </summary>
        [UdonSynced][HideInInspector] public int gameId;
        [UdonSynced][HideInInspector] public string pgnWhiteName = "";
        [UdonSynced][HideInInspector] public string pgnBlackName = "";
        [UdonSynced][HideInInspector] public string pgnDate = "";
        [UdonSynced][HideInInspector] public string pgnTimeControl = "";
        [UdonSynced][HideInInspector] public int replayPly;
        [UdonSynced][HideInInspector] public int replayPlyCount;
        /// <summary>
        /// The FEN of the starting position, then for every move only what it changed, because all
        /// of this is sent again after each move. Read it with <see cref="GetSnapshots"/>.
        /// </summary>
        [UdonSynced][HideInInspector] public string replayFenHistory = "";
        [UdonSynced][HideInInspector] public string replayMoveHistory = "";
        /// <summary>Both players' time at the start and after every move, in tenths of a second.</summary>
        [UdonSynced][HideInInspector] public string replayClockHistory = "";
        [UdonSynced][HideInInspector] public string whiteGraveyard = "";
        [UdonSynced][HideInInspector] public string blackGraveyard = "";
        [UdonSynced][HideInInspector] public int boardRevision;
        [UdonSynced][HideInInspector] public bool boardInitialized;
        [HideInInspector] public float boardScale = 1f;

        [Header("Player edges: element 0 is White, element 1 is Black")]
        [Tooltip("Shown while somebody sits there. The Play button takes the middle of the edge until then.")]
        public GameObject[] namePlates;
        public Text[] seatNames;
        public Text[] seatStatuses;
        public GameObject[] joinButtons;
        public GameObject[] startButtons;
        public GameObject[] drawButtons;
        public Text[] drawButtonLabels;
        public RectTransform[] drawFills;
        public GameObject[] resignButtons;
        public RectTransform[] resignFills;
        public GameObject[] rematchButtons;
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
        public GameObject resetButton;
        public RectTransform resetFill;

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
        public Slider boardScaleSlider;
        public Text boardScaleLabel;
        [Tooltip("Seconds Resign, Offer draw and Reset must be held before they run.")]
        public float holdDuration = 2f;

        private bool menuVisible;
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
        private RectTransform holdFill;
        private string holdEvent = "";
        private float holdStartedAt;
        private bool heldWhilePlaying;
        private const string BoardScalePlayerDataKey = "EmyChess.BoardScale.v1";
        private const float ReplaySerializationDebounceSeconds = 0.08f;
        private const float RegistrationInitialDelaySeconds = 0.35f;
        private const float RegistrationRetryDelaySeconds = 0.75f;
        private const byte MaximumRegistrationRequestAttempts = 12;

        public GameOverMessage gameOverMessage;
        public AfkWarning afkWarning;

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
        private const string EightEmptySquares = "11111111";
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

            bool isRunning = IsPlaying() && !IsPaused();
            anarchyControls_black.SetActive(anarchy && isRunning);
            anarchyControl_white.SetActive(anarchy && isRunning);
            endTurnButton_black.DisableInteractive = !(isPlayerBlack&&(!currentSide)&&isRunning&&!isViewingHistory&&!anarchy);
            endTurnButton_white.DisableInteractive = !(isPlayerWhite&&currentSide&&isRunning&&!isViewingHistory&&!anarchy);
            blackPiecePlacer.SetEnabled(localPlayerIsRegistered&&anarchy&&isRunning&&!isViewingHistory);
            blackPiecePlacer._Refresh();
            whitePiecePlacer.SetEnabled(localPlayerIsRegistered&&anarchy&&isRunning&&!isViewingHistory);
            whitePiecePlacer._Refresh();

            board._RefreshPositionIndicators();

            if (gameHasEnded || IsPaused())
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
            evalBarFill.fillAmount = amount;

            // White occupies the right side, black the left. Resize the solid
            // white image directly so its rounded parent mask keeps clean edges.
            RectTransform fillRect = evalBarFill.rectTransform;
            fillRect.anchorMin = new Vector2(1f - amount, 0f);
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }

        public void Update()
        {
            UpdateHold();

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
            bool canAct = IsPlaying() && !IsPaused() && !isViewingHistory;
            for (int seat = 0; seat < seatNames.Length; seat++)
            {
                bool white = seat == 0;
                VRCPlayerApi player = GetPlayer(white);
                bool mine = player != null && player == localPlayer;
                bool drawOfferedToMe = mine && canAct && drawOfferSide == (white ? 2 : 1);

                bool canReturn = IsSeatKeptFor(localPlayer, white);
                namePlates[seat].SetActive(player != null || (IsSeatKept(white) && !canReturn));
                seatNames[seat].text = GetSeatName(white);
                seatStatuses[seat].text = GetSeatStatus(white, mine, bothSeated, gameHasEnded, isViewingHistory);
                joinButtons[seat].SetActive(canReturn || (player == null && !inProgress));
                startButtons[seat].SetActive(mine && !inProgress && bothSeated);
                drawButtons[seat].SetActive(mine && canAct && !anarchy && !drawOfferedToMe);
                drawButtonLabels[seat].text = drawOfferSide == 0 ? "Offer draw" : "Cancel offer";
                resignButtons[seat].SetActive(mine && canAct);
                rematchButtons[seat].SetActive(mine && inProgress && gameHasEnded);
                drawPrompts[seat].SetActive(drawOfferedToMe);
                VRCPlayerApi opponent = GetPlayer(!white);
                drawPromptLabels[seat].text = (opponent == null ? "Your opponent" : opponent.displayName) + " offers a draw";
            }

            bool replayPage = replayModeVisible || (inProgress && isViewingHistory);
            menuPanel.SetActive(menuVisible);
            bool pgnPage = replayModeVisible && !menuVisible;
            pgnPanel.SetActive(pgnPage);
            if (pgnPage) SetPgnOutput(ExportPGN());
            bool canImport = CanImportPgn();
            pgnImportControls.SetActive(canImport);
            pgnImportClosed.SetActive(!canImport);
            replayPanel.SetActive(replayPage && !menuVisible);
            setupPanel.SetActive(!inProgress && !replayPage && !afkWarning.isOverdue);
            clockSetupButtons.SetActive(!inProgress);
            gameModeLabel.text = !inProgress ? "" : anarchy ? "Free placement" : chess960 ? "Chess 960" : "Standard mode";
            clearBoardPanel.SetActive(anarchy && canAct && localIsSeated && !replayPage && !menuVisible);
            standardModeMarker.SetActive(!anarchy && !chess960);
            chess960Marker.SetActive(chess960);
            freePlacementMarker.SetActive(anarchy);
            resetButton.SetActive(MayResetTable(localPlayer));
            undoButton.SetActive(localIsSeated && inProgress && !IsPaused() && replayPlyCount > 0 && replayPly == replayPlyCount);
            boardScaleLabel.text = "Board size " + Mathf.RoundToInt(boardScale * 100f) + "%";
            boardScaleSlider.interactable = localIsSeated || !inProgress;
            timer._SetStartingTimes(inProgress ? GetStartingTime(true) : 0f, inProgress ? GetStartingTime(false) : 0f);
        }

        private string GetSeatStatus(bool white, bool mine, bool bothSeated, bool gameHasEnded, bool isViewingHistory)
        {
            if (IsSeatKept(white)) return "Disconnected";
            if (GetPlayer(white) == null) return "";
            if (!inProgress) return !mine ? "" : bothSeated ? "Ready to start" : "Waiting for an opponent";
            if (gameHasEnded || isViewingHistory || anarchy || currentSide != white) return "";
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

        /// <summary>Starts filling a button. Its event runs once it has been held for the full time.</summary>
        private void BeginHold(RectTransform fill, string confirmedEvent)
        {
            _CancelHold();
            holdFill = fill;
            holdEvent = confirmedEvent;
            holdStartedAt = Time.time;
            heldWhilePlaying = IsPlaying();
        }

        private void UpdateHold()
        {
            if (holdFill == null) return;
            // The button can disappear while it is held, and a game that starts or ends meanwhile must survive.
            if (!holdFill.gameObject.activeInHierarchy || heldWhilePlaying != IsPlaying())
            {
                _CancelHold();
                return;
            }
            float progress = Mathf.Clamp01((Time.time - holdStartedAt) / holdDuration);
            holdFill.anchorMax = new Vector2(progress, 1f);
            if (progress < 1f) return;

            _CancelHold();
            SendCustomEvent(holdEvent);
        }

        [PublicAPI] public void _CancelHold()
        {
            if (holdFill == null) return;
            holdFill.anchorMax = new Vector2(0f, 1f);
            holdFill = null;
        }

        [PublicAPI] public void _HoldWhiteResign() { BeginHold(resignFills[0], nameof(_Resign)); }
        [PublicAPI] public void _HoldBlackResign() { BeginHold(resignFills[1], nameof(_Resign)); }
        [PublicAPI] public void _HoldWhiteDraw() { BeginHold(drawFills[0], nameof(_OfferDraw)); }
        [PublicAPI] public void _HoldBlackDraw() { BeginHold(drawFills[1], nameof(_OfferDraw)); }
        [PublicAPI] public void _HoldReset() { BeginHold(resetFill, nameof(_ResetTable)); }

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
            CacheOriginalBoardScale();
            if (boardScale <= 0f) boardScale = 1f;
            ApplyBoardScale();
            if (Networking.IsMaster && !boardInitialized)
            {
                Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
                SetSeat(true, null);
                SetSeat(false, null);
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
            board._RefreshPositionIndicators();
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

        /// <summary>Gives a seat to a player, or empties it if there is none.</summary>
        private void SetSeat(bool white, VRCPlayerApi player)
        {
            bool taken = player != null;
            int playerId = taken ? player.playerId : -1;
            string playerName = taken ? player.displayName : "";
            if (white)
            {
                isWhiteRegistered = taken;
                whitePlayerId = playerId;
                whitePlayerName = playerName;
            }
            else
            {
                isBlackRegistered = taken;
                blackPlayerId = playerId;
                blackPlayerName = playerName;
            }
        }

        /// <summary>The player of a seat, also while the seat waits for them to come back. Empty if nobody has it.</summary>
        public string GetSeatName(bool white) { return white ? whitePlayerName : blackPlayerName; }

        /// <summary>Whether this colour's player disconnected during a game. The seat waits for them until the table is reset.</summary>
        public bool IsSeatKept(bool white)
        {
            return IsPlaying() && (white ? isWhiteRegistered : isBlackRegistered) && GetPlayer(white) == null;
        }

        /// <summary>Whether a player can come back to the seat they lost. VRChat gives them a new id, so the name decides.</summary>
        public bool IsSeatKeptFor(VRCPlayerApi player, bool white)
        {
            return IsSeatKept(white) && player != null && player.displayName == GetSeatName(white);
        }

        /// <summary>While a player of the game is disconnected, nobody can move and the clock stands still.</summary>
        public bool IsPaused() { return IsSeatKept(true) || IsSeatKept(false); }

        /// <summary>Whether moves are possible at all, in the game or while the players look at earlier moves.</summary>
        public bool CanMovePieces() { return !IsPaused() && (IsPlaying() || IsReplayAnalysisActive()); }

        private bool MayTakeSeat(VRCPlayerApi player, bool white)
        {
            VRCPlayerApi occupant = GetPlayer(white);
            if (occupant != null) return occupant == player;
            return !IsSeatKept(white) || IsSeatKeptFor(player, white);
        }

        private bool ClearStaleSeat(bool white)
        {
            bool isEmpty = white ? !isWhiteRegistered && whitePlayerId == -1 : !isBlackRegistered && blackPlayerId == -1;
            if (isEmpty || GetPlayer(white) != null || IsSeatKept(white)) return false;
            SetSeat(white, null);
            return true;
        }

        private bool ClearStalePlayerSlots()
        {
            bool whiteCleared = ClearStaleSeat(true);
            return ClearStaleSeat(false) || whiteCleared;
        }

        /// <summary>
        /// Register the local player as the specified side
        /// </summary>
        /// <param name="white"></param>
        public void _RegisterPlayer(bool white)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;
            if (!MayTakeSeat(localPlayer, white)) return;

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

            if (!MayTakeSeat(requester, white))
            {
                RequestSerialization();
                return;
            }

            bool wasPaused = IsPaused();
            SetSeat(white, requester);
            if (wasPaused && !IsPaused()) TakeBackUnfinishedMove();
            _RefreshUI();
            RequestSerialization();
        }
        [PublicAPI] public void _RegisterWhite() { _RegisterPlayer(true); }
        [PublicAPI] public void _RegisterBlack() { _RegisterPlayer(false); }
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
            SetUpBoard(freePlacement, randomStart);
        }

        private void SetUpBoard(bool freePlacement, bool randomStart)
        {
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

            // _EndTurn has already switched the active side.
            if (!currentSide)
            {
                if (pgnMoveText != "") pgnMoveText += " ";
                pgnMoveText += fullmoveNumber.ToString() + ". " + pendingSan;
            }
            else
            {
                pgnMoveText += " " + pendingSan;
                fullmoveNumber++;
            }
            pendingSan = "";
        }

        /// <summary>Notes behind each move how much time its player had left, if the game had a clock.</summary>
        private string AddClockNotes(string moves)
        {
            // An imported game has no times of its own.
            if (gameId == 0 || GetStartingTime(true) <= 0f) return moves;
            string[] clocks = replayClockHistory.Split('|');
            string result = "";
            int ply = 0;
            foreach (string token in moves.Split(' '))
            {
                if (result != "") result += " ";
                result += token;
                if (token == "" || token.EndsWith(".")) continue;
                ply++;
                if (ply >= clocks.Length) continue;
                string tenths = clocks[ply].Split(',')[ply % 2 == 1 ? 0 : 1];
                result += " { [%clk " + FormatPgnClock(int.Parse(tenths) / 10f) + "] }";
            }
            return result;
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

        public string ExportPGN() { return BuildPgn(AddClockNotes(pgnMoveText)); }

        /// <summary>The PGN without the clock notes, which make up most of its length.</summary>
        public string ExportPgnWithoutClocks() { return BuildPgn(pgnMoveText); }

        private string BuildPgn(string moveText)
        {
            string result = GetPgnResult();
            // The names come from the record, because somebody else may have sat down since.
            string whiteName = pgnWhiteName == "" ? "White" : pgnWhiteName;
            string blackName = pgnBlackName == "" ? "Black" : pgnBlackName;
            string moves = moveText.Trim();
            string movetext = WrapPgnMovetext(moves == "" ? result : moves + " " + result);
            // Only a game that began from a shuffled first rank needs to state its start.
            string startFen = replayFenHistory.Split('|')[0];
            string firstRank = GetFirstRank(startFen);
            bool shuffled = firstRank != StandardStartRank && board.currentRules.IsChess960Rank(firstRank);
            string setup = shuffled ? "[Variant \"Chess960\"]\n[SetUp \"1\"]\n[FEN \"" + startFen + "\"]\n" : "";
            return "[Event \"VRChat EmyChess\"]\n" +
                   "[Site \"VRChat\"]\n" +
                   "[Date \"" + (pgnDate == "" ? "????.??.??" : pgnDate) + "\"]\n" +
                   "[Round \"?\"]\n" +
                   "[White \"" + EscapePgnTag(whiteName) + "\"]\n" +
                   "[Black \"" + EscapePgnTag(blackName) + "\"]\n" +
                   "[Result \"" + result + "\"]\n" +
                   "[TimeControl \"" + (pgnTimeControl == "" ? "?" : pgnTimeControl) + "\"]\n" +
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
        /// Keeps the PGN result on every client, so it survives the table being cleared and does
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
            gameId = 0;
            pgnWhiteName = "";
            pgnBlackName = "";
            pgnDate = "";
            pgnTimeControl = "";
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
        /// </summary>
        private bool CanImportPgn()
        {
            return !IsPlaying() && !startPositionSafetyPending && MayChangeTable(Networking.LocalPlayer);
        }

        private bool IsPlaying() { return inProgress && !IsGameFinished(); }

        /// <summary>Anyone at an empty table. Once someone sits there, only the seated players.</summary>
        private bool MayChangeTable(VRCPlayerApi player)
        {
            return player != null && (isRegistered(player) || (!isWhiteRegistered && !isBlackRegistered));
        }

        /// <summary>A table that waits for somebody who is away can be freed by everybody.</summary>
        private bool MayResetTable(VRCPlayerApi player)
        {
            return MayChangeTable(player) || afkWarning.isOverdue;
        }

        /// <summary>The number of moves made so far while one of the players has the move, otherwise -1.</summary>
        public int GetTurn() { return IsPlaying() && !anarchy ? replayPlyCount : -1; }

        /// <summary>Whether the table waits for the player of this colour. Without turns it waits for everybody who sits there.</summary>
        public bool IsAwaited(bool white)
        {
            return GetPlayer(white) != null && !IsPaused() && (GetTurn() < 0 || currentSide == white);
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
            if (inProgress) EndGameInternal(false);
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
            pgnDate = ExtractPgnTag(pgn, "Date");
            pgnTimeControl = ExtractPgnTag(pgn, "TimeControl");

            board._RegenerateGrid();
            string position = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayFenHistory = position;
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
                string nextPosition = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
                replayFenHistory += "|" + DescribeChange(position, nextPosition);
                replayClockHistory += "|" + GetClockSnapshot();
                position = nextPosition;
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
            string[] snapshots = GetSnapshots();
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
            // No position can stand on the board three times before eight moves without a capture or a pawn move.
            if (halfmoveClock < 8) return false;
            string[] snapshots = GetSnapshots();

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
            if (checkedKing && !checkmate) SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayCheckSfx));

            // Catat posisi untuk replay di tengah pertandingan
            string[] snapshots = GetSnapshots();
            replayFenHistory += "|" + DescribeChange(snapshots[snapshots.Length - 1],
                board.GetFENString(currentSide, halfmoveClock, fullmoveNumber));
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
            if (!inProgress || IsPaused() || localPlayer == null || !isRegistered(localPlayer) ||
                replayPlyCount <= 0 || replayFenHistory == "" || replayPly != replayPlyCount) return;

            // A pawn waiting for its promotion is not a recorded ply yet, so only
            // that unfinished move is taken back.
            TakeBackTo(board.GetPawnAwaitingPromotion() != null ? replayPlyCount : replayPlyCount - 1);
        }

        /// <summary>
        /// A player can disconnect in the middle of a move, for example before choosing a promotion.
        /// They choose their move again when they are back.
        /// </summary>
        private void TakeBackUnfinishedMove()
        {
            if (anarchy || IsReplayAnalysisActive()) return;
            if (board.GetPiecePlacement() != GetSnapshots()[replayPlyCount].Split(' ')[0]) TakeBackTo(replayPlyCount);
        }

        /// <summary>Goes back to a recorded position of the game and forgets everything after it.</summary>
        private void TakeBackTo(int targetPly)
        {
            string[] snapshots = GetSnapshots();
            if (replayPlyCount >= snapshots.Length) return;

            string currentFen = board.GetPiecePlacement();
            string targetFen = snapshots[targetPly];
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            importingPgn = true;
            if (!ApplyReplayPlacement(targetFen))
            {
                importingPgn = false;
                SetLogText("Undo failed to restore the previous position.");
                return;
            }
            importingPgn = false;

            RestoreCapturedStateForUndo(currentFen, targetFen);
            replayFenHistory = JoinHistory(replayFenHistory.Split('|'), targetPly + 1, "|");
            string[] moves = replayMoveHistory == "" ? new string[0] : replayMoveHistory.Split(';');
            replayMoveHistory = JoinHistory(moves, targetPly, ";");
            if (replayMoveHistory != "") replayMoveHistory += ";";
            if (targetPly < replayPlyCount)
            {
                TrimLastPgnMove();
                RestoreClockForUndo(targetPly);
            }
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

        /// <summary>The FEN of every position of the game, the starting position first.</summary>
        private string[] GetSnapshots()
        {
            string[] snapshots = replayFenHistory.Split('|');
            string[] start = snapshots[0].Split(' ');
            if (start.Length < 6) return snapshots;

            string squares = ExpandPlacement(start[0]);
            bool whiteBegins = start[1] == "w";
            int halfMoves = int.Parse(start[5]) * 2 + (whiteBegins ? 0 : 1);
            for (int ply = 1; ply < snapshots.Length; ply++)
            {
                string[] change = snapshots[ply].Split(' ');
                for (int i = 0; i < change[0].Length; i += 2)
                {
                    int square = change[0][i] - '0';
                    squares = squares.Substring(0, square) + change[0].Substring(i + 1, 1) + squares.Substring(square + 1);
                }
                snapshots[ply] = ShortenPlacement(squares) + ((ply % 2 == 0) == whiteBegins ? " w " : " b ") +
                                 change[1] + " " + change[2] + " " + change[3] + " " + (halfMoves + ply) / 2;
            }
            return snapshots;
        }

        /// <summary>
        /// What <see cref="GetSnapshots"/> needs to get from one FEN to the next: the changed squares,
        /// each as one character for the square and one for what stands there now, then the castling
        /// rights, the en passant square and the halfmove clock.
        /// </summary>
        private string DescribeChange(string before, string after)
        {
            string[] fields = after.Split(' ');
            string oldSquares = ExpandPlacement(before.Split(' ')[0]);
            string newSquares = ExpandPlacement(fields[0]);
            string changed = "";
            for (int i = 0; i < newSquares.Length; i++)
            {
                if (newSquares[i] != oldSquares[i]) changed += ((char)('0' + i)).ToString() + newSquares.Substring(i, 1);
            }
            return changed + " " + fields[2] + " " + fields[3] + " " + fields[4];
        }

        /// <summary>Writes each empty square of a FEN as its own "1", so that every square has a fixed place.</summary>
        private string ExpandPlacement(string placement)
        {
            for (int run = 8; run > 1; run--) placement = placement.Replace(run.ToString(), EightEmptySquares.Substring(8 - run));
            return placement;
        }

        private string ShortenPlacement(string placement)
        {
            for (int run = 8; run > 1; run--) placement = placement.Replace(EightEmptySquares.Substring(8 - run), run.ToString());
            return placement;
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
            string[] tokens = pgnMoveText.Split(' ');
            int count = tokens.Length - 1;
            // The number in front of a White move goes with it.
            if (count > 0 && tokens[count - 1].EndsWith(".")) count--;
            pgnMoveText = JoinHistory(tokens, count, " ");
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
            return Mathf.RoundToInt(timer.timeWhite * 10f) + "," + Mathf.RoundToInt(timer.timeBlack * 10f);
        }

        private void RestoreClockForUndo(int targetPly)
        {
            if (replayClockHistory == "") return;
            string[] clocks = replayClockHistory.Split('|');
            if (targetPly >= clocks.Length) return;
            string[] values = clocks[targetPly].Split(',');
            timer._RestoreClockState(int.Parse(values[0]) / 10f, int.Parse(values[1]) / 10f, targetPly % 2 == 0);
            replayClockHistory = JoinHistory(clocks, targetPly + 1, "|");
        }

        /// <summary>Seconds a side had on the clock when the current game started.</summary>
        private float GetStartingTime(bool white)
        {
            string[] clock = replayClockHistory.Split('|')[0].Split(',');
            return clock.Length < 2 ? 0f : int.Parse(clock[white ? 0 : 1]) / 10f;
        }

        /// <summary>The time control as PGN writes it: seconds, "-" for none and "?" if the players differ.</summary>
        private string GetTimeControl()
        {
            if (timer.timeWhite != timer.timeBlack) return "?";
            if (timer.timeWhite <= 0f) return "-";
            string increment = timer.incrementSeconds > 0f ? "+" + Mathf.RoundToInt(timer.incrementSeconds) : "";
            return Mathf.RoundToInt(timer.timeWhite) + increment;
        }

        /// <summary>Today as PGN writes it, from the clock that all players share.</summary>
        private string GetDate()
        {
            System.DateTime now = Networking.GetNetworkDateTime();
            return now.Year.ToString("D4") + "." + now.Month.ToString("D2") + "." + now.Day.ToString("D2");
        }

        /// <summary>Ends the game and starts a new one with the same players and time control.</summary>
        [PublicAPI] public void _Rematch()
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

        /// <summary>
        /// Puts the table back to how it is when the world loads: empty seats, starting
        /// position, Standard mode, no time and no record. Players also leave this way.
        /// </summary>
        [PublicAPI] public void _ResetTable()
        {
            if (!MayResetTable(Networking.LocalPlayer)) return;
            replayModeVisible = false;
            menuVisible = false;
            EndGameInternal(true);
            timer.incrementSeconds = 0f;
            SetUpBoard(false, false);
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
            gameId = anarchy ? 0 : Networking.GetServerTimeInMilliseconds();
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            pgnWhiteName = whitePlayer == null ? "White" : whitePlayer.displayName;
            pgnBlackName = blackPlayer == null ? "Black" : blackPlayer.displayName;
            pgnDate = GetDate();
            pgnTimeControl = GetTimeControl();
            timer._StartCountDown(true);
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayClockHistory = GetClockSnapshot();
            _RefreshUI();
            UpdateBoardSnapshot();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayGameStartSfx));
            RequestSerialization();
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
                SetSeat(true, null);
                SetSeat(false, null);
            }
            UpdateBoardSnapshot();
            _RefreshUI();
            RequestSerialization();

        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            _ReplaceSleepingOwners();
            if (!Networking.IsOwner(gameObject)) return;

            // The leaving player can still be listed at this point, so their seat is found by id.
            if (Utilities.IsValid(player))
            {
                if (whitePlayerId == player.playerId) whitePlayerId = -1;
                if (blackPlayerId == player.playerId) blackPlayerId = -1;
            }
            FreeAbandonedSeats();
        }

        /// <summary>
        /// VRChat does not promise whether the objects of a leaving player change hands before or
        /// after OnPlayerLeft, so the new owner looks at the seats again.
        /// </summary>
        public override void OnOwnershipTransferred(VRCPlayerApi newOwner)
        {
            _ReplaceSleepingOwners();
            if (Networking.IsOwner(gameObject)) FreeAbandonedSeats();
        }

        public override void OnPlayerSuspendChanged(VRCPlayerApi player)
        {
            _ReplaceSleepingOwners();
        }

        /// <summary>
        /// Empties the seats of players who are gone. During a game the seats are kept instead, and
        /// the game is paused until they come back or somebody resets the table.
        /// </summary>
        private void FreeAbandonedSeats()
        {
            bool changed = ClearStalePlayerSlots();
            if (changed && inProgress)
            {
                EndGameInternal(true);
                return;
            }
            if (!changed && !IsPaused()) return;
            _RefreshUI();
            RequestSerialization();
        }

        /// <summary>
        /// A headset that sleeps or shows another app runs no scripts and answers no events. Without
        /// this, nobody could sit down at a table it owns and the clock would stand still.
        /// </summary>
        public void _ReplaceSleepingOwners()
        {
            bool tableSleeps = HasSleepingOwner(gameObject);
            bool clockSleeps = HasSleepingOwner(timer.gameObject);
            if (!tableSleeps && !clockSleeps) return;

            // Everybody gets here, but only the first player who is awake takes over.
            VRCPlayerApi[] players = VRCPlayerApi.GetPlayers(new VRCPlayerApi[VRCPlayerApi.GetPlayerCount()]);
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            foreach (VRCPlayerApi player in players)
            {
                if (Utilities.IsValid(player) && !player.isSuspended && player.playerId < localPlayer.playerId) return;
            }
            if (tableSleeps) Networking.SetOwner(localPlayer, gameObject);
            if (clockSleeps) Networking.SetOwner(localPlayer, timer.gameObject);
        }

        private bool HasSleepingOwner(GameObject target)
        {
            VRCPlayerApi owner = Networking.GetOwner(target);
            return Utilities.IsValid(owner) && owner.isSuspended;
        }
    }
}
