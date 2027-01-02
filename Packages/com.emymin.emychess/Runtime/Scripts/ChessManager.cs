using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;
using Emychess.Misc;
using Emychess.Interactions;
using JetBrains.Annotations;

namespace Emychess
{
    /// <summary>
    /// Runs the game: who plays, whose turn it is, what is recorded and what the buttons do.
    /// </summary>
    /// <remarks>
    /// This is the only place that syncs the game. <see cref="syncedFen"/> says where the pieces stand, and
    /// every player's <see cref="Board"/> is set up from it. Whoever changes something becomes the owner
    /// and sends everything at once, see <see cref="PublishPosition"/>.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class ChessManager : UdonSharpBehaviour
    {
        public Board board;
        public Timer timer;
        public PromotionPicker picker;

        #region Synced state
        /// <summary>Carries the seat request of whoever wants to play White. See <see cref="_RegisterPlayer"/>.</summary>
        public PlayerHolder whitePlayerHolder;
        [UdonSynced][HideInInspector] public bool isWhiteRegistered;
        [UdonSynced][HideInInspector] public int whitePlayerId = -1;
        [UdonSynced][HideInInspector] public string whitePlayerName = "";
        [UdonSynced][HideInInspector] public int whiteSeatRequestNonce;
        public PlayerHolder blackPlayerHolder;
        [UdonSynced][HideInInspector] public bool isBlackRegistered;
        [UdonSynced][HideInInspector] public int blackPlayerId = -1;
        [UdonSynced][HideInInspector] public string blackPlayerName = "";
        [UdonSynced][HideInInspector] public int blackSeatRequestNonce;

        /// <summary>A game is on the table. It stays there after its result until the players leave, rematch or reset.</summary>
        [UdonSynced][HideInInspector] public bool inProgress;
        /// <summary>White has the move.</summary>
        [UdonSynced][HideInInspector] public bool currentSide;
        /// <summary>Free Placement: no turns and no rules.</summary>
        [UdonSynced][HideInInspector] public bool anarchy;
        /// <summary>Chess 960 is selected: random starting positions, and the king castles by moving onto its rook.</summary>
        [UdonSynced][HideInInspector] public bool chess960;
        /// <summary>Puzzle mode: one player solves puzzles until the time for one is up, see <see cref="PuzzleRush"/>.</summary>
        [UdonSynced][HideInInspector] public bool puzzles;
        /// <summary>One of the difficulties in <see cref="PuzzleRush"/></summary>
        [UdonSynced][HideInInspector] public int puzzleDifficulty;
        /// <summary>The seat of the player who solves, true for White's. They get both colours, depending on the puzzle.</summary>
        [UdonSynced][HideInInspector] public bool solverSeat;
        [UdonSynced][HideInInspector] public bool solverPlaysWhite;
        [UdonSynced][HideInInspector] public int puzzleScore;
        /// <summary>The high score of the solver in this difficulty.</summary>
        [UdonSynced][HideInInspector] public int puzzleBestScore;
        /// <summary>White's first rank at the start of the game, a-file first. Black mirrors it.</summary>
        [UdonSynced][HideInInspector] public string startRank = Notation.StandardRank;
        /// <summary>0: no offer, 1: White offered, 2: Black offered.</summary>
        [UdonSynced][HideInInspector] public byte drawOfferSide;

        /// <summary>The squares of the last move, in the order of <see cref="Board.grid"/>.</summary>
        [UdonSynced][HideInInspector] public bool hasLastMove;
        [UdonSynced][HideInInspector] public byte lastMoveFrom;
        [UdonSynced][HideInInspector] public byte lastMoveTo;

        /// <summary>The position on the board. Empty until the first player has set up the table.</summary>
        [UdonSynced][HideInInspector] public string syncedFen = "";
        /// <summary>Half moves since the last capture or pawn move.</summary>
        [UdonSynced][HideInInspector] public int halfmoveClock;
        [UdonSynced][HideInInspector] public int fullmoveNumber = 1;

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

        /// <summary>The move that is shown. Less than <see cref="replayPlyCount"/> while the players look at earlier moves.</summary>
        [UdonSynced][HideInInspector] public int replayPly;
        [UdonSynced][HideInInspector] public int replayPlyCount;
        /// <summary>
        /// The moves that were tried out from the recorded position at <see cref="replayPly"/>, each as "|from,to,FEN after it".
        /// Empty while the recorded game itself is on the board.
        /// </summary>
        [UdonSynced][HideInInspector] public string triedMoves = "";
        /// <summary>
        /// The FEN of the starting position, then for every move only what it changed, because all
        /// of this is sent again after each move. Read it with <see cref="GetSnapshots"/>.
        /// </summary>
        [UdonSynced][HideInInspector] public string replayFenHistory = "";
        /// <summary>The squares of every move, such as "12,28;".</summary>
        [UdonSynced][HideInInspector] public string replayMoveHistory = "";
        /// <summary>Both players' time at the start and after every move, in tenths of a second.</summary>
        [UdonSynced][HideInInspector] public string replayClockHistory = "";
        /// <summary>The letters of the white and black pieces that were captured.</summary>
        [UdonSynced][HideInInspector] public string whiteGraveyard = "";
        [UdonSynced][HideInInspector] public string blackGraveyard = "";
        #endregion

        #region Scene references and settings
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
        public Text[] rematchButtonLabels;
        public Stool[] stools;

        [Header("Above the middle of the board: the game modes until the game starts")]
        public GameObject setupPanel;
        public GameObject standardModeMarker;
        public GameObject chess960Marker;
        public GameObject freePlacementMarker;
        public GameObject puzzleMarker;
        [Tooltip("Shows in puzzle mode: easy, medium and hard. The marker of the chosen one shows.")]
        public GameObject difficultyButtons;
        public GameObject[] difficultyMarkers;

        [Header("Above the middle of the board: a draw offer of the opponent")]
        public GameObject drawPrompt;
        public Text drawPromptLabel;

        [Header("Clock side")]
        [Tooltip("Buttons that change the time and the increment.")]
        public GameObject clockSetupButtons;
        public Text gameModeLabel;
        public GameObject resetBoardPanel;
        public GameObject resetButton;
        public RectTransform resetFill;

        [Header("Above the middle of the board: replay and PGN page")]
        public GameObject replayPanel;
        [Tooltip("Takes back a move that was tried out in the replay.")]
        public Button replayUndoButton;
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

        [Header("Captured pieces")]
        [Tooltip("Miniature captured-piece objects. Their names must start with P, N, B, R or Q.")]
        public GameObject[] whiteGraveyardPieces;
        public GameObject[] blackGraveyardPieces;
        [Tooltip("Distance between captured pieces. They fill rows of eight.")]
        public float graveyardSpacing = 0.76f;

        [Header("Board resize")]
        [Tooltip("The board with its frame and pieces. The table and the clock keep their size.")]
        public Transform boardScaleRoot;
        public float minimumBoardScale = 0.6f;
        public float maximumBoardScale = 1f;

        [Header("SFX slots")]
        [Tooltip("One spatial AudioSource used for game-wide one-shot SFX.")]
        public AudioSource sfxAudioSource;
        public AudioClip gameStartSfx;
        public AudioClip checkSfx;
        public AudioClip winSfx;
        [Tooltip("Played when a game ends in checkmate.")]
        public AudioClip checkmateSfx;
        public AudioClip drawSfx;
        [Tooltip("Played when a player offers a draw.")]
        public AudioClip offerDrawSfx;
        public AudioClip promotionSfx;
        public AudioClip invalidPgnSfx;

        public GameOverMessage gameOverMessage;
        public AfkWarning afkWarning;
        public PuzzleRush puzzleRush;

        [Header("Eval bar")]
        [Tooltip("The white part of the bar. It grows from the right.")]
        public Image evalBarFill;
        public Text evalBarText;
        [Tooltip("The advantage in pawns that fills the whole bar.")]
        public int evalBarMaxRange = 15;
        [Tooltip("Seconds used to animate the bar to its new evaluation.")]
        public float evalBarAnimationDuration = 0.4f;

        [Header("Free Placement")]
        [Tooltip("Holds the spare pieces that stand in the graveyards in Free Placement.")]
        public GameObject sparePieces;
        public PiecePlacer[] piecePlacers;
        [Tooltip("Hidden in Free Placement, where no time runs and it would cover White's spare pieces.")]
        public GameObject clock;
        #endregion

        #region Local state
        /// <summary>The position that stands on this player's board.</summary>
        private string shownFen = "";
        /// <summary>The move being made, as the PGN writes it, until the turn ends.</summary>
        private string pendingSan = "";
        private string[] knownSnapshots;
        private string knownHistory = "";

        private const float SendRetryDelay = 0.5f;
        private const int MaximumSendRetries = 3;
        private int failedSends;
        private const float ReplaySendDelay = 0.08f;
        private int waitingReplaySends;

        private const float FirstSeatRequestDelay = 0.35f;
        private const float SeatRequestInterval = 0.75f;
        private const int MaximumSeatRequests = 12;
        /// <summary>The seat this player asks for. 0: none, 1: White, 2: Black.</summary>
        private int requestedSeat;
        private int seatRequests;

        private bool menuVisible;
        private bool replayModeVisible;
        private string shownPgn = "";
        private string shownCaptures = "";
        private RectTransform holdFill;
        private string holdEvent = "";
        private float holdStartedAt;
        private bool heldWhilePlaying;

        private const string BoardScaleKey = "EmyChess.BoardScale.v1";
        /// <summary>Only for this player, and kept for their next visit.</summary>
        [HideInInspector] public float boardScale = 1f;
        private Vector3 originalBoardScale;
        private Vector3 originalBoardPosition;
        private Vector3 originalBoardCenter;
        private bool boardScaleRestored;
        private bool boardScaleChanged;
        private bool shownTurned;

        private const string PieceLetters = "PNBRQ";
        /// <summary>The squares of a position that no move led to.</summary>
        private const string NoMove = "0,0";
        private int[] pieceValues = { 1, 3, 3, 5, 9 };
        private float evalBarStart;
        private float evalBarTarget = 0.5f;
        private float evalBarElapsed;
        private bool evalBarAnimating;
        #endregion

        #region Starting and syncing
        public void Start()
        {
            board._Initialize();
            RememberBoardPlace();
            PlaceBoard();
            SetLogText("");
            if (Networking.IsMaster && syncedFen == "") SetUpBoard();
            else _RefreshUI();
        }

        public override void OnDeserialization()
        {
            if (syncedFen != shownFen)
            {
                shownFen = syncedFen;
                board._SetUpPosition(syncedFen);
            }
            // Close the chooser if another player's action took the pawn away.
            if (board.GetPawnAwaitingPromotion() == null) picker._Hide();
            _RefreshUI();
        }

        /// <summary>Makes the position on this player's board the one of the table and sends it to everybody.</summary>
        private void PublishPosition()
        {
            SavePosition();
            PublishState();
        }

        private void SavePosition()
        {
            syncedFen = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            shownFen = syncedFen;
        }

        private void PublishState()
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            _RefreshUI();
            RequestSerialization();
        }

