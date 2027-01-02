using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OceanExplorer
{
    /// <summary>
    /// Optimisation VR du module 1. Les reglages URP sont partages par tout le groupe : ils sont donc changes
    /// seulement quand la scene du bateau est chargee, puis rendus comme avant pour les autres modules.
    /// </summary>
    static class OptimisationVR
    {
        const string SceneModule = "NavigationSimulator_Manuel";
        const int AnisotropieMax = 2;

        static UniversalRenderPipelineAsset urp;
        static bool hdr, opaque;
        static int msaa, cascades;
        static float ombres;
        static readonly List<ScriptableRendererFeature> coupes = new List<ScriptableRendererFeature>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Demarrer()
        {
            SceneManager.sceneLoaded -= Chargee;
            SceneManager.sceneLoaded += Chargee;
            Application.quitting -= Rendre;
            Application.quitting += Rendre;
        }

        // La premiere scene est deja chargee quand on lance le jeu depuis l'editeur
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void PremiereScene() => Chargee(SceneManager.GetActiveScene(), LoadSceneMode.Additive);

        static void Chargee(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Rendre();
            if (scene.name == SceneModule) Appliquer();
        }

        static void Appliquer()
        {
            if (urp != null) return;
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            hdr = urp.supportsHDR; opaque = urp.supportsCameraOpaqueTexture;
            msaa = urp.msaaSampleCount; cascades = urp.shadowCascadeCount; ombres = urp.shadowDistance;

            urp.supportsHDR = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.msaaSampleCount = 2;
            urp.shadowCascadeCount = 2;
            urp.shadowDistance = 40f;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.shadows == LightShadows.Soft) l.shadows = LightShadows.Hard;
            foreach (var donnees in urp.rendererDataList)
            {
                if (donnees == null) continue;
                foreach (var effet in donnees.rendererFeatures)     // occlusion ambiante : trop chere en VR
                    if (effet != null && effet.isActive) { effet.SetActive(false); coupes.Add(effet); }
            }
            Texture.SetGlobalAnisotropicFilteringLimits(1, AnisotropieMax);
        }

        static void Rendre()
        {
            if (urp == null) return;
            urp.supportsHDR = hdr;
            urp.supportsCameraOpaqueTexture = opaque;
            urp.msaaSampleCount = msaa;
            urp.shadowCascadeCount = cascades;
            urp.shadowDistance = ombres;
            foreach (var effet in coupes) if (effet != null) effet.SetActive(true);
            coupes.Clear();
            Texture.SetGlobalAnisotropicFilteringLimits(-1, -1);
            urp = null;
        }
    }
}
