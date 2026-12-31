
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
        public byte moves;
        [UdonSynced][HideInInspector]
        public float incrementSeconds;

        public ChessManager chessManager;
        public Text displayBlack;
        public Text millisecondsDisplayBlack;
        public Text displayWhite;
        public Text millisecondsDisplayWhite;
        public Text displayMoves;
        public Text incrementDisplay;
        public Button incrementButton;
        public Text compactWhiteIncrementDisplay;
        public Text compactBlackIncrementDisplay;
        public Button compactWhiteIncrementButton;
        public Button compactBlackIncrementButton;
        public Button whitePresetButton;
        public Button blackPresetButton;
        public Text whitePresetLabel;
        public Text blackPresetLabel;
        public TimerButton whiteButton;
        public TimerButton blackButton;

        [Header("Performance")]
        [Tooltip("Clock UI update rate while running. The clock value still uses Time.time, so throttling does not reduce accuracy.")]
        public float displayRefreshInterval = 0.05f;

        [Header("Time warning SFX")]
        public AudioSource warningAudioSource;
        public AudioClip oneMinuteWarningSfx;
        public AudioClip tenSecondWarningSfx;
        

        private float startingTime;
        private float startedCountingDownTime;
        private bool minuteWarnedWhite;
        private bool minuteWarnedBlack;
        private bool tenSecondWarnedWhite;
        private bool tenSecondWarnedBlack;
        private float nextOwnerDisplayRefreshTime;
        
        /// <summary>
        /// Formats the time to hours:minutes:seconds milliseconds
        /// </summary>
        /// <param name="time"></param>
        /// <returns></returns>
        public string GetTimeString(float time)
        {
            TimeSpan timeSpan = TimeSpan.FromSeconds(time);
            string timeText = string.Format("{0:D2}:{1:D2}:{2:D2} {3:D3}", timeSpan.Days * 24 + timeSpan.Hours, timeSpan.Minutes, timeSpan.Seconds,timeSpan.Milliseconds);
            return timeText;

        }

        public void _RefreshDisplay()
        {
            string[] timeBlackStrings = GetTimeString(timeBlack).Split(' ');
            string[] timeWhiteStrings = GetTimeString(timeWhite).Split(' ');
            displayBlack.text = timeBlackStrings[0];
            displayWhite.text = timeWhiteStrings[0];
            millisecondsDisplayBlack.text = timeBlackStrings[1];
            millisecondsDisplayWhite.text = timeWhiteStrings[1];
            displayMoves.text = moves.ToString("D3");
            if (incrementDisplay != null)
                incrementDisplay.text = "INCREMENT +" + Mathf.RoundToInt(incrementSeconds) + "s";
            string compactIncrement = "INCREMENT +" + Mathf.RoundToInt(incrementSeconds) + "s";
            if (compactWhiteIncrementDisplay != null) compactWhiteIncrementDisplay.text = compactIncrement;
            if (compactBlackIncrementDisplay != null) compactBlackIncrementDisplay.text = compactIncrement;
            bool clockSetupAllowed = !isStarted && (chessManager == null || !chessManager.inProgress);
            if (incrementButton != null) incrementButton.interactable = clockSetupAllowed;
            if (compactWhiteIncrementButton != null) compactWhiteIncrementButton.interactable = clockSetupAllowed;
            if (compactBlackIncrementButton != null) compactBlackIncrementButton.interactable = clockSetupAllowed;
            if (whitePresetButton != null) whitePresetButton.interactable = clockSetupAllowed;
            if (blackPresetButton != null) blackPresetButton.interactable = clockSetupAllowed;
            if (whitePresetLabel != null) whitePresetLabel.text = "WHITE  " + GetPresetTimeString(timeWhite);
            if (blackPresetLabel != null) blackPresetLabel.text = "BLACK  " + GetPresetTimeString(timeBlack);
            Color lcdDigit = new Color(0.07843f, 0.17255f, 0.27059f, 1f); // #142C45
            Color criticalDigit = new Color(0.77647f, 0.23922f, 0.29020f, 1f); // #C63D4A
            Color blackColor = timeBlack <= 10f && timeBlack > 0f ? criticalDigit : lcdDigit;
            Color whiteColor = timeWhite <= 10f && timeWhite > 0f ? criticalDigit : lcdDigit;
            displayBlack.color = blackColor;
            millisecondsDisplayBlack.color = blackColor;
            displayWhite.color = whiteColor;
            millisecondsDisplayWhite.color = whiteColor;
            whiteButton.SetRaised(isCurrentSideWhite);
            blackButton.SetRaised(!isCurrentSideWhite);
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

        public void _AddTime(float time)
        {
            if (!isStarted)
            {
                _SetTime(timeWhite + time, true);
                _SetTime(timeBlack + time, false);
            }
        }
        [PublicAPI] public void _Add30s()
        {
            _AddTime(30);
        }
        [PublicAPI] public void _Add1m()
        {
            _AddTime(60);
        }
        [PublicAPI] public void _Add15m()
        {
            _AddTime(60 * 15);
        }

        private string GetPresetTimeString(float seconds)
        {
            int total = Mathf.RoundToInt(seconds);
            int minutes = total / 60;
            int remainingSeconds = total % 60;
            return minutes.ToString("D2") + ":" + remainingSeconds.ToString("D2");
        }

        private float NextPreset(float current)
        {
            if (current < 60f) return 60f;
            if (current < 180f) return 180f;
            if (current < 300f) return 300f;
            if (current < 600f) return 600f;
            if (current < 900f) return 900f;
            if (current < 1800f) return 1800f;
            return 60f;
        }

        [PublicAPI] public void _CycleWhitePreset()
        {
            if (isStarted || (chessManager != null && chessManager.inProgress)) return;
            _SetTime(NextPreset(timeWhite), true);
        }

        [PublicAPI] public void _CycleBlackPreset()
        {
            if (isStarted || (chessManager != null && chessManager.inProgress)) return;
            _SetTime(NextPreset(timeBlack), false);
        }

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

        /// <summary>Cycles through common Fischer increment values before the clock starts.</summary>
        [PublicAPI] public void _CycleIncrement()
        {
            if (isStarted || (chessManager != null && chessManager.inProgress)) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            if (incrementSeconds < 1f) incrementSeconds = 1f;
            else if (incrementSeconds < 2f) incrementSeconds = 2f;
            else if (incrementSeconds < 3f) incrementSeconds = 3f;
            else if (incrementSeconds < 5f) incrementSeconds = 5f;
            else if (incrementSeconds < 10f) incrementSeconds = 10f;
            else if (incrementSeconds < 15f) incrementSeconds = 15f;
            else if (incrementSeconds < 30f) incrementSeconds = 30f;
            else incrementSeconds = 0f;
            _RefreshDisplay();
        }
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
                if (moves < 255) { moves++; }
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
            isStarted = false;
            moves = 0;
            isCurrentSideWhite = true;
            _RefreshDisplay();
        }
        [PublicAPI] public void _ResetTimerEvent()
        {
            if (chessManager != null && chessManager.inProgress) return;
            _ResetTimer(0);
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
            if (!success && newTime <= 0 && chessManager.automatedTimer && chessManager.inProgress)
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
