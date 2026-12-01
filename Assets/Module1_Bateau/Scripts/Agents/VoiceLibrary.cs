using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    public enum Speaker { Supervisor, Driver }

    [Serializable]
    public class VoiceLine
    {
        public string id;
        public Speaker speaker;
        [TextArea(2, 4)] public string text;
        public AudioClip clip;
    }

    /// <summary>
    /// All the dialogue of the two agents. Texts come from Voice/voice_lines.json; clips are generated
    /// with ElevenLabs (Ocean Explorer > Voix ElevenLabs) or with the offline Windows voices.
    /// </summary>
    [CreateAssetMenu(menuName = "Ocean Explorer/Voice Library", fileName = "VoiceLibrary")]
    public class VoiceLibrary : ScriptableObject
    {
        public string supervisorName = "CAPITAINE";
        public string driverName = "PILOTE";
        public string supervisorVoiceId = "JBFqnCBsd6RMkjVDRZzb";
        public string driverVoiceId = "XB0fDUnXU5powFXDhCwa";
        public List<VoiceLine> lines = new List<VoiceLine>();

        Dictionary<string, VoiceLine> lookup;

        public VoiceLine Get(string id)
        {
            if (lookup == null || lookup.Count != lines.Count)
            {
                lookup = new Dictionary<string, VoiceLine>();
                foreach (var l in lines)
                    if (l != null && !string.IsNullOrEmpty(l.id)) lookup[l.id] = l;
            }
            return id != null && lookup.TryGetValue(id, out var line) ? line : null;
        }

        public string SpeakerName(Speaker s) => s == Speaker.Supervisor ? supervisorName : driverName;

        void OnValidate() => lookup = null;
    }
}
