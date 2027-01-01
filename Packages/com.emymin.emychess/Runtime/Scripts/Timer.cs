
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using System;
using Emychess.Interactions;
using JetBrains.Annotations;
using VRC.Udon.Common.Interfaces;

namespace Emychess
{
    /// <summary>
    /// Timer behaviour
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
        [UdonSynced][HideInInspector]
        public bool splitTime;

        public ChessManager chessManager;
        public Text displayWhite;
        public Text displayBlack;
        [Tooltip("Green bars that shrink from full width as the time runs out.")]
        public RectTransform timeLeftWhite;
        public RectTransform timeLeftBlack;
        public Text incrementDisplay;
        [Tooltip("Buttons for one time that both players share, shown unless the time is split.")]
        public GameObject sharedTimeButtons;
        [Tooltip("Buttons for each player's own time, shown while the time is split.")]
        public GameObject splitTimeButtons;
        public Text splitLabel;

        [Header("Performance")]
        [Tooltip("Clock UI update rate while running. The clock value still uses Time.time, so throttling does not reduce accuracy.")]
        public float displayRefreshInterval = 0.05f;

        [Header("Time warning SFX")]
        public AudioSource warningAudioSource;
        public AudioClip oneMinuteWarningSfx;
        public AudioClip tenSecondWarningSfx;
        

        private float[] timePresets = new float[] { 0f, 60f, 180f, 300f, 600f, 900f, 1800f }; // zero is no time control
        private float[] incrementPresets = new float[] { 0f, 1f, 2f, 3f, 5f, 10f, 15f, 30f };

        private float startingTime;
        private float startingTimeWhite;
        private float startingTimeBlack;
        private float startedCountingDownTime;
        private bool minuteWarnedWhite;
        private bool minuteWarnedBlack;
        private bool tenSecondWarnedWhite;
        private bool tenSecondWarnedBlack;
        private float nextOwnerDisplayRefreshTime;
        
        /// <summary>Formats a clock as 6:51, 1:05:00 or, below ten seconds, 9.4.</summary>
        public string GetTimeString(float time)
        {
            if (timeWhite <= 0f && timeBlack <= 0f) return "--:--"; // no time control
            int total = (int)time;
            if (time > 0f && total < 10) return total + "." + (int)(time * 10f) % 10;
            string seconds = (total % 60).ToString("D2");
            if (total < 3600) return total / 60 + ":" + seconds;
            return total / 3600 + ":" + (total / 60 % 60).ToString("D2") + ":" + seconds;
        }

        /// <summary>Tells the clock what a full bar means for the current game, zero when no game is running.</summary>
        public void _SetStartingTimes(float white, float black)
        {
            startingTimeWhite = white;
            startingTimeBlack = black;
            _RefreshDisplay();
        }

        private float GetTimeLeft(float time, float fullTime)
        {
            return fullTime <= 0f ? 1f : Mathf.Clamp01(time / fullTime);
        }

        private Color GetDigitColor(float time, bool isRunning)
        {
            if (time > 0f && time <= 10f) return new Color(1f, 0.32f, 0.28f, 1f);
            return isRunning || !isStarted ? new Color(0.58f, 0.95f, 0.95f, 1f) : new Color(0.36f, 0.56f, 0.57f, 1f);
        }

        public void _RefreshDisplay()
        {
            displayWhite.text = GetTimeString(timeWhite);
            displayBlack.text = GetTimeString(timeBlack);
            displayWhite.color = GetDigitColor(timeWhite, isCurrentSideWhite);
            displayBlack.color = GetDigitColor(timeBlack, !isCurrentSideWhite);
            // The bars shrink towards each player's own end of the clock.
            timeLeftWhite.anchorMin = new Vector2(1f - GetTimeLeft(timeWhite, startingTimeWhite), 0f);
            timeLeftBlack.anchorMax = new Vector2(GetTimeLeft(timeBlack, startingTimeBlack), 1f);
            incrementDisplay.text = incrementSeconds < 1f ? "No increment" : "+" + Mathf.RoundToInt(incrementSeconds) + "s per move";
            sharedTimeButtons.SetActive(!splitTime);
            splitTimeButtons.SetActive(splitTime);
            splitLabel.text = splitTime ? "Merge" : "Split";
        }
        public override void OnDeserialization()
        {
            _RefreshDisplay();
        }

