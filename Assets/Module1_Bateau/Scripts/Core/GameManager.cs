using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace OceanExplorer
{
    // Les différents états possibles du jeu (Menu, en cours, en pause ou terminé).
    public enum GameState { Menu, Playing, Paused, Ended }

    /// <summary>Game flow: title menu, mission, pause, end screen, restart.</summary>
    [DefaultExecutionOrder(-80)]
    public class GameManager : MonoBehaviour
    {
        // Instance unique (Pattern Singleton) pour accéder facilement au GameManager depuis n'importe quel autre script.
        public static GameManager Instance { get; private set; }

        public BoatController boat;
        public MissionManager mission;

        public GameState State { get; private set; } = GameState.Menu;
        public bool AcceptsDrivingInput => State == GameState.Playing;
        public event Action<GameState> StateChanged;

        GameState stateBeforePause;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Start()
        {
            if (mission != null) mission.Finished += OnMissionFinished;
            SetState(GameState.Menu);
        }

        void SetState(GameState s)
        {
            State = s;
            if (boat != null) boat.ControlsLocked = s != GameState.Playing;
            StateChanged?.Invoke(s);
        }

        public void StartMission()
        {
            SetState(GameState.Playing);
            mission?.BeginMission();
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                stateBeforePause = State;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                SetState(stateBeforePause);
            }
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : "NavigationSimulator");
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnMissionFinished(bool success)
        {
            Invoke(nameof(ShowEnd), success ? 6f : 4f);
        }

        void ShowEnd() => SetState(GameState.Ended);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame && (State == GameState.Playing || State == GameState.Paused)) TogglePause();
            if (kb.f1Key.wasPressedThisFrame) HUDController.Instance?.ToggleHelp();
            if (kb.f2Key.wasPressedThisFrame) HUDController.Instance?.ToggleHud();
            if (kb.mKey.wasPressedThisFrame && VoiceSystem.Instance != null)
            {
                var v = VoiceSystem.Instance;
                v.volume = v.volume > 0f ? 0f : 1f;
                SimEvents.Notify(v.volume > 0f ? "Voix activées" : "Voix coupées (sous-titres conservés)");
            }
            if (State == GameState.Menu)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) StartMission();
            }
            if ((State == GameState.Paused || State == GameState.Ended) && kb.rKey.wasPressedThisFrame) Restart();
        }
    }
}
