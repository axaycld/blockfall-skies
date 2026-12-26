using UnityEditor;
using UnityEngine;

namespace BlockfallSkies.Editor
{
    /// <summary>Import settings for the radio lines made by Tools/build_voices.py: small in memory and ready the moment a line opens.</summary>
    public class VoiceImportSettings : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Voices/")) return;
            var a = (AudioImporter)assetImporter; a.forceToMono = false; a.loadInBackground = false;
            var s = a.defaultSampleSettings; s.loadType = AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .7f; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; s.preloadAudioData = true; a.defaultSampleSettings = s;
        }

        public override uint GetVersion() => 1;
    }
}
