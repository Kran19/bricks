using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Explicit top-level game states.</summary>
    public enum GameState
    {
        Loading = 0,
        MainMenu = 1,
        /// <summary>Run prepared; HOW TO PLAY (first run) or the TAP-to-start cue is showing.</summary>
        Ready = 2,
        Playing = 3,
        Paused = 4,
        GameOver = 5
    }

    /// <summary>
    /// Finite state machine with an explicit transition table. Illegal transitions are rejected (and logged),
    /// which prevents duplicate game-start and duplicate game-over flows.
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        public GameState CurrentState { get; private set; } = GameState.Loading;
        public GameState PreviousState { get; private set; } = GameState.Loading;

        /// <summary>Number of transitions into <see cref="GameState.GameOver"/> since startup.</summary>
        public int GameOverCount { get; private set; }
        /// <summary>Number of transitions into <see cref="GameState.Playing"/> from <see cref="GameState.Ready"/>.</summary>
        public int RunStartCount { get; private set; }
        public int RejectedTransitionCount { get; private set; }

        public event Action<GameState, GameState> OnStateChanged;

        public bool IsLoading => CurrentState == GameState.Loading;
        public bool IsMainMenu => CurrentState == GameState.MainMenu;
        public bool IsReady => CurrentState == GameState.Ready;
        public bool IsPlaying => CurrentState == GameState.Playing;
        public bool IsGameOver => CurrentState == GameState.GameOver;
        public bool IsPaused => CurrentState == GameState.Paused;

        public static bool CanTransition(GameState from, GameState to)
        {
            switch (from)
            {
                case GameState.Loading:
                    return to == GameState.MainMenu;
                case GameState.MainMenu:
                    return to == GameState.Ready || to == GameState.MainMenu;
                case GameState.Ready:
                    // Ready -> Ready re-shows the cue (e.g. HOW TO PLAY -> CONTINUE); Ready -> MainMenu = back.
                    return to == GameState.Playing || to == GameState.MainMenu || to == GameState.Ready;
                case GameState.Playing:
                    return to == GameState.Paused || to == GameState.GameOver || to == GameState.MainMenu;
                case GameState.Paused:
                    return to == GameState.Playing || to == GameState.Ready || to == GameState.MainMenu;
                case GameState.GameOver:
                    return to == GameState.Ready || to == GameState.MainMenu;
                default:
                    return false;
            }
        }

        /// <summary>Attempts a transition. Returns false (and changes nothing) if it is not allowed.</summary>
        public bool TrySetState(GameState newState)
        {
            if (!CanTransition(CurrentState, newState))
            {
                RejectedTransitionCount++;
                return false;
            }

            PreviousState = CurrentState;
            CurrentState = newState;
            if (newState == GameState.GameOver) GameOverCount++;
            if (newState == GameState.Playing && PreviousState == GameState.Ready) RunStartCount++;
            OnStateChanged?.Invoke(PreviousState, CurrentState);
            return true;
        }

        /// <summary>Legacy setter; routes through the transition table.</summary>
        public void SetState(GameState newState, bool forceNotify = false)
        {
            if (CurrentState == newState && !forceNotify) return;
            if (!TrySetState(newState))
            {
                Debug.LogWarning($"[GameState] Rejected transition {CurrentState} -> {newState}");
            }
        }

        /// <summary>Test hook: restores the initial state.</summary>
        public void ResetForTesting()
        {
            CurrentState = GameState.Loading;
            PreviousState = GameState.Loading;
            GameOverCount = 0;
            RunStartCount = 0;
            RejectedTransitionCount = 0;
        }
    }
}
