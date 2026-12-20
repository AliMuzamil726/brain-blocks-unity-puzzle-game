using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace NeonMindLab
{
    public enum VoiceKind { Wrong, Win, Tip, Info }

    /// <summary>
    /// Female voice assistant: "Oops, try again" on a wrong move,
    /// "Hurray, you did it!" on a win, and spoken mode-aware tips/hints
    /// ("Rotate the mirror", "Move it to this side", ...).
    ///
    /// Speech engine, in order (all via reflection, so the project still
    /// compiles on any platform/profile):
    ///  1. System.Speech (System.Speech.Synthesis.SpeechSynthesizer) when the
    ///     assembly is present in the Windows build - a female installed
    ///     voice is selected when one exists.
    ///  2. Windows SAPI COM voice (SAPI.SpVoice) - built into Windows, also
    ///     prefers a female voice (e.g. Microsoft Zira) when installed.
    ///  3. Safe fallback: a short synthesised tone (SoundManager) plus the
    ///     spoken line shown on screen via <see cref="LineSpoken"/>.
    /// Settings toggle: Voice ON/OFF (persisted in SaveData.VoiceEnabled).
    /// </summary>
    public class VoiceAssistant : MonoBehaviour
    {
        public static VoiceAssistant Instance { get; private set; }

        /// <summary>Raised with every spoken line so UI can show it as text.</summary>
        public event Action<string> LineSpoken;

        private object _synth;          // System.Speech SpeechSynthesizer (reflection)
        private object _sapi;           // SAPI.SpVoice COM object (reflection)
        private bool _engineTried;
        private bool _engineReady;
        private float _lastWrongTime = -10f;
        private string _lastLine = "";
        private float _lastLineTime = -10f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public bool VoiceEnabled =>
            SaveSystem.Instance == null || SaveSystem.Instance.Data.VoiceEnabled;

        /// <summary>True once a real TTS engine (System.Speech/SAPI) was found.</summary>
        public bool TtsAvailable { get { EnsureEngine(); return _engineReady; } }

        // ---- public lines -------------------------------------------------
        public void SpeakWrong()
        {
            if (Time.time - _lastWrongTime < 1.6f) return; // no spam on rapid clicks
            _lastWrongTime = Time.time;
            Speak("Oops, try again.", VoiceKind.Wrong);
        }

        public void SpeakWin() => Speak("Hurray, you did it!", VoiceKind.Win);

        public void SpeakTimeUp() => Speak("Time is up. Try again.", VoiceKind.Wrong);

        public void SpeakTip(string tip)
        {
            if (!string.IsNullOrEmpty(tip)) Speak(tip, VoiceKind.Tip);
        }

        public void Speak(string text, VoiceKind kind = VoiceKind.Info)
        {
            if (string.IsNullOrEmpty(text) || !VoiceEnabled) return;
            if (text == _lastLine && Time.time - _lastLineTime < 2f) return;
            _lastLine = text;
            _lastLineTime = Time.time;
            LineSpoken?.Invoke(text); // on-screen text always (fallback + accessibility)
            if (!TrySpeakTts(text))
                SoundManager.Instance?.PlayVoiceTone(kind); // synthesised tone fallback
        }

        public void StopSpeaking()
        {
            try { _synth?.GetType().GetMethod("SpeakAsyncCancelAll")?.Invoke(_synth, null); }
            catch { /* engine gone - nothing to stop */ }
            try
            {
                // SAPI: Speak("", SVSFPurgeBeforeSpeak = 2) clears the queue.
                _sapi?.GetType().InvokeMember("Speak", BindingFlags.InvokeMethod,
                    null, _sapi, new object[] { "", 2 });
            }
            catch { /* ignore */ }
        }

        // ---- TTS engines (reflection, Windows) ----------------------------
        private bool TrySpeakTts(string text)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            EnsureEngine();
            if (!_engineReady) return false;
            try
            {
                StopSpeaking();
                if (_synth != null)
                {
                    _synth.GetType().GetMethod("SpeakAsync", new[] { typeof(string) })
                        ?.Invoke(_synth, new object[] { text });
                    return true;
                }
                if (_sapi != null)
                {
                    // SVSFlagsAsync = 1: speak without blocking the game thread.
                    _sapi.GetType().InvokeMember("Speak", BindingFlags.InvokeMethod,
                        null, _sapi, new object[] { text, 1 });
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VoiceAssistant] TTS failed, using tone fallback: " + e.Message);
                _engineReady = false;
            }
#endif
            return false;
        }

        private void EnsureEngine()
        {
            if (_engineTried) return;
            _engineTried = true;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // 1) System.Speech, if the assembly ships with the build.
            try
            {
                Type t = Type.GetType(
                    "System.Speech.Synthesis.SpeechSynthesizer, System.Speech");
                if (t != null)
                {
                    _synth = Activator.CreateInstance(t);
                    SelectFemaleVoice(t);
                    t.GetProperty("Rate")?.SetValue(_synth, 0, null);
                    t.GetProperty("Volume")?.SetValue(_synth, 100, null);
                    _engineReady = true;
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VoiceAssistant] System.Speech unavailable: " + e.Message);
                _synth = null;
            }
            // 2) Windows SAPI COM voice (built into Windows).
            try
            {
                Type sapiType = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (sapiType != null)
                {
                    _sapi = Activator.CreateInstance(sapiType);
                    SelectFemaleSapiVoice(sapiType);
                    _engineReady = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VoiceAssistant] SAPI unavailable: " + e.Message);
                _sapi = null;
            }
#endif
        }

        private void SelectFemaleVoice(Type synthType)
        {
            try
            {
                var getVoices = synthType.GetMethod("GetInstalledVoices", Type.EmptyTypes);
                var voices = getVoices?.Invoke(_synth, null) as IEnumerable;
                if (voices == null) return;
                foreach (object v in voices)
                {
                    object info = v.GetType().GetProperty("VoiceInfo")?.GetValue(v, null);
                    object gender = info?.GetType().GetProperty("Gender")?.GetValue(info, null);
                    object name = info?.GetType().GetProperty("Name")?.GetValue(info, null);
                    if (gender != null && gender.ToString() == "Female" && name != null)
                    {
                        synthType.GetMethod("SelectVoice", new[] { typeof(string) })
                            ?.Invoke(_synth, new object[] { name.ToString() });
                        return;
                    }
                }
            }
            catch { /* default voice is fine */ }
        }

        private void SelectFemaleSapiVoice(Type sapiType)
        {
            try
            {
                object voices = sapiType.InvokeMember("GetVoices",
                    BindingFlags.InvokeMethod, null, _sapi, new object[] { "", "" });
                int count = (int)voices.GetType().InvokeMember("Count",
                    BindingFlags.GetProperty, null, voices, null);
                for (int i = 0; i < count; i++)
                {
                    object voice = voices.GetType().InvokeMember("Item",
                        BindingFlags.InvokeMethod, null, voices, new object[] { i });
                    string desc = voice.GetType().InvokeMember("GetDescription",
                        BindingFlags.InvokeMethod, null, voice, new object[] { -1 }) as string ?? "";
                    string id = voice.GetType().InvokeMember("Id",
                        BindingFlags.GetProperty, null, voice, null) as string ?? "";
                    string hay = (desc + " " + id).ToLowerInvariant();
                    if (hay.Contains("zira") || hay.Contains("female") || hay.Contains("hazel")
                        || hay.Contains("susan") || hay.Contains("catherine"))
                    {
                        sapiType.InvokeMember("Voice", BindingFlags.SetProperty,
                            null, _sapi, new[] { voice });
                        return;
                    }
                }
            }
            catch { /* default voice is fine */ }
        }

        private void OnDestroy()
        {
            StopSpeaking();
            try { (_synth as IDisposable)?.Dispose(); } catch { /* ignore */ }
        }
    }
}
