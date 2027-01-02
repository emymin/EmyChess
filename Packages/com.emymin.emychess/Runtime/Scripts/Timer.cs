using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using JetBrains.Annotations;
using VRC.Udon.Common.Interfaces;

namespace Emychess
{
    /// <summary>
    /// The chess clock. Its owner counts the time down, the other players see the synced time.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
    public class Timer : UdonSharpBehaviour
    {
        [UdonSynced(UdonSyncMode.Linear)][HideInInspector]
        public float timeBlack;
        [UdonSynced(UdonSyncMode.Linear)][HideInInspector]
        public float timeWhite;
        [UdonSynced][HideInInspector]
        public bool isStarted;
        [UdonSynced][HideInInspector]
        public bool isCurrentSideWhite;
        [UdonSynced][HideInInspector]
        public float incrementSeconds;
        /// <summary>Whose time is being set: 0 both players, 1 White, 2 Black.</summary>
        [UdonSynced][HideInInspector]
        public byte splitSide;

        public ChessManager chessManager;
        public Text displayWhite;
        public Text displayBlack;
        [Tooltip("Green bars that shrink from full width as the time runs out.")]
        public RectTransform timeLeftWhite;
        public RectTransform timeLeftBlack;
        public Text incrementDisplay;

        [Header("Performance")]
        [Tooltip("Seconds between two updates of the running clock. A longer interval does not make it less accurate.")]
        public float displayRefreshInterval = 0.05f;

        [Header("Time warning SFX")]
        public AudioSource warningAudioSource;
        public AudioClip oneMinuteWarningSfx;
        public AudioClip tenSecondWarningSfx;

        private const float MaximumTime = 60f * 60f * 99f;
        private const float LongWarning = 60f;
        private const float ShortWarning = 10f;
        private float[] timePresets = new float[] { 0f, 60f, 180f, 300f, 600f, 900f, 1800f }; // zero is no time control
        private float[] incrementPresets = new float[] { 0f, 1f, 2f, 3f, 5f, 10f, 15f, 30f };
        private Color warningColor = new Color(1f, 0.32f, 0.28f, 1f);
        private Color brightColor = new Color(0.58f, 0.95f, 0.95f, 1f);
        private Color dimColor = new Color(0.36f, 0.56f, 0.57f, 1f);

        private float startingTimeWhite;
        private float startingTimeBlack;
        private float lastTick;

        public void Start()
        {
            if (Networking.IsMaster) _ResetTimer(0f);
        }

        public override void OnDeserialization()
        {
            _RefreshDisplay();
        }

        public override void OnOwnershipTransferred(VRCPlayerApi newOwner)
        {
            chessManager._ReplaceSleepingOwners();
        }

        #region Display
        /// <summary>Tells the clock what a full bar means for the current game, zero when no game is running.</summary>
        public void _SetStartingTimes(float white, float black)
        {
            startingTimeWhite = white;
            startingTimeBlack = black;
            _RefreshDisplay();
        }

        public void _RefreshDisplay()
        {
            RefreshSide(true);
            RefreshSide(false);
            string puzzleNote = chessManager.GetPuzzleNote();
            incrementDisplay.text = puzzleNote == "" ? GetIncrementText() : puzzleNote;
        }

        private string GetIncrementText()
        {
            return incrementSeconds < 1f ? "No increment" : "+" + Mathf.RoundToInt(incrementSeconds) + "s per move";
        }

        private void RefreshSide(bool white)
        {
            float time = white ? timeWhite : timeBlack;
            float startingTime = white ? startingTimeWhite : startingTimeBlack;
            // Whole seconds are enough for the bars, and each change makes Unity redraw the clock.
            float timeLeft = startingTime <= 0f ? 1f : Mathf.Clamp01(Mathf.Ceil(time) / startingTime);
            Text display = white ? displayWhite : displayBlack;
            string puzzleText = chessManager.GetPuzzleClock(white);
            display.text = puzzleText == "" ? GetTimeText(time) : puzzleText;
            display.color = puzzleText == "" ? GetDigitColor(white, time) : brightColor;
            // The bars shrink towards each player's own end of the clock.
            if (white) timeLeftWhite.anchorMin = new Vector2(1f - timeLeft, 0f);
            else timeLeftBlack.anchorMax = new Vector2(timeLeft, 1f);
        }

        /// <summary>Dims the waiting player's clock, or before a game the one that is not being set.</summary>
        private Color GetDigitColor(bool white, float time)
        {
            if (time > 0f && time <= ShortWarning) return warningColor;
            bool highlighted = isStarted ? isCurrentSideWhite == white : splitSide != (white ? 2 : 1);
            return highlighted ? brightColor : dimColor;
        }

        private string GetTimeText(float time)
        {
            bool noTimeControl = timeWhite <= 0f && timeBlack <= 0f;
            return noTimeControl ? "--:--" : FormatTime(time);
        }

        /// <summary>Formats a clock as 6:51, 1:05:00 or, below ten seconds, 9.4.</summary>
        public string FormatTime(float time)
        {
            int total = (int)time;
            if (time > 0f && total < 10) return total + "." + (int)(time * 10f) % 10;
            string seconds = (total % 60).ToString("D2");
            if (total < 3600) return total / 60 + ":" + seconds;
            return total / 3600 + ":" + (total / 60 % 60).ToString("D2") + ":" + seconds;
        }
        #endregion

