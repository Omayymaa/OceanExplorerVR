using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Plays the agents' voice lines one at a time through the speaker's mouth (3D audio), with
    /// priorities, interruptions, per-line cooldowns and subtitle events. Lines without a clip still
    /// run for an estimated duration so subtitles and mouth animation keep working.
    /// </summary>
    public class VoiceSystem : MonoBehaviour
    {
        public static VoiceSystem Instance { get; private set; }

        public VoiceLibrary library;
        public AudioSource supervisorSource;
        public AudioSource driverSource;
        public float gapBetweenLines = 0.3f;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Le pilote est le joueur : il ne parle pas a sa place. Cocher pour rendre sa voix au personnage.")]
        public bool driverSpeaks = false;

        public VoiceLine Current { get; private set; }
        public bool Busy => Current != null || queue.Count > 0;
        public int QueueCount => queue.Count;

        public event Action<VoiceLine> LineStarted;
        public event Action<VoiceLine> LineFinished;

        struct Request
        {
            public VoiceLine line;
            public int priority;
            public float notBefore;
            public long order;
        }

        readonly List<Request> queue = new List<Request>();
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        readonly float[] sampleBuffer = new float[256];
        float endTime;
        float gapTimer;
        long counter;
        AudioSource currentSource;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary> Demander la lecture d'une réplique</summary>
        public bool Say(string id, int priority = 1, bool interrupt = false, float delay = 0f, float cooldown = 0f)
        {
            var line = library != null ? library.Get(id) : null;
            if (line == null)
            {
                Debug.LogWarning($"[Voice] Unknown line '{id}'");
                return false;
            }
            if (line.speaker == Speaker.Driver && !driverSpeaks) return false;
            if (cooldown > 0f && lastPlayed.TryGetValue(id, out float t) && Time.time - t < cooldown) return false;
            foreach (var q in queue)
                if (q.line == line) return false;
            if (Current == line && interrupt == false) return false;
            lastPlayed[id] = Time.time;

            if (interrupt)
            {
                queue.RemoveAll(r => r.priority < priority);
                if (Current != null) StopCurrent();
            }
            queue.Add(new Request { line = line, priority = priority, notBefore = Time.time + delay, order = counter++ });
            return true;
        }

        public bool IsSpeaking(Speaker s) => Current != null && Current.speaker == s;

        public void ClearQueue() => queue.Clear();

        /// <summary>Removes waiting lines that are out of date (order already executed).</summary>
        public void Cancel(params string[] ids) => queue.RemoveAll(r => Array.IndexOf(ids, r.line.id) >= 0);

        public void StopAll()
        {
            queue.Clear();
            if (Current != null) StopCurrent();
        }

        /// <summary> Calculer l'amplitude de la voix.</summary>
        public float GetAmplitude(Speaker s)
        {
            if (!IsSpeaking(s)) return 0f;
            if (currentSource != null && currentSource.isPlaying && currentSource.clip != null)
            {
                currentSource.GetOutputData(sampleBuffer, 0);
                float sum = 0f;
                for (int i = 0; i < sampleBuffer.Length; i++) sum += sampleBuffer[i] * sampleBuffer[i];
                return Mathf.Clamp01(Mathf.Sqrt(sum / sampleBuffer.Length) * 6f);
            }
            // No clip: synthetic syllable rhythm
            float t = Time.time * 9f;
            return Mathf.Clamp01(0.35f + 0.35f * Mathf.Sin(t) * Mathf.Sin(t * 0.37f + 1f));
        }

        static float EstimateDuration(string text) => 0.9f + (text?.Length ?? 0) * 0.062f;

        //Arrêter la réplique actuelle
        void StopCurrent()
        {
            if (currentSource != null) currentSource.Stop();
            var finished = Current;
            Current = null;
            currentSource = null;
            LineFinished?.Invoke(finished);
        }

        //Gérer la lecture des dialogues

        void Update()
        {
            if (Current != null)
            {
                bool done = Time.time >= endTime && (currentSource == null || !currentSource.isPlaying);
                if (done)
                {
                    var finished = Current;
                    Current = null;
                    currentSource = null;
                    gapTimer = gapBetweenLines;
                    LineFinished?.Invoke(finished);
                }
                return;
            }

            if (gapTimer > 0f)
            {
                gapTimer -= Time.deltaTime;
                return;
            }

            int best = -1;
            for (int i = 0; i < queue.Count; i++)
            {
                if (queue[i].notBefore > Time.time) continue;
                if (best < 0 || queue[i].priority > queue[best].priority ||
                    (queue[i].priority == queue[best].priority && queue[i].order < queue[best].order))
                    best = i;
            }
            if (best < 0) return;

            var req = queue[best];
            queue.RemoveAt(best);
            Play(req.line);
        }

        // Jouer une réplique
        void Play(VoiceLine line)
        {
            Current = line;
            currentSource = line.speaker == Speaker.Supervisor ? supervisorSource : driverSource;
            float duration = EstimateDuration(line.text);
            if (line.clip != null && currentSource != null)
            {
                currentSource.clip = line.clip;
                currentSource.volume = volume;
                currentSource.Play();
                duration = line.clip.length;
            }
            else
            {
                currentSource = null;
            }
            endTime = Time.time + duration;
            LineStarted?.Invoke(line);
        }
    }
}
