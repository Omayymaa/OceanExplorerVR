using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace OceanExplorer.Module4
{
    // Combat avec le poisson : il tire par moments, le joueur mouline quand il se calme.
    // Trop mouliner pendant qu'il tire = la tension monte ; trop longtemps dans le rouge = la ligne casse.
    public class M4_FishFight : MonoBehaviour
    {
        [Header("Liens")]
        public M4_FishingRod rod;
        public M4_Reel reel;
        public M4_RodBend bend;
        public M4_TensionGauge gauge;
        public ParticleSystem splash;               // éclaboussures à la surface
        public HapticImpulsePlayer rightHaptics;    // manette qui tient la canne
        public HapticImpulsePlayer leftHaptics;     // manette qui mouline

        [Header("Ligne")]
        public float metersPerTurn = 0.6f;         // ligne ramenée par tour de manivelle
        public float landDistance = 1.4f;           // le poisson est au bateau
        public float maxDistance = 11f;

        [Header("Tension (0 à 1)")]
        [Range(0f, 1f)] public float redZone = 0.8f;
        public float breakTimeEasy = 2.0f;          // secondes dans le rouge avant de casser (poisson faible)
        public float breakTimeStrong = 1.4f;        // ... (poisson très fort)

        [Header("Coque du bateau (le poisson ne passe pas dessous)")]
        public Vector2 hullHalfX = new Vector2(1.5f, 0f);
        public Vector2 hullZ = new Vector2(-2.7f, 3.8f);

        public bool Active { get; private set; }
        public bool Pulling { get; private set; }
        public float Tension { get; private set; }
        public bool InRed => Active && Tension >= redZone;

        M4_Hook hook;
        Transform fish;
        M4_LandedFish landed;
        float strength;
        float phaseTimer, redTimer, hapticTimer, blockedTimer;
        float startDistance, waterScale, landedScale;
        float swim;
        int lastClick;
        float clickTurns;
        bool wasBiting;

        public void Begin(M4_Hook h)
        {
            hook = h;
            fish = h.caughtFish.transform;
            landed = fish.GetComponent<M4_LandedFish>();
            M4_FishSpecies sp = fish.GetComponent<M4_FishSpecies>();
            strength = sp != null ? sp.strength : 0.5f;

            fish.SetParent(null, true);
            waterScale = fish.localScale.x;
            landedScale = landed != null && sp != null ? landed.ScaleForLength(sp.landedLength) : waterScale;

            Active = true;
            wasBiting = false;
            Tension = 0.3f;
            redTimer = blockedTimer = 0f;
            startDistance = Mathf.Max(FlatToTip().magnitude, 5f);
            StartPull();                            // ferré : il part d'un petit coup sec
            phaseTimer = 0.7f;
            if (gauge != null) gauge.Show(true);
        }

        void StartPull()
        {
            Pulling = true;
            phaseTimer = Random.Range(1.0f, 1.6f) + strength * 0.8f;
            Splash(1f);
        }

        void StartCalm()
        {
            Pulling = false;
            phaseTimer = Random.Range(2.2f, 3.8f) - strength * 0.6f;
        }

        // Vecteur horizontal du poisson vers le bout de la canne
        Vector3 FlatToTip()
        {
            Vector3 v = rod.rodTip.position - fish.position;
            v.y = 0f;
            return v;
        }

        void Update()
        {
            if (!Active) { BiteFeedback(); return; }
            if (hook == null || fish == null) { Stop(); return; }

            float dt = Time.deltaTime;
            float turns = reel != null ? reel.TurnsPerSecond : 0f;

            phaseTimer -= dt;
            if (phaseTimer <= 0f) { if (Pulling) StartCalm(); else StartPull(); }

            UpdateTension(turns, dt);
            if (redTimer > Mathf.Lerp(breakTimeEasy, breakTimeStrong, strength))
            {
                M4_Hook h = hook;
                Splash(1f);
                Stop();
                rod.LineBroke(h);
                return;
            }

            float distance = MoveFish(turns, dt);
            Feedback(turns, dt);

            if (distance < landDistance || (blockedTimer > 0.35f && distance < 4f))
            {
                M4_Hook h = hook;
                Splash(1.2f);
                Stop();
                rod.FishLanded(h);
            }
        }

        // Ça mord (pas encore ferré) : petites secousses dans la canne et la manette
        void BiteFeedback()
        {
            bool biting = rod != null && rod.Biting;
            if (biting)
            {
                if (bend != null) bend.SetLoad(Vector3.down, 0.14f + 0.12f * Mathf.Sin(Time.time * 18f));
                hapticTimer -= Time.deltaTime;
                if (hapticTimer <= 0f)
                {
                    hapticTimer = 0.25f;
                    if (rightHaptics != null) rightHaptics.SendHapticImpulse(0.6f, 0.15f);
                }
            }
            else if (wasBiting && bend != null) bend.Release();
            wasBiting = biting;
        }

        void UpdateTension(float turns, float dt)
        {
            if (Pulling && turns > 0.15f)
            {
                // Mouliner pendant qu'il tire : la jauge monte vite
                float speed = Mathf.Clamp(turns / 1.3f, 0.5f, 2f);
                Tension += (0.30f + 0.45f * strength) * speed * dt;
            }
            else
            {
                float target = Pulling ? 0.38f + 0.22f * strength               // il tire, on laisse filer
                                       : 0.20f + 0.13f * Mathf.Min(turns, 4f);  // il est calme
                Tension = Mathf.MoveTowards(Tension, target, 0.35f * dt);
            }
            Tension = Mathf.Clamp01(Tension);

            if (Tension >= redZone) redTimer += dt;
            else redTimer = Mathf.Max(0f, redTimer - dt * 0.25f);   // la ligne reste fatiguée un moment
        }

        float MoveFish(float turns, float dt)
        {
            Vector3 toTip = FlatToTip();
            float d = toTip.magnitude;
            Vector3 dir = d > 0.01f ? toTip / d : -rod.rodTip.forward;
            Vector3 sideDir = Vector3.Cross(Vector3.up, dir);

            float gain = turns * metersPerTurn * (1f - 0.25f * strength) * (Pulling ? 0.25f : 1f);
            float run = Pulling ? 0.2f + 0.2f * strength : 0.04f;
            if (d > maxDistance) run = 0f;

            float zig = Mathf.Sin(Time.time * 0.9f) + 0.5f * Mathf.Sin(Time.time * 2.3f);
            float lateral = zig * (Pulling ? 0.5f + 0.6f * strength : 0.25f) * Mathf.Clamp01((d - 1f) / 3f);

            Vector3 p = fish.position + (dir * (gain - run) + sideDir * lateral) * dt;

            float depth = Mathf.Lerp(-0.30f, -1.1f, Mathf.InverseLerp(1.5f, 8f, d)) - (Pulling ? 0.15f : 0f);
            p.y = Mathf.Lerp(fish.position.y, rod.waterLevel + depth, 1f - Mathf.Exp(-3f * dt));

            bool blocked = KeepOutOfHull(ref p);
            blockedTimer = blocked && turns > 0.15f && !Pulling ? blockedTimer + dt : 0f;
            fish.position = p;

            // Taille : sous l'eau les poissons sont grossis ; il reprend sa vraie taille en approchant
            float k = Mathf.InverseLerp(landDistance, startDistance, d);
            fish.localScale = Vector3.one * Mathf.Lerp(landedScale * 1.15f, waterScale, k);

            // Orientation : il fuit quand il tire, sinon il est ramené par la bouche
            swim += dt * (Pulling ? 16f : 8f);
            Vector3 look = Pulling ? -dir + sideDir * zig * 0.5f : dir;
            Quaternion q = Quaternion.LookRotation(look) * Quaternion.Euler(0f, Mathf.Sin(swim) * (Pulling ? 22f : 12f), 0f);
            fish.rotation = Quaternion.Slerp(fish.rotation, q, 1f - Mathf.Exp(-7f * dt));

            float half = landed != null ? landed.ModelLength * fish.localScale.x * 0.5f : 0.3f;
            hook.transform.position = fish.position + fish.forward * half;
            return d;
        }

        // Le poisson contourne la coque au lieu de passer sous le bateau
        bool KeepOutOfHull(ref Vector3 p)
        {
            Vector3 l = transform.InverseTransformPoint(p);
            if (Mathf.Abs(l.x) >= hullHalfX.x || l.z <= hullZ.x || l.z >= hullZ.y) return false;

            float outX = hullHalfX.x - Mathf.Abs(l.x);
            float outFront = hullZ.y - l.z, outBack = l.z - hullZ.x;
            float y = p.y;
            if (outX <= outFront && outX <= outBack) l.x = Mathf.Sign(l.x) * hullHalfX.x;
            else if (outFront <= outBack) l.z = hullZ.y;
            else l.z = hullZ.x;
            p = transform.TransformPoint(l);
            p.y = y;
            return true;
        }

        void Feedback(float turns, float dt)
        {
            Vector3 pull = hook.transform.position - rod.rodTip.position;
            float shake = Pulling ? Mathf.Sin(Time.time * 31f) * 0.05f : 0f;
            if (bend != null)
                bend.SetLoad(pull, Mathf.Clamp01(0.12f + Tension * 0.75f + (Pulling ? 0.12f + 0.15f * strength : 0f) + shake));
            if (gauge != null) gauge.Set(Tension, Pulling);

            // Vibrations de la canne : légères au calme, fortes quand il tire
            hapticTimer -= dt;
            if (hapticTimer <= 0f)
            {
                hapticTimer = 0.1f;
                float amp = Pulling ? 0.45f + 0.45f * strength : 0.05f + 0.15f * Tension;
                if (InRed) amp = 1f;
                if (rightHaptics != null) rightHaptics.SendHapticImpulse(Mathf.Clamp01(amp), 0.12f);
            }

            // Petit « clic » du moulinet dans la main gauche, tous les quarts de tour
            clickTurns += turns * dt;
            int click = Mathf.FloorToInt(clickTurns * 4f);
            if (click != lastClick)
            {
                lastClick = click;
                if (leftHaptics != null) leftHaptics.SendHapticImpulse(0.2f, 0.03f);
            }

            M4_SoundManager.ReelSpeed(turns);
        }

        void Splash(float size)
        {
            if (fish == null) return;
            M4_SoundManager.Play(M4_Sound.Splash);
            if (splash == null) return;
            splash.transform.position = new Vector3(fish.position.x, rod.waterLevel + 0.03f, fish.position.z);
            splash.transform.localScale = Vector3.one * size;
            splash.Play();
        }

        void Stop()
        {
            Active = false;
            Pulling = false;
            Tension = 0f;
            hook = null;
            fish = null;
            if (bend != null) bend.Release();
            if (gauge != null) gauge.Show(false);
            M4_SoundManager.StopReel();
        }
    }
}
