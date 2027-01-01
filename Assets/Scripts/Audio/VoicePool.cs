using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Takes one of several recordings, never the same one twice in a row.</summary>
    public struct ClipPicker
    {
        private int _last;

        public AudioClip Next(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            int index = Random.Range(0, clips.Length);
            if (index == _last - 1) index = (index + 1) % clips.Length;
            _last = index + 1; // 0 stands for "none yet"
            return clips[index];
        }
    }

    /// <summary>
    /// A fixed set of sources for single sounds. When all are busy, the one that matters least gives way,
    /// and only to something louder. Every voice is its own object: moving a source on the jet would move the jet.
    /// </summary>
    public sealed class VoicePool
    {
        private readonly AudioSource[] _sources;
        private readonly double[] _starts, _ends;
        private readonly float _spatialBlend;

        /// <param name="priority">0 is never dropped by Unity, 255 first.</param>
        public VoicePool(Transform parent, string name, int count, int priority, float spatialBlend)
        {
            _sources = new AudioSource[count];
            _starts = new double[count];
            _ends = new double[count];
            _spatialBlend = spatialBlend;
            for (int i = 0; i < count; i++)
            {
                _sources[i] = SoundMix.CreateLoop(parent, name + "_" + i.ToString("00"), null, spatialBlend);
                _sources[i].loop = false;
                _sources[i].priority = priority;
            }
        }

        public void Play(AudioClip clip, Vector3 position, float loudness, float pitch, float delay = 0f, float pan = 0f)
        {
            if (clip == null || loudness < 0.008f) return;
            double now = AudioSettings.dspTime;
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < _sources.Length; i++)
            {
                float weight = MixRules.VoiceWeight(_sources[i].volume, _starts[i], _ends[i], now);
                if (weight >= least) continue;
                least = weight;
                best = i;
            }
            if (least > loudness) return;

            AudioSource source = _sources[best];
            source.Stop();
            _starts[best] = now + delay;
            _ends[best] = now + delay + clip.length / Mathf.Max(0.1f, pitch);
            source.transform.position = position;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = Mathf.Clamp01(loudness);
            source.panStereo = pan;
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
        }
    }
}