        #region Setting up the clock
        [PublicAPI] public void _TimeDown() { StepTime(false); }
        [PublicAPI] public void _TimeUp() { StepTime(true); }
        [PublicAPI] public void _IncrementDown() { StepIncrement(false); }
        [PublicAPI] public void _IncrementUp() { StepIncrement(true); }

        /// <summary>
        /// Chooses whose time - and + change: both players, White only, Black only,
        /// and back to both, which gives them the longer of the two times.
        /// </summary>
        [PublicAPI] public void _CycleSplit()
        {
            if (!CanSetUpClock()) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            splitSide = (byte)((splitSide + 1) % 3);
            float longest = Mathf.Max(timeWhite, timeBlack);
            // Two different times only make sense if there is a time control.
            if (longest <= 0f) longest = timePresets[1];
            if (splitSide == 0 || timeWhite <= 0f) SetBothTimes(longest);
            _RefreshDisplay();
        }

        private bool CanSetUpClock()
        {
            return !isStarted && !chessManager.inProgress;
        }

        private void StepTime(bool up)
        {
            if (!CanSetUpClock()) return;
            if (splitSide == 0)
            {
                SetBothTimes(StepPreset(timePresets, Mathf.Max(timeWhite, timeBlack), up));
                return;
            }
            bool white = splitSide == 1;
            float time = StepPreset(timePresets, white ? timeWhite : timeBlack, up);
            if (time > 0f) _SetTime(time, white); // the clock only runs with a time on both sides
        }

        private void StepIncrement(bool up)
        {
            if (!CanSetUpClock()) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            incrementSeconds = StepPreset(incrementPresets, incrementSeconds, up);
            _RefreshDisplay();
        }

        /// <summary>The next preset above or below a value, or the value itself at either end.</summary>
        private float StepPreset(float[] presets, float current, bool up)
        {
            for (int i = 0; i < presets.Length; i++)
            {
                float preset = presets[up ? i : presets.Length - 1 - i];
                if (up ? preset > current : preset < current) return preset;
            }
            return current;
        }

        /// <param name="time">Seconds</param>
        public void _SetTime(float time, bool white)
        {
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            time = Mathf.Clamp(time, 0f, MaximumTime);
            if (white) timeWhite = time;
            else timeBlack = time;
            RefreshSide(white);
        }

        private void SetBothTimes(float time)
        {
            _SetTime(time, true);
            _SetTime(time, false);
        }
        #endregion

        #region Running the clock
        public void _ResetTimer(float time)
        {
            splitSide = 0;
            isStarted = false;
            isCurrentSideWhite = true;
            SetBothTimes(time);
            _RefreshDisplay();
        }

        /// <summary>Goes on from the times of an earlier move.</summary>
        public void _RestoreClockState(float whiteTime, float blackTime, bool whiteSide)
        {
            isStarted = false;
            _SetTime(whiteTime, true);
            _SetTime(blackTime, false);
            _StartCountDown(whiteSide);
        }

        /// <summary>Starts the clock of one side, if the game has a time control.</summary>
        public void _StartCountDown(bool white)
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            isCurrentSideWhite = white;
            isStarted = timeWhite > 0f && timeBlack > 0f;
            splitSide = 0;
            lastTick = Time.time;
            _RefreshDisplay();
        }

        /// <summary>Ends the turn of the side whose clock is running.</summary>
        public void _SwitchSide()
        {
            if (!isStarted) return;
            _SetTime((isCurrentSideWhite ? timeWhite : timeBlack) + incrementSeconds, isCurrentSideWhite);
            _StartCountDown(!isCurrentSideWhite);
        }

        public void _StopForGameOver()
        {
            if (!isStarted) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            isStarted = false;
            _RefreshDisplay();
        }

        public void Update()
        {
            float elapsed = Time.time - lastTick;
            if (elapsed < displayRefreshInterval) return;
            // Also without a running clock: whoever takes it over goes on from the synced time.
            lastTick = Time.time;
            if (isStarted && Networking.IsOwner(gameObject)) Tick(elapsed);
        }

        private void Tick(float elapsed)
        {
            if (chessManager.GetTurn() < 0)
            {
                _StopForGameOver();
                return;
            }
            if (chessManager.IsPaused()) return;

            bool white = isCurrentSideWhite;
            float timeBefore = white ? timeWhite : timeBlack;
            float time = Mathf.Max(0f, timeBefore - elapsed);
            _SetTime(time, white);
            // No warning at the start of a game that lasts only a minute.
            bool isLongGame = (white ? startingTimeWhite : startingTimeBlack) > LongWarning;
            if (isLongGame && timeBefore >= LongWarning && time < LongWarning) PlayForEveryone(nameof(PlayOneMinuteWarning));
            if (timeBefore >= ShortWarning && time < ShortWarning) PlayForEveryone(nameof(PlayTenSecondWarning));
            if (time <= 0f) chessManager._LoseOnTime(white);
        }

        private void PlayForEveryone(string soundEvent)
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, soundEvent);
        }

        public void PlayOneMinuteWarning() { warningAudioSource.PlayOneShot(oneMinuteWarningSfx, 0.65f); }
        public void PlayTenSecondWarning() { warningAudioSource.PlayOneShot(tenSecondWarningSfx, 0.65f); }
        #endregion
    }
}
