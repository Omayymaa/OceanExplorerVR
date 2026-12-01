using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Engine, water, horn, alarms and impact sounds of the player boat.</summary>
    public class BoatAudio : MonoBehaviour
    {
        public static BoatAudio Instance { get; private set; }

        public BoatController boat;
        public Transform engineRoom;
        public Transform bow;
        public Transform hornPoint;
        public Transform cabin;

        [Range(0f, 1f)] public float masterVolume = 1f;
        public float shallowAlarmDepth = 3.5f;
        [Tooltip("Engine, water and sea volume while the captain or the pilot is speaking (1 = no reduction)")]
        [Range(0f, 1f)] public float duckVolume = 0.35f;

        AudioSource engine, engineHigh, water, horn, ambient, oneShot, starter, alarm;
        AudioLowPassFilter engineLp, waterLp, hornLp;
        float alarmTimer;
        float duck = 1f;

        void Awake()
        {
            Instance = this;
            if (boat == null) boat = GetComponent<BoatController>();
        }

        void Start()
        {
            engine = MakeSource("Engine", engineRoom, ProceduralAudio.EngineLoop(), true, 0.85f, out engineLp);
            engineHigh = MakeSource("EngineHigh", engineRoom, ProceduralAudio.EngineHigh(), true, 0.85f, out _);
            water = MakeSource("Water", bow, ProceduralAudio.WaterRush(), true, 0.9f, out waterLp);
            horn = MakeSource("Horn", hornPoint, ProceduralAudio.Horn(), true, 0.6f, out hornLp);
            starter = MakeSource("Starter", engineRoom, ProceduralAudio.Starter(), false, 0.8f, out _);
            oneShot = MakeSource("OneShot", transform, null, false, 0.7f, out _);
            alarm = MakeSource("Alarm", cabin, null, false, 0.3f, out _);
            ambient = gameObject.AddComponent<AudioSource>();
            ambient.clip = ProceduralAudio.AmbientSea();
            ambient.loop = true;
            ambient.spatialBlend = 0f;
            ambient.volume = 0.35f * masterVolume;
            ambient.Play();
            engine.volume = 0f;
            engineHigh.volume = 0f;
            water.volume = 0f;
            horn.volume = 0f;
            engine.Play();
            engineHigh.Play();
            water.Play();
            horn.Play();

            if (boat != null)
            {
                boat.Refused += _ => PlayUi(ProceduralAudio.Beep(520f, 0.25f), 0.6f);
            }

            var voice = VoiceSystem.Instance;
            if (voice != null)
            {
                ConfigureVoice(voice.supervisorSource);
                ConfigureVoice(voice.driverSource);
            }
        }

        /// <summary>Orders must stay audible from every camera: mostly 2D voice, long range, top priority.</summary>
        static void ConfigureVoice(AudioSource src)
        {
            if (src == null) return;
            src.spatialBlend = 0.3f;
            src.minDistance = 6f;
            src.maxDistance = 120f;
            src.priority = 0;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource MakeSource(string name, Transform parent, AudioClip clip, bool loop, float spatial, out AudioLowPassFilter lp)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.spatialBlend = spatial;
            src.minDistance = 3f;
            src.maxDistance = 400f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0.2f;
            src.playOnAwake = false;
            lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            return src;
        }

        void Update()
        {
            if (boat == null) return;
            bool inside = CameraRig.Instance != null && CameraRig.Instance.IsInside;
            float dt = Time.deltaTime;
            float rpmN = boat.RpmNormalized;
            bool running = boat.Rpm > 200f;

            // Ducking: lower the boat noise while someone speaks (fast down, slow back up)
            bool speaking = VoiceSystem.Instance != null && VoiceSystem.Instance.Current != null;
            float duckTarget = speaking ? duckVolume : 1f;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * (duckTarget < duck ? 4f : 1.2f));
            float noise = masterVolume * duck;

            // Engine: pitch follows rpm, volume follows load
            float rpmRatio = boat.Rpm / Mathf.Max(1f, boat.idleRpm);
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Clamp(0.55f + rpmRatio * 0.45f, 0.3f, 3f), dt * 6f);
            float engVol = running ? Mathf.Lerp(0.35f, 0.85f, rpmN) * (0.8f + boat.Load * 0.3f) : 0f;
            engine.volume = Mathf.MoveTowards(engine.volume, engVol * noise, dt * 3f);
            engineHigh.pitch = Mathf.Lerp(0.7f, 1.8f, rpmN);
            engineHigh.volume = Mathf.MoveTowards(engineHigh.volume, running ? rpmN * 0.35f * noise : 0f, dt * 3f);

            // Water rushing along the hull
            float sp = boat.SpeedKnots;
            water.volume = Mathf.MoveTowards(water.volume, (Mathf.Clamp01(sp / 25f) * 0.9f + 0.05f) * noise, dt * 2f);
            water.pitch = Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(sp / 30f));

            // Horn
            horn.volume = Mathf.MoveTowards(horn.volume, boat.HornOn ? 0.9f * masterVolume : 0f, dt * 12f);

            // Starter motor
            if (boat.EngineStarting && !starter.isPlaying) starter.Play();
            if (!boat.EngineStarting && starter.isPlaying && boat.EngineOn) starter.volume = Mathf.MoveTowards(starter.volume, 0f, dt * 4f);
            else if (boat.EngineStarting) starter.volume = 0.8f * masterVolume;

            // Muffle exterior sounds inside the wheelhouse
            float cut = inside ? 1400f : 22000f;
            engineLp.cutoffFrequency = Mathf.Lerp(engineLp.cutoffFrequency, cut, dt * 8f);
            waterLp.cutoffFrequency = Mathf.Lerp(waterLp.cutoffFrequency, inside ? 2600f : 22000f, dt * 8f);
            hornLp.cutoffFrequency = Mathf.Lerp(hornLp.cutoffFrequency, inside ? 5000f : 22000f, dt * 8f);
            ambient.volume = (inside ? 0.18f : 0.4f) * noise;

            // Depth sounder alarm
            if (boat.DepthUnderBoat < shallowAlarmDepth && boat.SpeedKnots > 0.5f)
            {
                alarmTimer -= dt;
                if (alarmTimer <= 0f)
                {
                    alarmTimer = Mathf.Lerp(0.25f, 0.8f, boat.DepthUnderBoat / shallowAlarmDepth);
                    alarm.PlayOneShot(ProceduralAudio.Beep(1800f, 0.1f), masterVolume);
                }
            }
        }

        public void PlayImpact(Vector3 point, float speed)
        {
            if (oneShot == null) return;
            oneShot.transform.position = point;
            oneShot.pitch = Random.Range(0.85f, 1.1f);
            oneShot.PlayOneShot(ProceduralAudio.Impact(), Mathf.Clamp01(0.3f + speed / 8f) * masterVolume);
        }

        public void PlayScrape(Vector3 point, float speed)
        {
            if (oneShot == null) return;
            oneShot.transform.position = point;
            oneShot.PlayOneShot(ProceduralAudio.Scrape(), Mathf.Clamp01(speed) * 0.6f * masterVolume);
        }

        public void PlayUi(AudioClip clip, float volume = 0.6f)
        {
            if (alarm == null || clip == null) return;
            alarm.PlayOneShot(clip, volume * masterVolume);
        }

        public void PlayClick(Vector3 at)
        {
            if (alarm == null) return;
            alarm.transform.position = at;
            alarm.PlayOneShot(ProceduralAudio.Click(), 0.7f * masterVolume);
        }
    }
}
