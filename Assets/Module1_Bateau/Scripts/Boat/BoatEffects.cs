using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Bow spray, side foam, stern wake and prop wash driven by the boat speed.
    /// Foam particles are pinned to the moving wave surface every frame.</summary>
    public class BoatEffects : MonoBehaviour
    {
        public BoatController boat;
        public ParticleSystem bowSpray;
        public ParticleSystem sternWake;
        public ParticleSystem[] sideFoams;
        public ParticleSystem propWash;
        public float surfaceOffset = 0.06f;

        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[2048];
        float pinElapsed;

        // gérer les effets selon le comportement du bateau
        void LateUpdate()
        {
            //Récupérer les informations du bateau
            if (boat == null) return;
            float kn = Mathf.Abs(boat.ForwardKnots);
            bool inWater = boat.PropellerInWater;
            //Gérer les éclaboussures à l'avant
            SetRate(bowSpray, kn > 6f ? (kn - 6f) * 9f : 0f);
            //Gérer la mousse sur les côtés
            if (sideFoams != null)
                foreach (var s in sideFoams) SetRate(s, kn > 1.5f ? kn * 3.5f : 0f);
            //Gérer le sillage arrière
            SetRate(sternWake, kn > 1f ? 6f + kn * 3f : 0f);
            SetRate(propWash, boat.EngineOn && inWater && Mathf.Abs(boat.Throttle) > 0.05f ? 15f + boat.RpmNormalized * 70f : 0f);

            // Foam is re-pinned every 3rd frame; in between it follows the surface with a vertical velocity
            pinElapsed += Time.deltaTime;
            if (Time.frameCount % PinInterval != 0) return;
            PinToSurface(sternWake, ref buffer, surfaceOffset, pinElapsed);
            if (sideFoams != null)
                foreach (var s in sideFoams) PinToSurface(s, ref buffer, surfaceOffset, pinElapsed);
            PinToSurface(propWash, ref buffer, surfaceOffset, pinElapsed);
            pinElapsed = 0f;
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }

        public const int PinInterval = 3;

        /// <summary>
        /// Puts world-space foam particles on the wave surface. Called every <see cref="PinInterval"/> frames:
        /// the vertical velocity set here makes the particles follow the surface until the next call.
        /// </summary>
        public static void PinToSurface(ParticleSystem ps, ref ParticleSystem.Particle[] buffer, float offset, float elapsed)
        {
            var ocean = OceanSystem.Instance;
            if (ps == null || ocean == null) return;
            int count = ps.particleCount;
            if (count == 0) return;
            if (buffer.Length < count) buffer = new ParticleSystem.Particle[count * 2];
            count = ps.GetParticles(buffer, count);
            bool track = elapsed > 1e-4f;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = buffer[i].position;
                Vector3 v = buffer[i].velocity;
                float y = ocean.GetWaterHeightFast(p) + offset;
                float age = buffer[i].startLifetime - buffer[i].remainingLifetime;
                // Surface speed from the previous pinned height (new particles: no history yet)
                v.y = track && age > elapsed ? Mathf.Clamp((y - (p.y - v.y * elapsed)) / elapsed, -3f, 3f) : 0f;
                p.y = y;
                buffer[i].position = p;
                buffer[i].velocity = v;
            }
            ps.SetParticles(buffer, count);
        }
    }
}
