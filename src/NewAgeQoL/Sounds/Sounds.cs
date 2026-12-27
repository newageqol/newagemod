using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class Sounds
    {
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        private static AudioSource _own;
        private static bool _wasCombat;
        private static RoundType _phase = RoundType.UNKNOWN_ROUND;
        private static float _at;
        private static float _fightAt;
        private static float _sampleAt;
        private static bool _samplePm;
        private static AudioSource _try;

        private static float Volume =>
            Options.SoundVolume == null ? 1f : Mathf.Clamp01(Options.SoundVolume.Value);

        private static float PmVolume =>
            Options.PmVolume == null ? 1f : Mathf.Clamp01(Options.PmVolume.Value);

        internal static bool Active => Volume > 0.001f;

        private static object _chatOn;
        private static string _lastKey = "";
        private static float _lastAt;

        private static void Listen()
        {
            var nc = NetworkConnection.Instance;
            if (nc == null || !nc.IsConnected()) { _chatOn = null; return; }
            if (ReferenceEquals(_chatOn, nc)) return;
            nc.RemoveMessageListener(ResponseConsts.CHAT_RESPONCE, OnChat);
            nc.AddMessageListener(ResponseConsts.CHAT_RESPONCE, OnChat);
            _chatOn = nc;
        }

        private static void OnChat(object m)
        {
            try
            {
                var msg = m as Transport.Messages.Responses.Chat.ChatResponseMessage;
                if (msg == null) return;
                bool team = msg.Type == 9;
                if (msg.Type != 2 && !team) return;
                if (string.IsNullOrEmpty(msg.Sender) || string.IsNullOrEmpty(msg.Text)) return;
                try { if (GameSettings.Instance != null && GameSettings.Instance.IsIgnored(msg.Sender)) return; } catch { }

                int me = 0;
                try { me = Controllers.User.UserInfo.UserId; } catch { }
                bool mine = me > 0 && msg.SenderId == me;
                bool toMe = team ? !mine
                    : (msg.ReceiverId.HasValue ? (me <= 0 || msg.ReceiverId.Value == me) : (me <= 0 || !mine));
                if (!mine && !toMe) return;

                string key = msg.Type + "|" + msg.SenderId + "|" + msg.Text;
                if (key == _lastKey && Time.unscaledTime - _lastAt < 1.5f) return;
                _lastKey = key;
                _lastAt = Time.unscaledTime;

                if (team) Team(); else Pm();
            }
            catch (Exception e) { Journal.Caught("[sound] chat: " + e.Message); }
        }

        internal static void Tick()
        {
            try
            {
                Listen();
                SampleTick();
                if (Time.unscaledTime < _at) return;
                _at = Time.unscaledTime + 0.1f;
                bool combat = GameState.InCombat();
                if (combat && !_wasCombat)
                {
                    _phase = RoundType.UNKNOWN_ROUND;
                    _fightAt = Time.unscaledTime;
                    Play("fight_start");
                }
                _wasCombat = combat;
                if (!combat) { _phase = RoundType.UNKNOWN_ROUND; return; }
                var cd = GameState.Combat();
                if (cd == null) return;
                var t = cd.RoundType;
                if (t == _phase) return;
                bool fightEnded = (_phase == RoundType.COMBAT_ROUND || _phase == RoundType.CALCULATING_COMBAT) && t == RoundType.WALK_ROUND;
                _phase = t;
                if (fightEnded && Time.unscaledTime - _fightAt > 2f) Play("round_end");
            }
            catch (Exception e) { Journal.Caught("[sound] " + e.Message); }
        }

        internal static void Pm()
        {
            Fire(Clip("pm"), PmVolume);
        }

        internal static void Sample(bool pm)
        {
            _samplePm = pm;
            _sampleAt = Time.unscaledTime + 0.35f;
            try { if (_try != null) _try.Stop(); } catch (Exception e) { Journal.Slip("[sound] sample stop", e); }
        }

        private static void SampleTick()
        {
            if (_sampleAt <= 0f || Time.unscaledTime < _sampleAt) return;
            _sampleAt = 0f;
            float volume = _samplePm ? PmVolume : Volume;
            var clip = Clip(_samplePm ? "pm" : "fight_start");
            if (clip == null || volume <= 0.001f) return;
            if (_try == null)
            {
                var go = new GameObject("QoLSoundSample", typeof(AudioSource));
                UnityEngine.Object.DontDestroyOnLoad(go);
                _try = go.GetComponent<AudioSource>();
                _try.playOnAwake = false;
                _try.spatialBlend = 0f;
                _try.bypassListenerEffects = true;
            }
            _try.Stop();
            _try.clip = clip;
            _try.volume = volume;
            _try.Play();
        }

        internal static void Team()
        {
            Pm();
        }

        private static void Play(string name)
        {
            Fire(Clip(name), Volume);
        }

        internal static void Horn(AudioClip clip)
        {
            Fire(clip, Volume);
        }

        private static void Fire(AudioClip clip, float volume)
        {
            try
            {
                if (clip == null) return;
                if (volume <= 0.001f) return;
                if (_own == null)
                {
                    var go = new GameObject("QoLSounds", typeof(AudioSource));
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _own = go.GetComponent<AudioSource>();
                    _own.playOnAwake = false;
                    _own.spatialBlend = 0f;
                    _own.bypassListenerEffects = true;
                }
                _own.volume = 1f;
                _own.PlayOneShot(clip, volume);
            }
            catch (Exception e) { Journal.Caught("[sound] " + e.Message); }
        }

        private static AudioClip Clip(string name)
        {
            AudioClip clip;
            if (Clips.TryGetValue(name, out clip)) return clip;
            clip = null;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string res = null;
                foreach (var r in asm.GetManifestResourceNames())
                    if (r.EndsWith("." + name + ".wav", StringComparison.OrdinalIgnoreCase)) { res = r; break; }
                if (res == null) { Journal.Warn("[sound] resource " + name + " not found in dll"); Clips[name] = null; return null; }
                using (var s = asm.GetManifestResourceStream(res))
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    clip = FromWav(name, ms.ToArray());
                }
            }
            catch (Exception e) { Journal.Warn("[sound] " + name + ": " + e.Message); }
            Clips[name] = clip;
            return clip;
        }

        private static AudioClip FromWav(string name, byte[] wav)
        {
            if (wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F') throw new Exception("not a WAV");
            int p = 12;
            int channels = 1, rate = 22050, bits = 16;
            int dataAt = -1, dataLen = 0;
            while (p + 8 <= wav.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(wav, p, 4);
                int len = BitConverter.ToInt32(wav, p + 4);
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(wav, p + 10);
                    rate = BitConverter.ToInt32(wav, p + 12);
                    bits = BitConverter.ToInt16(wav, p + 22);
                }
                else if (id == "data") { dataAt = p + 8; dataLen = Math.Min(len, wav.Length - dataAt); break; }
                p += 8 + len + (len & 1);
            }
            if (dataAt < 0 || bits != 16) throw new Exception("PCM16 required");
            int count = dataLen / 2;
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = BitConverter.ToInt16(wav, dataAt + i * 2) / 32768f;
            var clip = AudioClip.Create("QoL_" + name, count / channels, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    [HarmonyPatch(typeof(CombatData), nameof(CombatData.PlayPhasesound))]
    public static class GamePhaseSoundPatch
    {
        private static bool Prefix(CombatData __instance)
        {
            try
            {
                if (!Sounds.Active) return true;
                if (__instance == null) return true;
                return false;
            }
            catch (System.Exception slip) { Journal.Slip("[Sounds]", slip); }
            return true;
        }
    }

    [HarmonyPatch(typeof(AudioManager), nameof(AudioManager.PlayUISound))]
    public static class GamePmSoundPatch
    {
        private static bool Prefix(AudioClip audioClip)
        {
            try
            {
                if (audioClip == null) return true;
                var holder = VisualPrefabsHolder.Instance;
                if (holder != null && holder.PrivateMessageSound != null && audioClip == holder.PrivateMessageSound) return false;
                if (!Sounds.Active) return true;
                if (holder != null && holder.MercenaryInvitationSound != null && audioClip == holder.MercenaryInvitationSound)
                {
                    Sounds.Horn(audioClip);
                    return false;
                }
            }
            catch (System.Exception slip) { Journal.Slip("[Sounds]", slip); }
            return true;
        }
    }
}