        public override void OnPostSerialization(SerializationResult result)
        {
            failedSends = result.success ? 0 : failedSends + 1;
            if (failedSends > 0 && failedSends <= MaximumSendRetries) SendCustomEventDelayedSeconds(nameof(_SendAgain), SendRetryDelay);
        }

        public void _SendAgain()
        {
            if (Networking.IsOwner(gameObject)) RequestSerialization();
        }

        /// <summary>Somebody who clicks through the moves quickly sends only the last one, not every position on the way.</summary>
        private void SendAfterReplay()
        {
            waitingReplaySends++;
            SendCustomEventDelayedSeconds(nameof(_SendReplay), ReplaySendDelay);
        }

        public void _SendReplay()
        {
            waitingReplaySends--;
            if (waitingReplaySends == 0) _SendAgain();
        }

        /// <summary>The owner decides, so that two players who press something at once cannot contradict each other.</summary>
        private void AskOwner(string ownerEvent)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, ownerEvent);
        }

        private void PlayForEveryone(string soundEvent)
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, soundEvent);
        }
        #endregion

        #region State of the game
        public bool IsGameFinished() { return gameOverMessage.gameOverState != GameOverMessage.NotOver; }

        private bool IsPlaying() { return inProgress && !IsGameFinished(); }

        /// <summary>While a player of the game is disconnected, nobody can move and the clock stands still.</summary>
        public bool IsPaused() { return IsSeatKept(true) || IsSeatKept(false); }

        /// <summary>The players look at earlier moves or at a finished game. Moves are only tried out then, not recorded.</summary>
        public bool IsReplayAnalysisActive()
        {
            return replayPlyCount > 0 && (replayPly < replayPlyCount || !IsPlaying() || pgnResult != "*");
        }

        /// <summary>Whether the last recorded position is on the board, not an earlier one or a move that is only tried out.</summary>
        public bool IsAtLastMove() { return replayPly == replayPlyCount && triedMoves == ""; }

        /// <summary>Whether moves are possible at all, in the game or to try them out in the replay.</summary>
        public bool CanMovePieces()
        {
            return !IsPaused() && (IsPlaying() || IsReplayAnalysisActive());
        }

        /// <summary>Whether the local player can take the pieces of a side now.</summary>
        private bool MayMovePieces(bool white)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!CanMovePieces() || !isRegistered(localPlayer)) return false;
            if (anarchy) return true;
            if (white != currentSide || board.GetPawnAwaitingPromotion() != null) return false;
            if (puzzles) return white == solverPlaysWhite && GetPlayer(solverSeat) == localPlayer;
            return IsReplayAnalysisActive() || GetPlayer(white) == localPlayer;
        }

        /// <summary>The number of moves made so far while one of the players has the move, otherwise -1.</summary>
        public int GetTurn() { return IsPlaying() && !anarchy ? replayPlyCount : -1; }

        /// <summary>Whether the table waits for the player of this colour. Without turns it waits for everybody who sits there.</summary>
        public bool IsAwaited(bool white)
        {
            return GetPlayer(white) != null && !IsPaused() && (GetTurn() < 0 || white == (puzzles ? solverSeat : currentSide));
        }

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

        /// <summary>A PGN replaces the board, so it can only be loaded while no game is on.</summary>
        private bool CanImportPgn()
        {
            return !IsPlaying() && MayChangeTable(Networking.LocalPlayer);
        }

        /// <summary>In the replay only tried moves can be taken back, so a finished game keeps its result.</summary>
        private bool CanUndo()
        {
            if (!CanMovePieces() || !isRegistered(Networking.LocalPlayer)) return false;
            if (!IsReplayAnalysisActive()) return replayPlyCount > 0;
            return triedMoves != "" || board.GetPawnAwaitingPromotion() != null;
        }
        #endregion

        #region Seats
        /// <summary>The player of a seat, null if nobody sits there or they are disconnected.</summary>
        public VRCPlayerApi GetPlayer(bool white)
        {
            int playerId = white ? whitePlayerId : blackPlayerId;
            if (playerId < 0) return null;
            VRCPlayerApi player = VRCPlayerApi.GetPlayerById(playerId);
            return Utilities.IsValid(player) ? player : null;
        }

        public bool isRegistered(VRCPlayerApi player)
        {
            return player != null && (GetPlayer(true) == player || GetPlayer(false) == player);
        }

        /// <summary>The player of a seat, also while the seat waits for them to come back. Empty if nobody has it.</summary>
        public string GetSeatName(bool white) { return white ? whitePlayerName : blackPlayerName; }

        /// <summary>Whether this colour's player disconnected during a game. The seat waits for them until the table is reset.</summary>
        public bool IsSeatKept(bool white)
        {
            return IsPlaying() && !puzzles && (white ? isWhiteRegistered : isBlackRegistered) && GetPlayer(white) == null;
        }

        /// <summary>Whether a player can come back to the seat they lost. VRChat gives them a new id, so the name decides.</summary>
        public bool IsSeatKeptFor(VRCPlayerApi player, bool white)
        {
            return IsSeatKept(white) && player != null && player.displayName == GetSeatName(white);
        }

        private bool MayTakeSeat(VRCPlayerApi player, bool white)
        {
            VRCPlayerApi occupant = GetPlayer(white);
            if (occupant != null) return occupant == player;
            return !IsSeatKept(white) || IsSeatKeptFor(player, white);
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
                return;
            }
            isBlackRegistered = taken;
            blackPlayerId = playerId;
            blackPlayerName = playerName;
        }

        private void ClearSeats()
        {
            SetSeat(true, null);
            SetSeat(false, null);
        }

        private bool ClearAbandonedSeat(bool white)
        {
            bool registered = white ? isWhiteRegistered : isBlackRegistered;
            if (!registered || GetPlayer(white) != null || IsSeatKept(white)) return false;
            SetSeat(white, null);
            return true;
        }

        private bool ClearAbandonedSeats()
        {
            bool whiteCleared = ClearAbandonedSeat(true);
            return ClearAbandonedSeat(false) || whiteCleared;
        }

        [PublicAPI] public void _RegisterWhite() { _RegisterPlayer(true); }
        [PublicAPI] public void _RegisterBlack() { _RegisterPlayer(false); }

        /// <summary>
        /// Asks for a seat for the local player. The request travels in a <see cref="PlayerHolder"/> and is repeated
        /// until the owner of the table has answered it, because it can arrive later than the event that announces it.
        /// </summary>
        public void _RegisterPlayer(bool white)
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer) || !MayTakeSeat(localPlayer, white)) return;

            GetPlayerHolder(white)._BeginSeatRequest();
            if (Networking.IsOwner(gameObject))
            {
                AnswerSeatRequest(white);
                return;
            }
            requestedSeat = white ? 1 : 2;
            seatRequests = 0;
            SetLogText(white ? "Requesting White seat..." : "Requesting Black seat...");
            SendCustomEventDelayedSeconds(nameof(_RequestSeat), FirstSeatRequestDelay);
        }

        private PlayerHolder GetPlayerHolder(bool white) { return white ? whitePlayerHolder : blackPlayerHolder; }

        public void _RequestSeat()
        {
            if (requestedSeat == 0) return;
            bool white = requestedSeat == 1;
            if (GetPlayer(white) == Networking.LocalPlayer)
            {
                StopSeatRequest(white ? "Joined White." : "Joined Black.");
                return;
            }
            if (seatRequests >= MaximumSeatRequests)
            {
                StopSeatRequest("Seat request timed out. Please try again.");
                return;
            }

            seatRequests++;
            GetPlayerHolder(white)._RetrySeatRequest();
            AskOwner(white ? nameof(CommitWhiteRegistrationOwner) : nameof(CommitBlackRegistrationOwner));
            SendCustomEventDelayedSeconds(nameof(_RequestSeat), SeatRequestInterval);
        }

        private void StopSeatRequest(string message)
        {
            requestedSeat = 0;
            SetLogText(message);
        }

        public void CommitWhiteRegistrationOwner() { AnswerSeatRequest(true); }
        public void CommitBlackRegistrationOwner() { AnswerSeatRequest(false); }

        private void AnswerSeatRequest(bool white)
        {
            if (!Networking.IsOwner(gameObject)) return;
            PlayerHolder holder = GetPlayerHolder(white);
            int nonce = holder.requestNonce;
            if (nonce == 0 || nonce == (white ? whiteSeatRequestNonce : blackSeatRequestNonce)) return;
            VRCPlayerApi requester = VRCPlayerApi.GetPlayerById(holder.requesterPlayerId);
            if (!Utilities.IsValid(requester) || Networking.GetOwner(holder.gameObject) != requester) return;

            // A refused request counts as answered too, so that a late event cannot bring it up again.
            if (white) whiteSeatRequestNonce = nonce;
            else blackSeatRequestNonce = nonce;
            if (MayTakeSeat(requester, white)) TakeSeat(white, requester);
            PublishState();
        }

        private void TakeSeat(bool white, VRCPlayerApi player)
        {
            bool wasPaused = IsPaused();
            SetSeat(white, player);
            // Somebody who left before choosing a promotion makes the whole move again.
            if (wasPaused && !IsPaused() && !IsReplayAnalysisActive() && board.GetPawnAwaitingPromotion() != null) TakeBackTo(replayPlyCount);
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (!Networking.IsOwner(gameObject)) return;
            FreeAbandonedSeats();
            RequestSerialization();
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            _ReplaceSleepingOwners();
            if (!Networking.IsOwner(gameObject)) return;

            // The leaving player can still be listed at this point, so their seat is found by id.
            bool valid = Utilities.IsValid(player);
            if (valid && whitePlayerId == player.playerId) whitePlayerId = -1;
            if (valid && blackPlayerId == player.playerId) blackPlayerId = -1;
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
            bool cleared = ClearAbandonedSeats();
            if (!cleared && !IsPaused()) return;
            bool solverIsHere = puzzles && GetPlayer(solverSeat) != null;
            if (!cleared || !inProgress || solverIsHere)
            {
                PublishState();
                return;
            }
            ClearSeats();
            StopGame();
            board._ClearBoard();
            PublishPosition();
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
        #endregion

        #region Starting and ending a game
        [PublicAPI] public void _SetStandardGameMode() { RequestGameMode(nameof(SetStandardGameModeOwner)); }
        [PublicAPI] public void _SetChess960GameMode() { RequestGameMode(nameof(SetChess960GameModeOwner)); }
        [PublicAPI] public void _SetFreePlacementGameMode() { RequestGameMode(nameof(SetFreePlacementGameModeOwner)); }
        [PublicAPI] public void _SetPuzzleGameMode() { RequestGameMode(nameof(SetPuzzleGameModeOwner)); }
        public void SetStandardGameModeOwner() { SelectGameMode(false, false, false); }
        public void SetChess960GameModeOwner() { SelectGameMode(false, true, false); }
        public void SetFreePlacementGameModeOwner() { SelectGameMode(true, false, false); }
        public void SetPuzzleGameModeOwner() { SelectGameMode(false, false, true); }

        private void RequestGameMode(string ownerEvent)
        {
            if (!inProgress && isRegistered(Networking.LocalPlayer)) ChooseForEveryone(ownerEvent);
        }

        /// <summary>The choice shows at once to the player who makes it. If somebody else owns the table, they repeat it for everybody.</summary>
        private void ChooseForEveryone(string ownerEvent)
        {
            SendCustomEvent(ownerEvent);
            if (!Networking.IsOwner(gameObject)) AskOwner(ownerEvent);
        }

        /// <summary>Only remembers the mode. The board and the clock stay as they are until the game starts.</summary>
        private void SelectGameMode(bool freePlacement, bool randomStart, bool puzzleRun)
        {
            if (inProgress) return;
            SetMode(freePlacement, randomStart, puzzleRun);
            ShowChoice();
        }

        private void SetMode(bool freePlacement, bool randomStart, bool puzzleRun)
        {
            anarchy = freePlacement;
            chess960 = randomStart;
            puzzles = puzzleRun;
        }

        private void ShowChoice()
        {
            if (Networking.IsOwner(gameObject)) PublishState();
            else _RefreshUI();
        }

        /// <summary>Puts the pieces on their normal squares before a game.</summary>
        private void SetUpBoard()
        {
            startRank = Notation.StandardRank;
            // The previous game ends here: its record would treat the new position as a replay.
            ResetGameRecord();
            board._ResetBoard();
            PublishPosition();
        }

        /// <summary>Forgets the previous game.</summary>
        private void ResetGameRecord()
        {
            ResetMoves();
            gameId = 0;
            pgnWhiteName = "";
            pgnBlackName = "";
            pgnDate = "";
            pgnTimeControl = "";
            replayClockHistory = "";
            currentSide = true;
        }

        private void ResetMoves()
        {
            hasLastMove = false;
            drawOfferSide = 0;
            whiteGraveyard = "";
            blackGraveyard = "";
            pendingSan = "";
            pgnMoveText = "";
            pgnResult = "*";
            replayPly = 0;
            replayPlyCount = 0;
            triedMoves = "";
            replayFenHistory = "";
            replayMoveHistory = "";
            halfmoveClock = 0;
            fullmoveNumber = 1;
        }

        /// <summary>Begins the record with the position on the board.</summary>
        private void BeginHistory()
        {
            replayFenHistory = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
        }

        [PublicAPI] public void _StartGame()
        {
            if (inProgress) return;
            if (puzzles) StartPuzzles();
            else AskOwner(nameof(StartGameOwner));
        }

        public void StartGameOwner()
        {
            if (!Networking.IsOwner(gameObject) || inProgress || puzzles) return;
            ClearAbandonedSeats();
            VRCPlayerApi whitePlayer = GetPlayer(true);
            VRCPlayerApi blackPlayer = GetPlayer(false);
            if (whitePlayer == null || blackPlayer == null)
            {
                SetLogText("Start cancelled: both player seats must be valid.");
                PublishState();
                return;
            }

            PrepareGame();
            startRank = chess960 ? board.currentRules.GetChess960Rank(Random.Range(0, 960)) : Notation.StandardRank;
            board._ResetBoard();
            gameId = anarchy ? 0 : Networking.GetServerTimeInMilliseconds();
            pgnWhiteName = whitePlayer.displayName;
            pgnBlackName = blackPlayer.displayName;
            pgnDate = GetDate();
            pgnTimeControl = GetTimeControl();
            timer._StartCountDown(true);
            BeginHistory();
            replayClockHistory = GetClocks();
            PlayForEveryone(nameof(PlayGameStartSfx));
            PublishPosition();
        }

        private void PrepareGame()
        {
            replayModeVisible = false;
            menuVisible = false;
            ResetGameRecord();
            gameOverMessage._Reset();
            inProgress = true;
        }

        /// <summary>Takes the game off the table. Its record stays until the next one begins.</summary>
        private void StopGame()
        {
            inProgress = false;
            hasLastMove = false;
            drawOfferSide = 0;
            timer._ResetTimer(0f);
            gameOverMessage._Reset();
            picker._Hide();
        }

        /// <summary>Ends the game and starts a new one with the same players and time control.</summary>
        [PublicAPI] public void _Rematch()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!inProgress || !isRegistered(localPlayer)) return;
            Networking.SetOwner(localPlayer, gameObject);
            if (puzzles)
            {
                StopGame();
                StartPuzzles();
                return;
            }
            float whiteTime = GetStartingTime(true);
            float blackTime = GetStartingTime(false);
            StopGame();
            timer._SetTime(whiteTime, true);
            timer._SetTime(blackTime, false);
            StartGameOwner();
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
            ClearSeats();
            StopGame();
            timer.incrementSeconds = 0f;
            SetMode(false, false, false);
            puzzleDifficulty = PuzzleRush.Easy;
            SetUpBoard();
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(LowerStools));
        }

        /// <summary>Every player has their own stools, so each game lowers its own.</summary>
        public void LowerStools()
        {
            foreach (Stool stool in stools) stool._Lower();
        }

        /// <summary>Resigns the local registered player and awards the game to the opponent.</summary>
        [PublicAPI] public void _Resign()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!IsPlaying() || !isRegistered(localPlayer)) return;
            EndGame(GameOverMessage.Resignation, GetPlayer(true) != localPlayer, nameof(PlayWinSfx));
            PublishState();
        }

        /// <summary>The clock of a side has run out. That is a draw if the opponent could never give checkmate.</summary>
        public void _LoseOnTime(bool white)
        {
            if (puzzles)
            {
                picker._Hide();
                EndGame(GameOverMessage.PuzzlesOver, solverSeat, nameof(PlayWinSfx));
                PublishState();
                return;
            }
            if (board.currentRules.HasInsufficientMaterial(!white, board)) EndGame(GameOverMessage.InsufficientMaterial, !white, nameof(PlayDrawSfx));
            else EndGame(GameOverMessage.TimeOver, !white, nameof(PlayWinSfx));
            PublishState();
        }

        private void EndGame(int result, bool winningSide, string soundEvent)
        {
            drawOfferSide = 0;
            gameOverMessage._SetGameOverMessage(result, winningSide);
            PlayForEveryone(soundEvent);
        }

        /// <summary>
        /// Keeps the PGN result on every client, so it survives the table being cleared and does
        /// not depend on whether the manager or the game-over message syncs first.
        /// </summary>
        public void SetFinalResult(int result, bool winningSide)
        {
            pgnResult = Notation.GetResult(result, winningSide);
            // A piece that was picked up for the next move goes back.
            board._Deselect();
        }
        #endregion

        #region Puzzles
        /// <summary>Whether the local player is the one who solves puzzles right now.</summary>
        public bool IsSolving() { return puzzles && IsPlaying() && GetPlayer(solverSeat) == Networking.LocalPlayer; }

        /// <summary>The solver's pieces are always on their side of the table, so the board turns when they belong to the other seat.</summary>
        private bool IsBoardTurned() { return puzzles && inProgress && solverSeat != solverPlaysWhite; }

        /// <summary>
        /// What one half of the clock shows in place of the time: before a run the time for a puzzle, and
        /// then the score where nobody plays. Empty if it shows the time.
        /// </summary>
        public string GetPuzzleClock(bool white)
        {
            if (!puzzles || (inProgress && white == solverSeat)) return "";
            return inProgress ? puzzleScore.ToString() : timer.FormatTime(puzzleRush.duration);
        }

        [PublicAPI] public void _SetEasyPuzzles() { RequestDifficulty(nameof(SetEasyPuzzlesOwner)); }
        [PublicAPI] public void _SetMediumPuzzles() { RequestDifficulty(nameof(SetMediumPuzzlesOwner)); }
        [PublicAPI] public void _SetHardPuzzles() { RequestDifficulty(nameof(SetHardPuzzlesOwner)); }
        public void SetEasyPuzzlesOwner() { SelectDifficulty(PuzzleRush.Easy); }
        public void SetMediumPuzzlesOwner() { SelectDifficulty(PuzzleRush.Medium); }
        public void SetHardPuzzlesOwner() { SelectDifficulty(PuzzleRush.Hard); }

        private bool MayChangeDifficulty() { return puzzles && !IsPlaying(); }

        private void RequestDifficulty(string ownerEvent)
        {
            if (MayChangeDifficulty() && isRegistered(Networking.LocalPlayer)) ChooseForEveryone(ownerEvent);
        }

        /// <summary>After a run, another difficulty takes its result off the table, and either player can start.</summary>
        private void SelectDifficulty(int difficulty)
        {
            if (!MayChangeDifficulty() || puzzleDifficulty == difficulty || (inProgress && !Networking.IsOwner(gameObject))) return;
            puzzleDifficulty = difficulty;
            if (!inProgress)
            {
                ShowChoice();
                return;
            }
            StopGame();
            SetUpBoard();
        }

        /// <summary>Begins a run for the local player, who owns the table meanwhile, so that no move has to wait for somebody else.</summary>
        private void StartPuzzles()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!isRegistered(localPlayer)) return;
            Networking.SetOwner(localPlayer, gameObject);
            PrepareGame();
            solverSeat = GetPlayer(true) == localPlayer;
            puzzleScore = 0;
            puzzleBestScore = puzzleRush.GetBestScore(puzzleDifficulty);
            timer._ResetTimer(puzzleRush.duration);
            timer._StartCountDown(solverSeat);
            replayClockHistory = GetClocks();
            PlayForEveryone(nameof(PlayGameStartSfx));
            puzzleRush._Begin();
        }

        /// <summary>Puts a puzzle on the table, which begins with a move of the opponent.</summary>
        public void _ShowPuzzle(string fen, string firstMove)
        {
            ResetMoves();
            ShowPosition(fen, NoMove);
            solverPlaysWhite = !currentSide;
            _PlayOpponentMove(firstMove);
        }

        public void _PlayOpponentMove(string move)
        {
            PlayPgnMove(move);
            currentSide = !currentSide;
            PlayForEveryone(nameof(PlayMoveSfx));
            PublishPosition();
        }

        private void JudgePuzzleMove()
        {
            string promotion = pendingSan.Contains("=") ? pendingSan.Substring(pendingSan.Length - 1).ToLower() : "";
            string move = Notation.GetSquareName(lastMoveFrom / 8, lastMoveFrom % 8) + Notation.GetSquareName(lastMoveTo / 8, lastMoveTo % 8) + promotion;
            bool checkmate = board.IsInCheck(currentSide) && board._CheckIfGameOver(currentSide, true) == GameOverMessage.Checkmate;
            puzzleRush._JudgeMove(move, checkmate);
        }

        /// <summary>A puzzle is over, and everybody hears whether it was solved. Only a solved one gives the solver the full time again.</summary>
        public void _CountPuzzle(bool solved)
        {
            if (solved) puzzleScore++;
            if (solved) timer._SetTime(puzzleRush.duration, solverSeat);
            puzzleBestScore = Mathf.Max(puzzleBestScore, puzzleScore);
            PlayForEveryone(solved ? nameof(PlayPromotionSfx) : nameof(PlayInvalidPgnSfx));
        }

        private string GetPuzzleStatus(bool white, bool mine)
        {
            if (inProgress) return white == solverSeat ? "Solved " + puzzleScore + ", best " + puzzleBestScore : "";
            return mine ? GetPuzzleModeName() + ", your best is " + puzzleRush.GetBestScore(puzzleDifficulty) : "";
        }

        private string GetPuzzleModeName() { return puzzleRush.GetDifficultyName(puzzleDifficulty) + " puzzles"; }

        /// <summary>What the clock says in place of the increment. Empty in the other modes.</summary>
        public string GetPuzzleNote()
        {
            if (!puzzles) return "";
            return inProgress ? "Best " + puzzleBestScore : "Your best: " + puzzleRush.GetBestScore(puzzleDifficulty);
        }
        #endregion

        #region Draw offers
        /// <summary>Offers or cancels a draw. The invited player uses the dedicated prompt.</summary>
        [PublicAPI] public void _OfferDraw()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!IsPlaying() || !isRegistered(localPlayer)) return;
            byte localSide = GetPlayer(true) == localPlayer ? (byte)1 : (byte)2;
            if (drawOfferSide != 0 && drawOfferSide != localSide)
            {
                SetLogText("Answer the draw offer first.");
                return;
            }

            bool offers = drawOfferSide == 0;
            drawOfferSide = offers ? localSide : (byte)0;
            SetLogText(offers ? "Draw offered." : "Draw offer cancelled.");
            if (offers) PlayForEveryone(nameof(PlayOfferDrawSfx));
            PublishState();
        }

        [PublicAPI] public void _AcceptDraw() { AnswerDrawOffer(nameof(AcceptDrawOwner), "Accepting draw..."); }
        [PublicAPI] public void _DeclineDraw() { AnswerDrawOffer(nameof(DeclineDrawOwner), "Declining draw..."); }

        private void AnswerDrawOffer(string ownerEvent, string message)
        {
            if (!IsOfferedDraw())
            {
                SetLogText("There is no draw offer for you to answer.");
                return;
            }
            drawPrompt.SetActive(false);
            SetLogText(message);
            AskOwner(ownerEvent);
        }

        /// <summary>
        /// Whether the local player is asked to agree to a draw. Alone in ClientSim the same player can have both seats,
        /// so this starts from the offer and not from the player.
        /// </summary>
        private bool IsOfferedDraw()
        {
            return IsPlaying() && drawOfferSide != 0 && GetPlayer(drawOfferSide == 2) == Networking.LocalPlayer;
        }

        public void AcceptDrawOwner()
        {
            if (!IsPlaying() || drawOfferSide == 0) return;
            SetLogText("Draw accepted.");
            EndGame(GameOverMessage.DrawAgreed, false, nameof(PlayDrawSfx));
            PublishState();
        }

        public void DeclineDrawOwner()
        {
            if (!IsPlaying() || drawOfferSide == 0) return;
            drawOfferSide = 0;
            SetLogText("Draw offer declined.");
            PublishState();
        }
        #endregion

        #region Moves
        /// <summary>Makes a move of the local player. <see cref="Piece"/> has checked that it is allowed.</summary>
        public void _Move(Piece piece, int x, int y)
        {
            bool capture = PlayMove(piece, x, y);
            PlayForEveryone(capture ? nameof(PlayCaptureSfx) : nameof(PlayMoveSfx));
            if (anarchy || piece != board.GetPawnAwaitingPromotion())
            {
                CompleteTurn();
                return;
            }
            // Everybody sees the pawn on its last rank while its owner chooses a piece.
            PublishPosition();
            picker._Show(piece);
        }

        /// <returns>Whether the move took a piece</returns>
        private bool PlayMove(Piece piece, int x, int y)
        {
            int fromX = piece.x;
            int fromY = piece.y;
            Piece captured = anarchy ? board.GetPiece(x, y) : board.currentRules.GetCapturedPiece(piece, x, y, board);
            bool capture = captured != null && captured != piece;
            bool recorded = !anarchy && !IsReplayAnalysisActive();
            if (recorded) DescribeMove(piece, x, y, capture);
            if (recorded && capture) AddToGraveyard(captured);
            if (capture) board._RemovePiece(captured);

            if (anarchy) board._MovePiece(piece, x, y);
            else board.currentRules.MovePiece(piece, x, y, board);

            // A Chess 960 king can castle without leaving its square. Then the rook's square marks the move.
            int toX = piece.x == fromX && piece.y == fromY ? x : piece.x;
            lastMoveFrom = (byte)board.GridToIndex(fromX, fromY);
            lastMoveTo = (byte)board.GridToIndex(toX, y);
            hasLastMove = lastMoveFrom != lastMoveTo;
            return capture;
        }

        /// <summary>Puts the chosen piece in the place of the pawn on its last rank.</summary>
        public void _PromotePawn(string type)
        {
            Piece pawn = board.GetPawnAwaitingPromotion();
            picker._Hide();
            // An undo may have taken the pawn away, or the game may be over.
            if (pawn == null || !CanMovePieces() || !Promote(pawn, type)) return;
            PlayForEveryone(nameof(PlayPromotionSfx));
            CompleteTurn();
        }

        private bool Promote(Piece pawn, string type)
        {
            if (!board._Promote(pawn, type)) return false;
            pendingSan += "=" + Notation.GetLetter(type);
            return true;
        }

        private void CompleteTurn()
        {
            if (!anarchy) currentSide = !currentSide;
            if (IsReplayAnalysisActive()) NoteTriedMove();
            if (!anarchy && !puzzles && !IsReplayAnalysisActive()) FinishMove();
            if (puzzles) JudgePuzzleMove();
            PublishPosition();
        }

        private void FinishMove()
        {
            // An offer lapses once the invited opponent answers with a move.
            if (drawOfferSide == (currentSide ? 1 : 2)) drawOfferSide = 0;
            timer._SwitchSide();
            bool check = board.IsInCheck(currentSide);
            int result = GetResult(check);
            bool checkmate = result == GameOverMessage.Checkmate;
            RecordMove(check, checkmate);
            if (result != GameOverMessage.NotOver)
            {
                EndGame(result, !currentSide, checkmate ? nameof(PlayCheckmateSfx) : nameof(PlayDrawSfx));
                return;
            }
            if (check) PlayForEveryone(nameof(PlayCheckSfx));
        }

        private int GetResult(bool check)
        {
            int result = board._CheckIfGameOver(currentSide, check);
            if (result != GameOverMessage.NotOver) return result;
            if (halfmoveClock >= 100) return GameOverMessage.FiftyMoves;
            return IsThirdRepetition() ? GameOverMessage.Repetition : GameOverMessage.NotOver;
        }

        /// <summary>Whether the position on the board, which is not recorded yet, stood there twice before.</summary>
        private bool IsThirdRepetition()
        {
            // No position can come back before four half moves without a capture or a pawn move.
            if (halfmoveClock < 8) return false;
            string[] snapshots = GetSnapshots();
            string key = Notation.GetPositionKey(board.GetFENString(currentSide, halfmoveClock, fullmoveNumber));
            int count = 1;
            for (int ply = snapshots.Length - 4; ply >= Mathf.Max(0, snapshots.Length - halfmoveClock); ply -= 2)
            {
                if (Notation.GetPositionKey(snapshots[ply]) == key) count++;
            }
            return count >= 3;
        }

        private void AddToGraveyard(Piece piece)
        {
            string letter = Notation.GetLetter(piece.type);
            if (piece.white) whiteGraveyard += letter;
            else blackGraveyard += letter;
        }

        /// <summary>Free Placement: puts a new piece on a square instead of the one that stands there. This is no capture.</summary>
        public void _PlacePiece(string type, bool white, int x, int y)
        {
            if (!anarchy || !CanMovePieces()) return;
            Piece replaced = board.GetPiece(x, y);
            if (board._SpawnPiece(x, y, white, type) == null) return;
            if (replaced != null) board._RemovePiece(replaced);
            PlayForEveryone(nameof(PlayMoveSfx));
            PublishPosition();
        }

        /// <summary>Free Placement: takes a piece off the board.</summary>
        public void _ThrowAway(Piece piece)
        {
            board._RemovePiece(piece);
            PublishPosition();
        }

        /// <summary>Free Placement: puts all pieces back to the starting position.</summary>
        [PublicAPI] public void _ResetFreePlacementBoard()
        {
            if (!anarchy || !CanMovePieces() || !isRegistered(Networking.LocalPlayer)) return;
            ResetMoves();
            board._ResetBoard();
            BeginHistory();
            SetLogText("The pieces are back in the starting position.");
            PublishPosition();
        }
        #endregion

        #region Record of the game
        /// <summary>Notes what the move is called. That depends on the other pieces, so it has to happen before the move.</summary>
        private void DescribeMove(Piece piece, int x, int y, bool capture)
        {
            pendingSan = BuildSan(piece, x, y, capture);
            halfmoveClock = capture || piece.type == "pawn" ? 0 : halfmoveClock + 1;
        }

        private string BuildSan(Piece piece, int x, int y, bool capture)
        {
            Piece castlingRook = board.currentRules.GetCastlingRookForMove(piece, x, y, board);
            if (castlingRook != null) return castlingRook.x > piece.x ? "O-O" : "O-O-O";
            string target = (capture ? "x" : "") + Notation.GetSquareName(x, y);
            if (piece.type == "pawn") return capture ? Notation.GetFileLetter(piece.x) + target : target;
            return Notation.GetLetter(piece.type) + GetOrigin(piece, x, y) + target;
        }

        /// <summary>The file, the rank or both, as far as they tell the piece from others that could make the same move.</summary>
        private string GetOrigin(Piece piece, int x, int y)
        {
            bool ambiguous = false;
            bool sameFile = false;
            bool sameRank = false;
            foreach (Piece other in board.pieces)
            {
                if (other == piece || other.symbol != piece.symbol || !board.currentRules.CanMoveTo(other, x, y, board)) continue;
                ambiguous = true;
                if (other.x == piece.x) sameFile = true;
                if (other.y == piece.y) sameRank = true;
            }
            if (!ambiguous) return "";
            if (!sameFile) return Notation.GetFileLetter(piece.x);
            return sameRank ? Notation.GetSquareName(piece.x, piece.y) : (piece.y + 1).ToString();
        }

        /// <summary>Adds the move that was just made, after the turn has changed.</summary>
        private void RecordMove(bool check, bool checkmate)
        {
            string number = currentSide ? "" : fullmoveNumber + ". ";
            string suffix = checkmate ? "#" : "+";
            pgnMoveText += (pgnMoveText == "" ? "" : " ") + number + pendingSan + (check ? suffix : "");
            pendingSan = "";
            if (currentSide) fullmoveNumber++;

            string[] snapshots = GetSnapshots();
            string fen = board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
            replayFenHistory += "|" + Notation.DescribeChange(snapshots[replayPlyCount], fen);
            replayMoveHistory += lastMoveFrom + "," + lastMoveTo + ";";
            replayClockHistory += "|" + GetClocks();
            replayPlyCount++;
            replayPly = replayPlyCount;
        }

        /// <summary>The FEN of every position of the game, the starting position first. Only what is new gets worked out.</summary>
        private string[] GetSnapshots()
        {
            if (knownHistory != replayFenHistory)
                knownSnapshots = Notation.GetSnapshots(replayFenHistory, knownHistory, knownSnapshots);
            knownHistory = replayFenHistory;
            return knownSnapshots;
        }

        private string GetClocks()
        {
            return Mathf.RoundToInt(timer.timeWhite * 10f) + "," + Mathf.RoundToInt(timer.timeBlack * 10f);
        }

        /// <summary>Seconds a side had on the clock when the current game started.</summary>
        private float GetStartingTime(bool white)
        {
            return Notation.GetClock(replayClockHistory.Split('|')[0], white);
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

        /// <summary>Takes back the last move of the game, or in the replay the last move that was tried out.</summary>
        [PublicAPI] public void _UndoLastMove()
        {
            if (!CanUndo()) return;
            // A pawn waiting for its promotion is not noted yet, so only that unfinished move is taken back.
            bool unfinished = board.GetPawnAwaitingPromotion() != null;
            if (IsReplayAnalysisActive()) TakeBackTriedMove(unfinished);
            else TakeBackTo(unfinished ? replayPlyCount : replayPlyCount - 1);
        }

        /// <summary>Goes back to a recorded position of the running game and forgets everything after it.</summary>
        private void TakeBackTo(int ply)
        {
            string target = GetSnapshots()[ply];
            RestoreCapturedPiece(target);
            if (ply < replayPlyCount) ForgetLastMove(ply);
            drawOfferSide = 0;
            picker._Hide();
            GoToPly(ply);
            SetLogText("Undid the previous move.");
            PublishPosition();
        }

        /// <summary>Shortens the record by its last move and gives the time it took back.</summary>
        private void ForgetLastMove(int ply)
        {
            string[] clocks = replayClockHistory.Split('|');
            timer._RestoreClockState(Notation.GetClock(clocks[ply], true), Notation.GetClock(clocks[ply], false), ply % 2 == 0);
            replayClockHistory = Notation.Join(clocks, ply + 1, "|");
            replayFenHistory = Notation.Join(replayFenHistory.Split('|'), ply + 1, "|");
            replayMoveHistory = ply == 0 ? "" : Notation.Join(replayMoveHistory.Split(';'), ply, ";") + ";";
            replayPlyCount = ply;

            // The number in front of a White move goes with it.
            string[] words = pgnMoveText.Split(' ');
            int count = words.Length - 1;
            if (count > 0 && words[count - 1].EndsWith(".")) count--;
            pgnMoveText = Notation.Join(words, count, " ");
        }

        /// <summary>
        /// Takes the piece that stands on the earlier position, but not on the board, out of the graveyard. Only the opponent
        /// of the side that moved can have lost one: the mover's own pawn comes back when a promotion is undone.
        /// </summary>
        private void RestoreCapturedPiece(string target)
        {
            bool white = target.Split(' ')[1] == "b";
            string before = Notation.GetPlacement(target);
            string now = board.GetPiecePlacement();
            string graveyard = white ? whiteGraveyard : blackGraveyard;
            for (int i = 0; i < PieceLetters.Length; i++)
            {
                string letter = PieceLetters.Substring(i, 1);
                string symbol = white ? letter : letter.ToLower();
                int last = graveyard.LastIndexOf(letter);
                if (last < 0 || Notation.CountSymbol(before, symbol) <= Notation.CountSymbol(now, symbol)) continue;
                graveyard = graveyard.Substring(0, last) + graveyard.Substring(last + 1);
            }
            if (white) whiteGraveyard = graveyard;
            else blackGraveyard = graveyard;
        }
        #endregion

        #region Replay
        [PublicAPI] public void _ReplayFirst() { ReplayToPly(0); }
        [PublicAPI] public void _ReplayPrevious() { ReplayToPly(replayPly - 1); }
        [PublicAPI] public void _ReplayNext() { ReplayToPly(replayPly + 1); }
        [PublicAPI] public void _ReplayLast() { ReplayToPly(replayPlyCount); }

        [PublicAPI] public void _OnReplaySliderChanged()
        {
            int ply = Mathf.RoundToInt(replaySlider.value);
            if (ply != replayPly) ReplayToPly(ply);
        }

        private void ReplayToPly(int ply)
        {
            if (replayPlyCount == 0 || !isRegistered(Networking.LocalPlayer)) return;
            if (!IsReplayAnalysisActive() && board.GetPawnAwaitingPromotion() != null)
            {
                SetLogText("Finish the promotion first.");
                return;
            }

            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            ply = Mathf.Clamp(ply, 0, replayPlyCount);
            int previousPly = replayPly;
            string[] snapshots = GetSnapshots();
            picker._Hide();
            GoToPly(ply);
            SavePosition();
            _RefreshUI();
            SetLogText("PGN replay: " + replayPly + " / " + replayPlyCount);
            SendAfterReplay();
            if (ply != previousPly) PlayReplaySounds(snapshots, Mathf.Max(ply, previousPly));
        }

        /// <summary>Goes to a recorded position. Moves that were tried out are forgotten.</summary>
        private void GoToPly(int ply)
        {
            replayPly = ply;
            triedMoves = "";
            ShowReplayPosition();
        }

        /// <summary>Shows the position after the last tried move, without one the recorded position.</summary>
        private void ShowReplayPosition()
        {
            string fen = GetSnapshots()[replayPly];
            string move = replayPly > 0 ? replayMoveHistory.Split(';')[replayPly - 1] : NoMove;
            if (triedMoves != "")
            {
                move = triedMoves.Substring(triedMoves.LastIndexOf('|') + 1);
                fen = move.Split(',')[2];
            }
            ShowPosition(fen, move);
        }

        /// <summary>Shows a position, with its turn, its counters and the squares of the move that led to it.</summary>
        private void ShowPosition(string fen, string move)
        {
            string[] squares = move.Split(',');
            lastMoveFrom = (byte)int.Parse(squares[0]);
            lastMoveTo = (byte)int.Parse(squares[1]);
            hasLastMove = lastMoveFrom != lastMoveTo;
            string[] fields = fen.Split(' ');
            currentSide = fields[1] == "w";
            halfmoveClock = int.Parse(fields[4]);
            fullmoveNumber = int.Parse(fields[5]);
            pendingSan = "";
            board._SetUpPosition(fen);
        }

        /// <summary>A move in the replay is no part of the game. It stays until Undo or the replay buttons take it back.</summary>
        private void NoteTriedMove()
        {
            triedMoves += "|" + lastMoveFrom + "," + lastMoveTo + "," + board.GetFENString(currentSide, halfmoveClock, fullmoveNumber);
        }

        /// <summary>Goes back by one tried move. Before the first one stands the recorded game.</summary>
        private void TakeBackTriedMove(bool unfinished)
        {
            if (!unfinished) triedMoves = triedMoves.Substring(0, triedMoves.LastIndexOf('|'));
            picker._Hide();
            ShowReplayPosition();
            SetLogText(triedMoves == "" ? "Back in the recorded game." : "Took back a tried move.");
            PublishPosition();
        }

        /// <summary>Sounds like the move that was made or taken back.</summary>
        private void PlayReplaySounds(string[] snapshots, int ply)
        {
            string before = Notation.GetPlacement(snapshots[ply - 1]);
            string after = Notation.GetPlacement(snapshots[ply]);
            string pawn = ply % 2 == 1 ? "P" : "p";
            bool capture = Notation.CountPieces(after) < Notation.CountPieces(before);
            PlayForEveryone(capture ? nameof(PlayCaptureSfx) : nameof(PlayMoveSfx));
            if (Notation.CountSymbol(after, pawn) < Notation.CountSymbol(before, pawn)) PlayForEveryone(nameof(PlayPromotionSfx));
            if (board.IsInCheck(currentSide)) PlayForEveryone(nameof(PlayCheckSfx));
        }
        #endregion

        #region PGN export
        [PublicAPI] public void _ExportPGNToUI()
        {
            ShowPgn();
            SetLogText("PGN exported.");
        }

        private void ShowPgn()
        {
            string pgn = ExportPGN();
            pgnOutputField.text = pgn;
            pgnOutputText.text = pgn;
        }

        public string ExportPGN()
        {
            // An imported game has no times of its own.
            bool hasClock = gameId != 0 && GetStartingTime(true) > 0f;
            return BuildPgn(hasClock ? Notation.AddClockNotes(pgnMoveText, replayClockHistory) : pgnMoveText);
        }

        /// <summary>The PGN without the clock notes, which make up most of its length.</summary>
        public string ExportPgnWithoutClocks() { return BuildPgn(pgnMoveText); }

        private string BuildPgn(string moves)
        {
            return GetPgnHeader() + "\n" + Notation.WrapLines(moves == "" ? pgnResult : moves + " " + pgnResult);
        }

        private string GetPgnHeader()
        {
            // Only a game that began from a shuffled first rank needs to state its start.
            string start = replayFenHistory.Split('|')[0];
            string firstRank = Notation.GetFirstRank(start);
            bool shuffled = firstRank != Notation.StandardRank && board.currentRules.IsChess960Rank(firstRank);
            string setup = Notation.FormatTag("Variant", "Chess960") + Notation.FormatTag("SetUp", "1") + Notation.FormatTag("FEN", start);
            // The names come from the record, because somebody else may have sat down since.
            return Notation.FormatTag("Event", "VRChat EmyChess") +
                   Notation.FormatTag("Site", "VRChat") +
                   Notation.FormatTag("Date", pgnDate == "" ? "????.??.??" : pgnDate) +
                   Notation.FormatTag("Round", "?") +
                   Notation.FormatTag("White", pgnWhiteName == "" ? "White" : pgnWhiteName) +
                   Notation.FormatTag("Black", pgnBlackName == "" ? "Black" : pgnBlackName) +
                   Notation.FormatTag("Result", pgnResult) +
                   Notation.FormatTag("TimeControl", pgnTimeControl == "" ? "?" : pgnTimeControl) +
                   Notation.FormatTag("Mode", "OTB") + (shuffled ? setup : "") +
                   Notation.FormatTag("PlyCount", replayPlyCount.ToString());
        }
        #endregion

        #region PGN import
        [PublicAPI] public void _ImportPGNFromUI()
        {
            string pgn = pgnInputField.text;
            if (pgn.Trim() == "")
            {
                RejectPgn("Paste PGN into the import box first.");
                return;
            }
            if (!CanImportPgn())
            {
                SetLogText("A PGN can only be imported when nobody is playing.");
                return;
            }
            ImportPgn(Notation.CleanPgn(pgn));
        }

        private void ImportPgn(string pgn)
        {
            string header = Notation.GetPgnHeader(pgn);
            string start = Notation.GetPgnTag(header, "FEN").Trim();
            string rank = start == "" ? Notation.StandardRank : Notation.GetFirstRank(start);
            if (start != "" && !IsStartingPosition(start, rank))
            {
                RejectPgn("Invalid PGN: the game must begin from a standard or Chess 960 starting position.");
                return;
            }

            BeginImportedGame(header, rank);
            foreach (string word in Notation.GetPgnMoves(pgn.Substring(header.Length)).Split(' '))
            {
                // The imported position can be played on, so its old result does not count any more.
                if (Notation.IsPgnResult(word)) break;
                string move = Notation.GetMoveFromWord(word);
                if (move == "") continue;
                if (!PlayPgnMove(move))
                {
                    AbortImport("Invalid PGN at ply " + (replayPlyCount + 1) + ": " + word);
                    return;
                }
                currentSide = !currentSide;
                RecordMove(board.IsInCheck(currentSide), false);
            }
            if (replayPlyCount == 0) AbortImport("Invalid PGN: no moves found.");
            else CompleteImport();
        }

        private bool IsStartingPosition(string fen, string rank)
        {
            return board.currentRules.IsChess960Rank(rank) && Notation.GetPlacement(fen) == board.currentRules.GetStartPlacement(rank) &&
                   !fen.Contains(" b ");
        }

        private void BeginImportedGame(string header, string rank)
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            if (inProgress) StopGame();
            startRank = rank;
            SetMode(false, rank != Notation.StandardRank, false);
            picker._Hide();
            ResetGameRecord();
            board._ResetBoard();
            inProgress = true;
            pgnWhiteName = Notation.GetPgnTag(header, "White");
            pgnBlackName = Notation.GetPgnTag(header, "Black");
            pgnDate = Notation.GetPgnTag(header, "Date");
            if (pgnDate == "") pgnDate = Notation.GetPgnTag(header, "UTCDate"); // the Lichess database has only this one
            pgnTimeControl = Notation.GetPgnTag(header, "TimeControl");
            BeginHistory();
            replayClockHistory = GetClocks();
        }

        private void CompleteImport()
        {
            // The importer takes the empty seats, so that the position can be played on even alone.
            if (!isWhiteRegistered) _RegisterPlayer(true);
            if (!isBlackRegistered) _RegisterPlayer(false);

            // Nobody can continue from checkmate, stalemate or a dead position.
            int result = board._CheckIfGameOver(currentSide, board.IsInCheck(currentSide));
            if (result == GameOverMessage.Checkmate) pgnMoveText = pgnMoveText.Substring(0, pgnMoveText.Length - 1) + "#";
            if (result != GameOverMessage.NotOver) gameOverMessage._SetGameOverMessage(result, !currentSide);
            PublishPosition();
            SetLogText("PGN imported: " + replayPlyCount + " plies.");
        }

        private void AbortImport(string message)
        {
            inProgress = false;
            ResetGameRecord();
            board._ResetBoard();
            PublishPosition();
            RejectPgn(message);
        }

        private void RejectPgn(string message)
        {
            SetLogText(message);
            PlayForEveryone(nameof(PlayInvalidPgnSfx));
        }

        /// <summary>
        /// Plays one move of a PGN. Besides the standard notation this reads 0-0, e8Q and moves that
        /// name both squares, such as Ng1-f3, e2e4 and e7e8q.
        /// </summary>
        private bool PlayPgnMove(string move)
        {
            string castling = move.ToUpper().Replace("0", "O");
            if (castling == "O-O") return PlayPgnCastling(1);
            if (castling == "O-O-O") return PlayPgnCastling(-1);

            string promotion = Notation.GetPromotionType(move);
            if (promotion != "") move = move.Substring(0, move.Length - 1).Replace("=", "");
            if (move.Length < 2) return false;
            int x = move[move.Length - 2] - 'a';
            int y = move[move.Length - 1] - '1';
            if (!board.isValidCoordinate(x, y)) return false;
            Piece piece = FindPgnPiece(move.Substring(0, move.Length - 2), x, y);
            if (piece == null) return false;
            bool promotes = piece.type == "pawn" && (y == 0 || y == 7);
            if (promotes != (promotion != "")) return false;

            PlayMove(piece, x, y);
            return !promotes || Promote(piece, promotion);
        }

        private bool PlayPgnCastling(int side)
        {
            Piece king = currentSide ? board.whiteKing : board.blackKing;
            Piece rook = board.currentRules.GetCastlingRook(king, side, board);
            if (rook == null) return false;
            int x = board.currentRules.GetCastlingTargetFile(king, rook, board);
            if (!board.currentRules.CanMoveTo(king, x, king.y, board)) return false;
            PlayMove(king, x, king.y);
            return true;
        }

        /// <summary>The only piece that can make a move. Null if there is none, or more than one.</summary>
        /// <param name="description">What the PGN says about it: its letter and as much of its square as is needed</param>
        private Piece FindPgnPiece(string description, int x, int y)
        {
            int fromX = -1;
            int fromY = -1;
            foreach (char c in description)
            {
                if (c >= 'a' && c <= 'h') fromX = c - 'a';
                if (c >= '1' && c <= '8') fromY = c - '1';
            }
            // Without a letter it is a pawn, unless the square it comes from says which piece it is.
            string type = description == "" ? "pawn" : Notation.GetPieceType(description.Substring(0, 1));
            if (type == "" && (fromX < 0 || fromY < 0)) type = "pawn";
            if (type == "pawn" && fromX < 0) fromX = x;

            Piece found = null;
            foreach (Piece piece in board.pieces)
            {
                if (piece.white != currentSide || (type != "" && piece.type != type)) continue;
                if ((fromX >= 0 && piece.x != fromX) || (fromY >= 0 && piece.y != fromY)) continue;
                if (!board.currentRules.CanMoveTo(piece, x, y, board)) continue;
                if (found != null) return null;
                found = piece;
            }
            return found;
        }
        #endregion

        #region Buttons and displays
        [PublicAPI] public void _ToggleMenu()
        {
            menuVisible = !menuVisible;
            _RefreshUI();
        }

        [PublicAPI] public void _ToggleReplayMode()
        {
            replayModeVisible = !replayModeVisible;
            menuVisible = false;
            _RefreshUI();
        }

        /// <summary>A message for the local player, on the PGN page.</summary>
        public void SetLogText(string text)
        {
            logText.text = text;
        }

        /// <summary>Shows the state of the table, and to each player only the buttons they can use right now.</summary>
        public void _RefreshUI()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            bool seated = isRegistered(localPlayer);
            bool canAct = IsPlaying() && !IsPaused() && !IsReplayAnalysisActive();
            if (shownTurned != IsBoardTurned()) PlaceBoard();
            RefreshSeat(0, localPlayer, canAct);
            RefreshSeat(1, localPlayer, canAct);
            RefreshPages(seated, canAct);
            RefreshReplayControls(seated);
            RefreshGraveyards();
            RefreshEvalBar();
            timer._SetStartingTimes(inProgress ? GetStartingTime(true) : 0f, inProgress ? GetStartingTime(false) : 0f);
            RefreshSparePieces(anarchy && canAct, seated);
            gameOverMessage._Refresh();

            if (!CanMovePieces()) board._Deselect();
            board._SetGrabbable(MayMovePieces(true), MayMovePieces(false));
            board._RefreshIndicators();
        }

        private void RefreshSparePieces(bool visible, bool usable)
        {
            clock.SetActive(!visible);
            sparePieces.SetActive(visible);
            if (!visible) return;
            foreach (PiecePlacer placer in piecePlacers) placer._Refresh(usable);
        }

        private void RefreshSeat(int seat, VRCPlayerApi localPlayer, bool canAct)
        {
            bool white = seat == 0;
            VRCPlayerApi player = GetPlayer(white);
            VRCPlayerApi opponent = GetPlayer(!white);
            bool mine = player != null && player == localPlayer;
            bool canReturn = IsSeatKeptFor(localPlayer, white);
            bool drawOffered = mine && canAct && drawOfferSide == (white ? 2 : 1);

            namePlates[seat].SetActive(player != null || (IsSeatKept(white) && !canReturn));
            seatNames[seat].text = GetSeatName(white);
            seatStatuses[seat].text = GetSeatStatus(white, mine);
            joinButtons[seat].SetActive(canReturn || (player == null && !inProgress));
            startButtons[seat].SetActive(mine && !inProgress && (puzzles || opponent != null));
            drawButtons[seat].SetActive(mine && canAct && !anarchy && !puzzles && !drawOffered);
            drawButtonLabels[seat].text = drawOfferSide == 0 ? "Offer draw" : "Cancel offer";
            resignButtons[seat].SetActive(mine && canAct && !puzzles);
            rematchButtons[seat].SetActive(mine && inProgress && IsGameFinished());
            rematchButtonLabels[seat].text = puzzles ? "Try again" : "Rematch";
        }

        private string GetSeatStatus(bool white, bool mine)
        {
            if (IsSeatKept(white)) return "Disconnected";
            if (puzzles) return GetPuzzleStatus(white, mine);
            if (mine && !inProgress) return GetPlayer(!white) == null ? "Waiting for an opponent" : "Ready to start";
            if (GetPlayer(white) == null || GetTurn() < 0 || IsReplayAnalysisActive() || currentSide != white) return "";
            return mine ? "Your move" : "To move";
        }

        private void RefreshPages(bool seated, bool canAct)
        {
            bool replayPage = replayModeVisible || (inProgress && IsReplayAnalysisActive());
            bool canImport = CanImportPgn();
            menuPanel.SetActive(menuVisible);
            replayPanel.SetActive(replayPage);
            pgnPanel.SetActive(replayModeVisible);
            pgnImportControls.SetActive(canImport);
            pgnImportClosed.SetActive(!canImport);
            if (replayModeVisible) RefreshPgn();
            drawPrompt.SetActive(canAct && IsOfferedDraw());
            drawPromptLabel.text = GetSeatName(drawOfferSide == 1) + " offers a draw";

            bool centreFree = !replayPage && !afkWarning.isOverdue;
            setupPanel.SetActive(!inProgress && centreFree);
            standardModeMarker.SetActive(!anarchy && !chess960 && !puzzles);
            chess960Marker.SetActive(chess960);
            freePlacementMarker.SetActive(anarchy);
            puzzleMarker.SetActive(puzzles);
            gameModeLabel.text = GetGameModeName();
            clockSetupButtons.SetActive(!inProgress && !puzzles);
            difficultyButtons.SetActive(MayChangeDifficulty() && centreFree);
            for (int i = 0; i < difficultyMarkers.Length; i++) difficultyMarkers[i].SetActive(i == puzzleDifficulty);
            resetBoardPanel.SetActive(anarchy && canAct && seated && !menuVisible);
            resetButton.SetActive(MayResetTable(Networking.LocalPlayer));
            undoButton.SetActive(CanUndo() && !IsReplayAnalysisActive());
            boardScaleLabel.text = "Board size " + Mathf.RoundToInt(boardScale * 100f) + "%";
            boardScaleSlider.interactable = seated || !inProgress;
        }

        private string GetGameModeName()
        {
            if (!inProgress) return "";
            if (anarchy) return "Free placement";
            if (puzzles) return GetPuzzleModeName();
            return chess960 ? "Chess 960" : "Standard mode";
        }

        /// <summary>Writes the PGN again only if something in it has changed, because a long game takes a lot of work.</summary>
        private void RefreshPgn()
        {
            string pgn = GetPgnHeader() + pgnMoveText;
            if (pgn == shownPgn) return;
            shownPgn = pgn;
            ShowPgn();
        }

        private void RefreshReplayControls(bool seated)
        {
            bool tried = triedMoves != "";
            string triedCount = tried ? "  +" + Notation.CountSymbol(triedMoves, "|") : "";
            replayStatusText.text = replayPly + " / " + replayPlyCount + triedCount;
            // Go to zero first: lowering the maximum below the current value would fire the slider event.
            replaySlider.SetValueWithoutNotify(0f);
            replaySlider.maxValue = Mathf.Max(1, replayPlyCount);
            replaySlider.SetValueWithoutNotify(replayPly);
            bool canControl = seated && replayPlyCount > 0;
            // After a tried move every button leads back to the recorded game.
            bool canGoBack = canControl && (tried || replayPly > 0);
            bool canGoOn = canControl && (tried || replayPly < replayPlyCount);
            replayUndoButton.interactable = CanUndo() && IsReplayAnalysisActive();
            replaySlider.interactable = canControl;
            replayFirstButton.interactable = canGoBack;
            replayPreviousButton.interactable = canGoBack;
            replayNextButton.interactable = canGoOn;
            replayLastButton.interactable = canGoOn;
        }

        private void RefreshGraveyards()
        {
            string captures = whiteGraveyard + "/" + blackGraveyard;
            if (captures == shownCaptures) return;
            shownCaptures = captures;
            ShowCaptures(whiteGraveyardPieces, whiteGraveyard);
            ShowCaptures(blackGraveyardPieces, blackGraveyard);
        }

        /// <summary>Shows a model for each captured piece, in rows of eight.</summary>
        private void ShowCaptures(GameObject[] models, string captured)
        {
            int slot = 0;
            foreach (GameObject model in models)
            {
                int index = captured.IndexOf(model.name.Substring(0, 1));
                model.SetActive(index >= 0);
                if (index < 0) continue;
                captured = captured.Substring(0, index) + captured.Substring(index + 1);
                float height = model.transform.localPosition.y;
                model.transform.localPosition = new Vector3(-(slot / 8) * graveyardSpacing, height, (3.5f - slot % 8) * graveyardSpacing);
                slot++;
            }
        }

        public void Update()
        {
            if (holdFill != null) UpdateHold();
            if (evalBarAnimating) UpdateEvalBar();
        }
        #endregion

        #region Eval bar
        /// <summary>Compares the value of the pieces on the board. This is no engine that looks ahead.</summary>
        private void RefreshEvalBar()
        {
            string placement = Notation.GetPlacement(syncedFen);
            int eval = 0;
            for (int i = 0; i < PieceLetters.Length; i++)
            {
                string letter = PieceLetters.Substring(i, 1);
                eval += (Notation.CountSymbol(placement, letter) - Notation.CountSymbol(placement, letter.ToLower())) * pieceValues[i];
            }
            evalBarText.text = (eval > 0 ? "+" : "") + eval;

            float target = Mathf.Clamp01(0.5f + 0.5f * eval / evalBarMaxRange);
            if (target == evalBarTarget) return;
            evalBarStart = evalBarFill.fillAmount;
            evalBarTarget = target;
            evalBarElapsed = 0f;
            evalBarAnimating = true;
        }

        private void UpdateEvalBar()
        {
            evalBarElapsed += Time.deltaTime;
            evalBarAnimating = evalBarElapsed < evalBarAnimationDuration;
            // Starts and ends slowly.
            float t = evalBarAnimating ? evalBarElapsed / evalBarAnimationDuration : 1f;
            float amount = Mathf.Lerp(evalBarStart, evalBarTarget, t * t * (3f - 2f * t));
            evalBarFill.fillAmount = amount;
            // The white part is resized too, so that the rounded frame around it keeps clean edges.
            evalBarFill.rectTransform.anchorMin = new Vector2(1f - amount, 0f);
        }
        #endregion

        #region Buttons that are held
        [PublicAPI] public void _HoldWhiteResign() { BeginHold(resignFills[0], nameof(_Resign)); }
        [PublicAPI] public void _HoldBlackResign() { BeginHold(resignFills[1], nameof(_Resign)); }
        [PublicAPI] public void _HoldWhiteDraw() { BeginHold(drawFills[0], nameof(_OfferDraw)); }
        [PublicAPI] public void _HoldBlackDraw() { BeginHold(drawFills[1], nameof(_OfferDraw)); }
        [PublicAPI] public void _HoldReset() { BeginHold(resetFill, nameof(_ResetTable)); }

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
        #endregion

        #region Board size and direction
        [PublicAPI] public void _OnBoardScaleSliderChanged()
        {
            boardScale = boardScaleSlider.value;
            boardScaleChanged = true;
            PlaceBoard();
            if (boardScaleRestored) PlayerData.SetFloat(BoardScaleKey, boardScale);
            _RefreshUI();
        }

        /// <summary>Loads the size the player chose on their last visit, unless they were faster and have chosen one already.</summary>
        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            boardScaleRestored = true;
            if (boardScaleChanged)
            {
                PlayerData.SetFloat(BoardScaleKey, boardScale);
                return;
            }
            if (!PlayerData.HasKey(player, BoardScaleKey)) return;
            boardScale = PlayerData.GetFloat(player, BoardScaleKey);
            PlaceBoard();
        }

        private void RememberBoardPlace()
        {
            originalBoardScale = boardScaleRoot.localScale;
            originalBoardPosition = boardScaleRoot.localPosition;
            originalBoardCenter = board.board_renderer.bounds.center;
            boardScaleSlider.minValue = minimumBoardScale;
            boardScaleSlider.maxValue = maximumBoardScale;
        }

        /// <summary>
        /// Turns the board and changes its width and depth, both around its centre. Its height and the pieces keep their proportions.
        /// </summary>
        private void PlaceBoard()
        {
            shownTurned = IsBoardTurned();
            boardScale = Mathf.Clamp(boardScale, minimumBoardScale, maximumBoardScale);
            boardScaleSlider.SetValueWithoutNotify(boardScale);
            boardScaleRoot.localPosition = originalBoardPosition;
            boardScaleRoot.localRotation = Quaternion.Euler(0f, shownTurned ? 180f : 0f, 0f);
            boardScaleRoot.localScale = new Vector3(originalBoardScale.x * boardScale, originalBoardScale.y, originalBoardScale.z * boardScale);
            Vector3 offset = originalBoardCenter - board.board_renderer.bounds.center;
            boardScaleRoot.position += new Vector3(offset.x, 0f, offset.z);
            picker.transform.localScale = new Vector3(1f, boardScale, 1f);
            foreach (Piece piece in board.pieces) piece._ApplyBoardScale(boardScale);
        }
        #endregion

        #region Sounds
        private const float EventVolume = 0.5f;

        public void PlayMoveSfx() { PlaySfx(board.pieceMovedClip, 1f); }
        public void PlayCaptureSfx() { PlaySfx(board.pieceCapturedClip, 1f); }
        public void PlayGameStartSfx() { PlaySfx(gameStartSfx, EventVolume); }
        public void PlayCheckSfx() { PlaySfx(checkSfx, EventVolume); }
        public void PlayWinSfx() { PlaySfx(winSfx, EventVolume); }
        public void PlayCheckmateSfx() { PlaySfx(checkmateSfx, EventVolume); }
        public void PlayDrawSfx() { PlaySfx(drawSfx, EventVolume); }
        public void PlayOfferDrawSfx() { PlaySfx(offerDrawSfx, EventVolume); }
        public void PlayPromotionSfx() { PlaySfx(promotionSfx, EventVolume); }
        public void PlayInvalidPgnSfx() { PlaySfx(invalidPgnSfx, EventVolume); }

        private void PlaySfx(AudioClip clip, float volume)
        {
            sfxAudioSource.PlayOneShot(clip, volume);
        }
        #endregion
    }
}