        /// <summary>
        /// Sets the time for a specific side
        /// </summary>
        /// <param name="time">Time in seconds, maximum is 99 hours</param>
        /// <param name="white">Specified side</param>
        /// <returns></returns>
        public bool _SetTime(float time,bool white)
        {
            if (time <= 60 * 60 * 99 && time>=0)
            {
                if (Networking.GetOwner(this.gameObject) != Networking.LocalPlayer)
                {
                    Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
                }

                if (white)
                {
                    timeWhite = time;
                    if (time > 60f) minuteWarnedWhite = false;
                    if (time > 10f) tenSecondWarnedWhite = false;
                }
                else
                {
                    timeBlack = time;
                    if (time > 60f) minuteWarnedBlack = false;
                    if (time > 10f) tenSecondWarnedBlack = false;
                }
                _RefreshDisplay();
                return true;
            }
            else { return false; }
        }
        /// <summary>
        /// Sets the time for both sides, see <see cref="_SetTime(float, bool)"/>
        /// </summary>
        /// <param name="time"></param>
        /// <returns></returns>
        public bool _SetTimeBothSides(float time)
        {
            bool successwhite = _SetTime(time, true);
            bool successblack = _SetTime(time, false);
            return successwhite && successblack;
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

        private bool CanSetUpClock()
        {
            return !isStarted && (chessManager == null || !chessManager.inProgress);
        }

        private void StepBothClocks(bool up)
        {
            if (!CanSetUpClock()) return;
            _SetTimeBothSides(StepPreset(timePresets, Mathf.Max(timeWhite, timeBlack), up));
        }

        [PublicAPI] public void _TimeDown() { StepBothClocks(false); }
        [PublicAPI] public void _TimeUp() { StepBothClocks(true); }

        /// <summary>
        /// Switches between one shared time and a separate time for each player.
        /// The clock only runs with a time on both sides, so splitting sets one if
        /// there is none yet. Merging gives both players the longer time.
        /// </summary>
        [PublicAPI] public void _ToggleSplitTime()
        {
            if (!CanSetUpClock()) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            splitTime = !splitTime;
            float time = Mathf.Max(timeWhite, timeBlack);
            _SetTimeBothSides(splitTime && time <= 0f ? timePresets[1] : time);
        }

        private void StepOneClock(bool white, bool up)
        {
            if (!CanSetUpClock() || !splitTime) return;
            float time = StepPreset(timePresets, white ? timeWhite : timeBlack, up);
            if (time > 0f) _SetTime(time, white);
        }

        [PublicAPI] public void _WhiteTimeDown() { StepOneClock(true, false); }
        [PublicAPI] public void _WhiteTimeUp() { StepOneClock(true, true); }
        [PublicAPI] public void _BlackTimeDown() { StepOneClock(false, false); }
        [PublicAPI] public void _BlackTimeUp() { StepOneClock(false, true); }

        public void _RestoreClockState(float whiteTime, float blackTime, bool whiteSide, bool started)
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            timeWhite = Mathf.Max(0f, whiteTime);
            timeBlack = Mathf.Max(0f, blackTime);
            isCurrentSideWhite = whiteSide;
            isStarted = started && timeWhite > 0f && timeBlack > 0f;
            startedCountingDownTime = Time.time;
            startingTime = whiteSide ? timeWhite : timeBlack;
            _RefreshDisplay();
        }

        private void StepIncrement(bool up)
        {
            if (!CanSetUpClock()) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            incrementSeconds = StepPreset(incrementPresets, incrementSeconds, up);
            _RefreshDisplay();
        }

        [PublicAPI] public void _IncrementDown() { StepIncrement(false); }
        [PublicAPI] public void _IncrementUp() { StepIncrement(true); }

