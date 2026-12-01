using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace OceanExplorer.EditorTools
{
    /// <summary>
    /// Generates the voices of the two agents with the ElevenLabs text-to-speech API.
    /// The API key is read from the ELEVENLABS_API_KEY environment variable or typed in this
    /// window (stored only in this computer's EditorPrefs, never in the project).
    /// Menu: Ocean Explorer > Voix ElevenLabs.
    /// </summary>
    public class ElevenLabsVoiceGenerator : EditorWindow
    {
        const string KeyPref = "OceanExplorer.ElevenLabs.ApiKey";
        const string ModelPref = "OceanExplorer.ElevenLabs.Model";
        const string Api = "https://api.elevenlabs.io/v1";

        string apiKey;
        string model = "eleven_multilingual_v2";
        float stability = 0.45f, similarity = 0.8f, style = 0.25f;
        Vector2 scroll;
        string status = "";
        readonly List<(string id, string name)> voices = new List<(string, string)>();
        int supIndex = -1, drvIndex = -1;

        static readonly Queue<(string id, string voiceId, string text)> jobs = new Queue<(string, string, string)>();
        static UnityWebRequest current;
        static string currentId;
        static int done, failed;
        static string jobKey, jobModel;
        static float jobStability = 0.45f, jobSimilarity = 0.8f, jobStyle = 0.25f;

        [MenuItem("Ocean Explorer/Voix ElevenLabs", priority = 21)]
        static void Open() => GetWindow<ElevenLabsVoiceGenerator>("Voix ElevenLabs").minSize = new Vector2(520, 520);

        void OnEnable()
        {
            apiKey = EditorPrefs.GetString(KeyPref, Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY") ?? "");
            model = EditorPrefs.GetString(ModelPref, model);
        }

        static string ResolveKey(string typed)
        {
            if (!string.IsNullOrEmpty(typed)) return typed;
            var env = Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY");
            if (string.IsNullOrEmpty(env)) env = Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY", EnvironmentVariableTarget.User);
            return env ?? "";
        }

        void OnGUI()
        {
            var lib = AssetDatabase.LoadAssetAtPath<VoiceLibrary>(SimulatorSceneBuilder.VoiceLibraryPath);
            EditorGUILayout.LabelField("Voix des agents — ElevenLabs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("1. Collez votre clé API ElevenLabs (ou définissez la variable d'environnement ELEVENLABS_API_KEY).\n" +
                                    "2. Choisissez une voix pour le capitaine (superviseur) et une pour le pilote.\n" +
                                    "3. Cliquez sur « Générer toutes les voix ». Les fichiers MP3 sont enregistrés dans Assets/Module1_Bateau/Audio/Voices.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            apiKey = EditorGUILayout.PasswordField("Clé API", apiKey);
            model = EditorGUILayout.TextField("Modèle", model);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetString(KeyPref, apiKey);
                EditorPrefs.SetString(ModelPref, model);
            }
            stability = EditorGUILayout.Slider("Stabilité", stability, 0f, 1f);
            similarity = EditorGUILayout.Slider("Similarité", similarity, 0f, 1f);
            style = EditorGUILayout.Slider("Style / expressivité", style, 0f, 1f);

            if (lib == null)
            {
                if (GUILayout.Button("Créer la bibliothèque de voix")) SimulatorSceneBuilder.RefreshVoiceLibrary();
                return;
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Lister mes voix ElevenLabs")) FetchVoices();
            if (voices.Count > 0)
            {
                var names = voices.ConvertAll(v => v.name).ToArray();
                if (supIndex < 0) supIndex = voices.FindIndex(v => v.id == lib.supervisorVoiceId);
                if (drvIndex < 0) drvIndex = voices.FindIndex(v => v.id == lib.driverVoiceId);
                int s = EditorGUILayout.Popup("Voix du capitaine", Mathf.Max(0, supIndex), names);
                int d = EditorGUILayout.Popup("Voix du pilote", Mathf.Max(0, drvIndex), names);
                if (s != supIndex || d != drvIndex)
                {
                    supIndex = s;
                    drvIndex = d;
                    lib.supervisorVoiceId = voices[s].id;
                    lib.driverVoiceId = voices[d].id;
                    EditorUtility.SetDirty(lib);
                }
            }
            lib.supervisorVoiceId = EditorGUILayout.TextField("ID voix capitaine", lib.supervisorVoiceId);
            lib.driverVoiceId = EditorGUILayout.TextField("ID voix pilote", lib.driverVoiceId);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(current != null))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Générer toutes les voix", GUILayout.Height(30))) Enqueue(lib, false);
                if (GUILayout.Button("Générer les voix manquantes", GUILayout.Height(30))) Enqueue(lib, true);
                EditorGUILayout.EndHorizontal();
            }
            if (current != null || jobs.Count > 0)
                EditorGUILayout.HelpBox($"Génération en cours : {currentId}  ({done} faites, {jobs.Count} restantes, {failed} erreurs)", MessageType.None);
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Répliques ({lib.lines.Count})", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var l in lib.lines)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(l.clip != null ? "✔" : "·", GUILayout.Width(14));
                EditorGUILayout.LabelField(l.speaker == Speaker.Supervisor ? "CAP" : "PIL", GUILayout.Width(30));
                EditorGUILayout.LabelField(l.text, EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("▶", GUILayout.Width(26)) && l.clip != null) PlayClip(l.clip);
                using (new EditorGUI.DisabledScope(current != null))
                    if (GUILayout.Button("Gén.", GUILayout.Width(40))) EnqueueOne(lib, l);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }

        void Update()
        {
            if (current != null || jobs.Count > 0) Repaint();
        }

        void FetchVoices()
        {
            string key = ResolveKey(apiKey);
            if (string.IsNullOrEmpty(key)) { status = "Clé API manquante."; return; }
            var req = UnityWebRequest.Get(Api + "/voices");
            req.SetRequestHeader("xi-api-key", key);
            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                if (req.result != UnityWebRequest.Result.Success)
                {
                    status = "Erreur : " + req.error + " " + req.downloadHandler.text;
                }
                else
                {
                    voices.Clear();
                    var list = JsonUtility.FromJson<VoiceList>(req.downloadHandler.text);
                    foreach (var v in list.voices)
                    {
                        string lang = v.labels != null && !string.IsNullOrEmpty(v.labels.accent) ? $" ({v.labels.accent}, {v.labels.gender})" : "";
                        voices.Add((v.voice_id, v.name + lang));
                    }
                    status = $"{voices.Count} voix disponibles.";
                }
                req.Dispose();
                Repaint();
            };
        }

        [Serializable] class VoiceLabels { public string accent; public string gender; }
        [Serializable] class VoiceItem { public string voice_id; public string name; public VoiceLabels labels; }
        [Serializable] class VoiceList { public VoiceItem[] voices; }
        [Serializable] class VoiceSettings { public float stability; public float similarity_boost; public float style; public bool use_speaker_boost = true; }
        [Serializable] class TtsRequest { public string text; public string model_id; public VoiceSettings voice_settings; }

        void Enqueue(VoiceLibrary lib, bool missingOnly)
        {
            jobKey = ResolveKey(apiKey);
            jobModel = model;
            jobStability = stability;
            jobSimilarity = similarity;
            jobStyle = style;
            if (string.IsNullOrEmpty(jobKey)) { status = "Clé API manquante."; return; }
            foreach (var l in lib.lines)
                if (!missingOnly || l.clip == null)
                    jobs.Enqueue((l.id, l.speaker == Speaker.Supervisor ? lib.supervisorVoiceId : lib.driverVoiceId, l.text));
            StartQueue();
        }

        void EnqueueOne(VoiceLibrary lib, VoiceLine l)
        {
            jobKey = ResolveKey(apiKey);
            jobModel = model;
            if (string.IsNullOrEmpty(jobKey)) { status = "Clé API manquante."; return; }
            jobs.Enqueue((l.id, l.speaker == Speaker.Supervisor ? lib.supervisorVoiceId : lib.driverVoiceId, l.text));
            StartQueue();
        }

        /// <summary>Entry point for automation: generates every line using ELEVENLABS_API_KEY.</summary>
        public static string GenerateAllFromEnvironment(bool missingOnly = false)
        {
            jobKey = ResolveKey(null);
            if (string.IsNullOrEmpty(jobKey)) return "ELEVENLABS_API_KEY is not set";
            jobModel = EditorPrefs.GetString(ModelPref, "eleven_multilingual_v2");
            var lib = SimulatorSceneBuilder.RefreshVoiceLibrary();
            foreach (var l in lib.lines)
                if (!missingOnly || l.clip == null)
                    jobs.Enqueue((l.id, l.speaker == Speaker.Supervisor ? lib.supervisorVoiceId : lib.driverVoiceId, l.text));
            StartQueue();
            return $"queued {jobs.Count} lines";
        }

        public static string QueueStatus => $"done={done} failed={failed} remaining={jobs.Count} current={currentId}";

        static void StartQueue()
        {
            done = 0;
            failed = 0;
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
        }

        static void Pump()
        {
            if (current != null)
            {
                if (!current.isDone) return;
                if (current.result == UnityWebRequest.Result.Success)
                {
                    Directory.CreateDirectory(SimulatorSceneBuilder.VoiceClipDir);
                    string path = $"{SimulatorSceneBuilder.VoiceClipDir}/{currentId}.mp3";
                    File.WriteAllBytes(path, current.downloadHandler.data);
                    foreach (var other in new[] { ".wav", ".ogg" })
                        if (File.Exists($"{SimulatorSceneBuilder.VoiceClipDir}/{currentId}{other}")) AssetDatabase.DeleteAsset($"{SimulatorSceneBuilder.VoiceClipDir}/{currentId}{other}");
                    done++;
                }
                else
                {
                    failed++;
                    Debug.LogWarning($"[ElevenLabs] {currentId}: {current.error} {current.downloadHandler.text}");
                }
                current.Dispose();
                current = null;
                currentId = null;
            }
            if (jobs.Count == 0)
            {
                EditorApplication.update -= Pump;
                AssetDatabase.Refresh();
                SimulatorSceneBuilder.RefreshVoiceLibrary();
                Debug.Log($"[ElevenLabs] Terminé : {done} voix générées, {failed} erreurs.");
                return;
            }
            var job = jobs.Dequeue();
            var body = new TtsRequest
            {
                text = job.text,
                model_id = jobModel,
                voice_settings = new VoiceSettings { stability = jobStability, similarity_boost = jobSimilarity, style = jobStyle },
            };
            var req = new UnityWebRequest($"{Api}/text-to-speech/{job.voiceId}?output_format=mp3_44100_128", "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
                downloadHandler = new DownloadHandlerBuffer(),
            };
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Accept", "audio/mpeg");
            req.SetRequestHeader("xi-api-key", jobKey);
            req.SendWebRequest();
            current = req;
            currentId = job.id;
        }

        static void PlayClip(AudioClip clip)
        {
            var type = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var method = type?.GetMethod("PlayPreviewClip", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            method?.Invoke(null, new object[] { clip, 0, false });
        }
    }
}
