using System.Collections;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Futuristic music + SFX with zero audio assets: every clip is synthesised
    /// at runtime (sine/triangle oscillators with envelopes), so the project
    /// runs before any .wav files are imported. Drop real clips into the
    /// inspector fields later to override. 3D spatial SFX via PlayAt().
    /// Background music loops in the main menu AND during gameplay (this
    /// object is DontDestroyOnLoad); Settings provides Music On/Off + volume
    /// slider and SFX On/Off + volume slider, persisted via SaveSystem.
    /// Click tunes (every UI button + gameplay tile/object click) have
    /// their own Settings TUNES On/Off toggle, separate from music/SFX.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [Header("Optional real clips (leave empty to use synth)")]
        public AudioClip MusicClip;
        public AudioClip ClickClip;
        public AudioClip SuccessClip;
        public AudioClip FailClip;

        private AudioSource _music;
        private AudioSource _sfx;
        private AudioSource _tunes; // separate channel: TUNES toggle is independent of SFX
        private AudioClip _click, _success, _fail, _laserHum, _pickup, _drop, _hint;
        private AudioClip _buttonTune, _gameplayTune;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.ignoreListenerPause = true; // music continues in pause menu
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.spatialBlend = 0f;
            _tunes = gameObject.AddComponent<AudioSource>();
            _tunes.spatialBlend = 0f;

            _click = Tone(880f, 0.07f, 0.35f);
            _pickup = Sweep(420f, 840f, 0.12f, 0.35f);
            _drop = Sweep(520f, 240f, 0.14f, 0.4f);
            _hint = Sweep(660f, 1320f, 0.25f, 0.3f);
            _fail = Sweep(300f, 110f, 0.45f, 0.45f);
            _success = Arpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.13f, 0.4f);
            _laserHum = Tone(120f, 1f, 0.12f, loopable: true);
            // Short pleasant two-note tunes: brighter for buttons, softer in game.
            _buttonTune = Arpeggio(new[] { 659.25f, 987.77f }, 0.07f, 0.32f);
            _gameplayTune = Arpeggio(new[] { 523.25f, 783.99f }, 0.08f, 0.30f);
        }

        private void Start()
        {
            // Background music from the main menu onwards; it keeps looping
            // through gameplay because this object is DontDestroyOnLoad.
            _music.clip = MusicClip != null ? MusicClip : AmbientLoop();
            ApplyVolumes();
        }

        /// <summary>True when background music is enabled in Settings.</summary>
        public bool MusicEnabled =>
            SaveSystem.Instance == null || SaveSystem.Instance.Data.MusicEnabled;

        /// <summary>True when sound effects are enabled in Settings.</summary>
        public bool SfxEnabled =>
            SaveSystem.Instance == null || SaveSystem.Instance.Data.SfxEnabled;

        /// <summary>True when the female voice assistant is enabled in Settings.</summary>
        public bool VoiceEnabled =>
            SaveSystem.Instance == null || SaveSystem.Instance.Data.VoiceEnabled;

        /// <summary>True when button/gameplay click tunes are enabled in Settings.</summary>
        public bool TunesEnabled =>
            SaveSystem.Instance == null || SaveSystem.Instance.Data.TunesEnabled;

        /// <summary>
        /// Applies the saved Settings (Music/SFX on-off + volumes) immediately:
        /// music off stops playback, music on (re)starts the loop, SFX off
        /// mutes the effects source. Safe to call before Start().
        /// </summary>
        public void ApplyVolumes()
        {
            if (_music == null || _sfx == null || _tunes == null) return;
            SaveData d = SaveSystem.Instance != null ? SaveSystem.Instance.Data : null;
            float musicVolume = d != null ? Mathf.Clamp01(d.MusicVolume) : 0.6f;
            float sfxVolume = d != null ? Mathf.Clamp01(d.SfxVolume) : 0.8f;

            _music.volume = musicVolume * 0.5f; // synth pad is loud; keep headroom
            _music.mute = !MusicEnabled;
            if (MusicEnabled)
            {
                if (_music.clip == null)
                    _music.clip = MusicClip != null ? MusicClip : AmbientLoop();
                if (!_music.isPlaying) _music.Play();
            }
            else if (_music.isPlaying)
            {
                _music.Stop(); // Settings Music OFF really stops the music
            }

            _sfx.volume = sfxVolume;
            _sfx.mute = !SfxEnabled;
            _tunes.volume = sfxVolume; // tunes follow the SFX volume slider
            _tunes.mute = !TunesEnabled;
        }

        /// <summary>Call on menu/gameplay entry so music never silently dies.</summary>
        public void EnsureMusicPlaying()
        {
            if (MusicEnabled) ApplyVolumes();
        }

        // ---- Settings setters (persist + apply immediately) -------------
        public void SetMusicEnabled(bool enabled)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.MusicEnabled = enabled;
            SaveSystem.Instance.Save();
            ApplyVolumes();
        }

        public void SetMusicVolume(float volume01)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.MusicVolume = Mathf.Clamp01(volume01);
            SaveSystem.Instance.Save();
            ApplyVolumes();
        }

        public void SetSfxEnabled(bool enabled)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.SfxEnabled = enabled;
            SaveSystem.Instance.Save();
            ApplyVolumes();
        }

        public void SetSfxVolume(float volume01)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.SfxVolume = Mathf.Clamp01(volume01);
            SaveSystem.Instance.Save();
            ApplyVolumes();
        }

        public void SetTunesEnabled(bool enabled)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.TunesEnabled = enabled;
            SaveSystem.Instance.Save();
            ApplyVolumes();
        }

        public void SetVoiceEnabled(bool enabled)
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.VoiceEnabled = enabled;
            SaveSystem.Instance.Save();
            if (!enabled) VoiceAssistant.Instance?.StopSpeaking();
        }

        /// <summary>Fallback tone when no TTS engine is available (voice line
        /// is still shown on screen by UIManager).</summary>
        public void PlayVoiceTone(VoiceKind kind)
        {
            switch (kind)
            {
                case VoiceKind.Win: Play(_success); break;
                case VoiceKind.Wrong: Play(_fail); break;
                default: Play(_hint); break;
            }
        }

        /// <summary>Tune on every UI button click (wired centrally in
        /// UIManager.MakeButton, so all buttons are covered).</summary>
        public void PlayClick() => PlayTune(ClickClip != null ? ClickClip : _buttonTune);

        /// <summary>Tune on gameplay clicks: tiles, objects, circuit nodes.</summary>
        public void PlayGameplayClick() => PlayTune(_gameplayTune);

        // Pickup/drop are object-interaction tunes, so TUNES OFF silences them too.
        public void PlayPickup() => PlayTune(_pickup);
        public void PlayDrop() => PlayTune(_drop);
        public void PlayHint() => Play(_hint);
        public void PlaySuccess() => Play(SuccessClip != null ? SuccessClip : _success);
        public void PlayFail() => Play(FailClip != null ? FailClip : _fail);

        private void PlayTune(AudioClip clip)
        {
            if (!TunesEnabled) return; // Settings TUNES OFF (music/SFX unaffected)
            if (clip != null && _tunes != null) _tunes.PlayOneShot(clip);
        }

        private void Play(AudioClip clip)
        {
            if (!SfxEnabled) return; // Settings SFX OFF
            if (clip != null) _sfx.PlayOneShot(clip);
        }

        /// <summary>3D spatial one-shot at a world position (laser hits, plates...).</summary>
        public void PlayAt(Vector3 position, bool success)
        {
            if (!SfxEnabled) return; // Settings SFX OFF
            var go = new GameObject("Sfx3D");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 1f;               // full 3D
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2f;
            src.maxDistance = 30f;
            src.volume = SaveSystem.Instance != null ? SaveSystem.Instance.Data.SfxVolume : 0.8f;
            src.clip = success ? _success : _click;
            src.Play();
            Destroy(go, src.clip.length + 0.1f);
        }

        // ---- tiny synth -------------------------------------------------
        private static AudioClip Tone(float freq, float seconds, float volume, bool loopable = false)
        {
            int rate = 44100;
            int samples = Mathf.CeilToInt(rate * seconds);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float env = loopable ? 1f : Mathf.Exp(-3f * t / seconds);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * volume * env;
            }
            var clip = AudioClip.Create("tone" + freq, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Sweep(float from, float to, float seconds, float volume)
        {
            int rate = 44100;
            int samples = Mathf.CeilToInt(rate * seconds);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float k = (float)i / samples;
                float freq = Mathf.Lerp(from, to, k);
                phase += 2f * Mathf.PI * freq / rate;
                data[i] = Mathf.Sin(phase) * volume * (1f - k * 0.6f);
            }
            var clip = AudioClip.Create("sweep", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Arpeggio(float[] freqs, float noteSeconds, float volume)
        {
            int rate = 44100;
            int per = Mathf.CeilToInt(rate * noteSeconds);
            var data = new float[per * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float t = (float)i / rate;
                    data[n * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * volume * Mathf.Exp(-2f * t / noteSeconds);
                }
            var clip = AudioClip.Create("arp", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Slow pulsing synth-pad loop (A minor add9-ish) as background music.</summary>
        private static AudioClip AmbientLoop()
        {
            int rate = 44100;
            float seconds = 8f;
            int samples = Mathf.CeilToInt(rate * seconds);
            var data = new float[samples];
            float[] chord = { 110f, 164.81f, 261.63f, 493.88f }; // A2 E3 C4 B4
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / seconds);
                float v = 0f;
                foreach (float f in chord) v += Mathf.Sin(2f * Mathf.PI * f * t);
                data[i] = v / chord.Length * 0.22f * swell;
            }
            var clip = AudioClip.Create("ambient", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