        /// <summary>
        /// Start the timer for the specified side
        /// </summary>
        /// <param name="white"></param>
        public void _StartCountDown(bool white)
        {
            if (chessManager == null || !chessManager.inProgress || chessManager.IsGameFinished()) return;
            if(timeBlack>0 && timeWhite > 0)
            {

                Networking.SetOwner(Networking.LocalPlayer, this.gameObject); //TODO the side currently counting down should have ownership of the timer
                isCurrentSideWhite = white;
                startedCountingDownTime = Time.time;
                startingTime = white ? timeWhite : timeBlack;
                isStarted = true;
            }
            _RefreshDisplay();
        }
        public void _ResetTimer(float time)
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            minuteWarnedWhite = minuteWarnedBlack = false;
            tenSecondWarnedWhite = tenSecondWarnedBlack = false;
            _SetTimeBothSides(time);
            splitTime = false;
            isStarted = false;
            isCurrentSideWhite = true;
            _RefreshDisplay();
        }
        /// <summary>
        /// Switches the currently counting down side
        /// </summary>
        public void _SwitchSide()
        {
            if (!isStarted || chessManager == null || !chessManager.inProgress || chessManager.IsGameFinished()) return;
            if (isStarted && incrementSeconds > 0f)
            {
                float currentTime = isCurrentSideWhite ? timeWhite : timeBlack;
                float maximumTime = 60f * 60f * 99f;
                _SetTime(Mathf.Min(currentTime + incrementSeconds, maximumTime), isCurrentSideWhite);
            }
            _StartCountDown(!isCurrentSideWhite);
        }

        private void CheckTimeWarnings(float previousTime, float newTime, bool white)
        {
            if (previousTime >= 60f && newTime < 60f &&
                (white ? !minuteWarnedWhite : !minuteWarnedBlack))
            {
                if (white) minuteWarnedWhite = true; else minuteWarnedBlack = true;
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayOneMinuteWarning));
            }
            if (previousTime >= 10f && newTime < 10f &&
                (white ? !tenSecondWarnedWhite : !tenSecondWarnedBlack))
            {
                if (white) tenSecondWarnedWhite = true; else tenSecondWarnedBlack = true;
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayTenSecondWarning));
            }
        }

        [PublicAPI] public void PlayOneMinuteWarning()
        {
            AudioClip clip = oneMinuteWarningSfx != null ? oneMinuteWarningSfx : chessManager.board.pieceMovedClip;
            PlayWarningClip(clip);
        }

        [PublicAPI] public void PlayTenSecondWarning()
        {
            AudioClip clip = tenSecondWarningSfx != null ? tenSecondWarningSfx : chessManager.board.pieceCapturedClip;
            PlayWarningClip(clip);
        }

        private void PlayWarningClip(AudioClip clip)
        {
            AudioSource source = warningAudioSource != null ? warningAudioSource : chessManager.sfxAudioSource;
            if (source != null && clip != null) source.PlayOneShot(clip, 0.65f);
        }

        public void Update()
        {
            if (Networking.GetOwner(this.gameObject) != Networking.LocalPlayer || !isStarted) return;
            if (chessManager == null || !chessManager.inProgress || chessManager.IsGameFinished())
            {
                _StopForGameOver();
                return;
            }
            if (Time.time < nextOwnerDisplayRefreshTime) return;

            float interval = displayRefreshInterval < 0.02f ? 0.02f : displayRefreshInterval;
            nextOwnerDisplayRefreshTime = Time.time + interval;
            float previousTime = isCurrentSideWhite ? timeWhite : timeBlack;
            float newTime = startingTime - (Time.time - startedCountingDownTime);
            CheckTimeWarnings(previousTime, newTime, isCurrentSideWhite);
            bool success = _SetTime(newTime, isCurrentSideWhite);
            if (!success && newTime <= 0 && chessManager.inProgress)
            {
                _SetTime(0f, isCurrentSideWhite);
                isStarted = false;
                bool winningSide = !isCurrentSideWhite;
                if (chessManager.board.currentRules.HasInsufficientMaterial(winningSide, chessManager.board))
                {
                    chessManager.gameOverMessage._SetGameOverMessage(8, winningSide);
                    chessManager.SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ChessManager.PlayDrawSfx));
                    return;
                }
                chessManager.gameOverMessage._SetGameOverMessage(3, winningSide);
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(PlayTimeUpVictory));
            }
        }

        public void _StopForGameOver()
        {
            if (!isStarted) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            if (isCurrentSideWhite) timeWhite = Mathf.Max(0f, timeWhite);
            else timeBlack = Mathf.Max(0f, timeBlack);
            isStarted = false;
            _RefreshDisplay();
        }

        [PublicAPI] public void PlayTimeUpVictory()
        {
            chessManager.PlayWinSfx();
        }
        public void Start()
        {
            if (Networking.IsMaster) { _ResetTimer(0); }
        }

    }

}
