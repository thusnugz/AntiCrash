using System;
using System.Reflection;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace AntiCrash
{
    public static class VoiceCrashGuard
    {
        private const int MinRate = 8000;
        private const int MaxRate = 96000;
        private const int MaxChannels = 2;
        private const int MaxFrameSamples = 96000;
        private const int MaxBufferSamples = 96000 * 8;

        public static bool Enabled
        {
            get { return Core.Enabled; }
            set { Core.Enabled = value; }
        }

        public static event Action<string, int> Blocked;

        public static int BlockedCount { get; internal set; }

        public static string LastMessage { get; private set; }


        public static float LastBlockedTime { get; private set; } = -1f;

        public static bool IsInstalled { get; private set; }

        private static Harmony _harmony;
        private static bool _ownsHarmony;
        private static MethodInfo _streamTarget, _clipTarget;
        private static FieldInfo _info, _playerId;
        private static PropertyInfo _rate, _channels, _frameSamples;

        public static bool Install(Harmony harmony = null)
        {
            if (IsInstalled) return true;
            _ownsHarmony = harmony == null;
            _harmony = harmony ?? new Harmony("voicecrashguard." + Guid.NewGuid().ToString("N"));

            bool stream = PatchStream();
            bool clip = PatchClip();
            IsInstalled = stream || clip;
            return IsInstalled;
        }

        public static void Uninstall()
        {
            if (_harmony == null) return;
            try
            {
                if (_streamTarget != null) _harmony.Unpatch(_streamTarget, HarmonyPatchType.All, _harmony.Id);
                if (_clipTarget != null) _harmony.Unpatch(_clipTarget, HarmonyPatchType.All, _harmony.Id);
            }
            catch { }
            if (_ownsHarmony) _harmony = null;
            IsInstalled = false;
        }

        private static bool PatchStream()
        {
            try
            {
                Type link = AccessTools.TypeByName("Photon.Voice.Unity.RemoteVoiceLink");
                Type info = AccessTools.TypeByName("Photon.Voice.VoiceInfo");
                Type speaker = AccessTools.TypeByName("Photon.Voice.Unity.Speaker");
                if (link == null || info == null || speaker == null) return false;
                _info = AccessTools.Field(link, "Info");
                _playerId = AccessTools.Field(link, "PlayerId");
                _rate = AccessTools.Property(info, "SamplingRate");
                _channels = AccessTools.Property(info, "Channels");
                _frameSamples = AccessTools.Property(info, "FrameDurationSamples");
                _streamTarget = AccessTools.Method(speaker, "OnRemoteVoiceInfo");
                if (_info == null || _rate == null || _channels == null || _streamTarget == null) return false;
                _harmony.Patch(_streamTarget, prefix: new HarmonyMethod(Local("StreamPrefix")));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool PatchClip()
        {
            try
            {
                Type output = AccessTools.TypeByName("Photon.Voice.Unity.UnityAudioOut");
                _clipTarget = output != null ? AccessTools.Method(output, "OutCreate") : null;
                if (_clipTarget == null) return false;
                _harmony.Patch(_clipTarget,
                    prefix: new HarmonyMethod(Local("ClipPrefix")),
                    finalizer: new HarmonyMethod(Local("ClipFinalizer")));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static MethodInfo Local(string name)
        {
            return typeof(VoiceCrashGuard).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }

        private static bool RateChannels(int rate, int channels)
        {
            return rate >= MinRate && rate <= MaxRate && channels >= 1 && channels <= MaxChannels;
        }

        private static bool StreamPrefix(object stream)
        {
            if (!Enabled || stream == null) return true;
            try
            {
                object info = _info.GetValue(stream);
                if (info == null) return true;
                int rate = (int)_rate.GetValue(info);
                int channels = (int)_channels.GetValue(info);
                int frame = _frameSamples != null ? (int)_frameSamples.GetValue(info) : 1;
                if (RateChannels(rate, channels) && frame > 0 && frame <= MaxFrameSamples) return true;
                int actor = _playerId != null ? (int)_playerId.GetValue(stream) : 0;
                Report(rate + " Hz, " + channels + " ch, " + frame + " samples/frame", actor);
                return false;
            }
            catch
            {
                return true; 
            }
        }

        private static bool ClipPrefix(int frequency, int channels, int bufferSamples)
        {
            if (!Enabled) return true;
            if (RateChannels(frequency, channels) && bufferSamples > 0 && bufferSamples <= MaxBufferSamples) return true;
            Report(frequency + " Hz, " + channels + " ch, buffer " + bufferSamples, 0);
            return false;
        }

        private static Exception ClipFinalizer(Exception __exception)
        {
            return __exception is ArgumentException ? null : __exception;
        }

        private static void Report(string details, int actor)
        {
            BlockedCount++;
            LastBlockedTime = Time.unscaledTime;
            LastMessage = "Voice crash blocked: " + NameOf(actor) + " sent a broken voice stream (" + details + "). Their voice is ignored.";
            Plugin.Log?.LogWarning("[VoiceCrashGuard] " + LastMessage);
            Action<string, int> handler = Blocked;
            if (handler == null) return;
            try { handler(LastMessage, actor); }
            catch { }
        }

        private static string NameOf(int actor)
        {
            try
            {
                if (actor > 0 && PhotonNetwork.CurrentRoom != null)
                {
                    Photon.Realtime.Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor);
                    if (player != null && !string.IsNullOrEmpty(player.NickName)) return player.NickName;
                }
            }
            catch { }
            return actor > 0 ? "player #" + actor : "a player";
        }
    }
}
