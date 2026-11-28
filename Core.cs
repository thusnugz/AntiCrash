using System;
using System.Reflection;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace AntiCrash
{
    internal static class Core
    {
        public static bool Enabled = true;
        public static int Caught;
        public static int InstBlocked;
        public static int RpcDropped;
        public static int PatchCount;
        static bool warnedFields;

        const int MaxRpcParams = 128;

        static readonly Type PunParams = typeof(Photon.Pun.InstantiateParameters);
        const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo F_prefabName = PunParams.GetField("prefabName", AnyInstance);
        static readonly FieldInfo F_position = PunParams.GetField("position", AnyInstance);
        static readonly FieldInfo F_viewIDs = PunParams.GetField("viewIDs", AnyInstance);
        static readonly FieldInfo F_creator = PunParams.GetField("creator", AnyInstance);

        public static void Apply(Harmony harmony)
        {
            Patch(harmony, "ExecuteRpc", true);
            Patch(harmony, "OnEvent", false);
            PatchInstantiate(harmony);
            VoiceCrashGuard.Install(harmony);
            VoiceCrashGuard.Blocked += OnVoiceBlocked;
        }

        static void OnVoiceBlocked(string msg, int actor)
        {
            Caught++;
        }

        static void PatchInstantiate(Harmony harmony)
        {
            MethodInfo target = null;
            foreach (var m in typeof(PhotonNetwork).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "NetworkInstantiate" && m.GetParameters().Length == 3)
                {
                    target = m;
                    break;
                }
            }

            if (target == null)
            {
                Plugin.Log?.LogWarning("[AntiCrash] NetworkInstantiate(InstantiateParameters,...) not found.");
                return;
            }

            try
            {
                harmony.Patch(target,
                    prefix: new HarmonyMethod(typeof(Core), nameof(InstantiatePrefix)),
                    finalizer: new HarmonyMethod(typeof(Core), nameof(Finalizer)));
                Plugin.Log?.LogInfo("[AntiCrash] guarding PhotonNetwork.NetworkInstantiate");
                PatchCount++;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning("[AntiCrash] failed to patch NetworkInstantiate: " + e.Message);
            }
        }

        static bool InstantiatePrefix(object parameters, bool roomObject, bool instantiateEvent)
        {
            if (!Enabled || !instantiateEvent || parameters == null)
                return true;

            if (F_prefabName == null || F_viewIDs == null)
            {
                if (!warnedFields)
                {
                    warnedFields = true;
                    Plugin.Log?.LogWarning("[AntiCrash] InstantiateParameters fields not found - spawn guard disabled.");
                }
                return true;
            }

            try
            {
                string prefab = F_prefabName?.GetValue(parameters) as string;
                var pos = (Vector3)(F_position?.GetValue(parameters) ?? default(Vector3));
                var viewIDs = F_viewIDs?.GetValue(parameters) as int[];
                var creator = F_creator?.GetValue(parameters) as Player;

                string who = creator != null ? (creator.NickName ?? creator.UserId ?? "?") : "?";

                if (string.IsNullOrEmpty(prefab))
                    return Block("empty prefab name", who, viewIDs);

                if (float.IsNaN(pos.x) || float.IsNaN(pos.y) || float.IsNaN(pos.z) ||
                    float.IsInfinity(pos.x) || float.IsInfinity(pos.y) || float.IsInfinity(pos.z))
                    return Block("NaN/Inf position", who, viewIDs);

                if (viewIDs == null || viewIDs.Length == 0 || viewIDs.Length > 32)
                    return Block("bad viewID count " + (viewIDs == null ? -1 : viewIDs.Length), who, viewIDs);

                foreach (int id in viewIDs)
                {
                    if (id <= 0)
                        return Block("non-positive viewID " + id, who, viewIDs);
                    var existing = PhotonNetwork.GetPhotonView(id);
                    if (existing != null)
                        return Block("viewID collision " + id + " (" + prefab + ")", who, viewIDs);
                }

                return true;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning("[AntiCrash] instantiate check failed: " + e.Message);
                return false;
            }
        }

        static bool Block(string reason, string who, int[] viewIDs)
        {
            InstBlocked++;
            Caught++;
            Plugin.Log?.LogWarning($"[AntiCrash] blocked remote instantiate from {who}: {reason}");
            return false;
        }

        static void Patch(Harmony harmony, string name, bool logCalls)
        {
            MethodInfo target = null;
            foreach (var m in typeof(PhotonNetwork).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == name)
                {
                    target = m;
                    break;
                }
            }

            if (target == null)
            {
                Plugin.Log?.LogWarning("[AntiCrash] PhotonNetwork." + name + " not found.");
                return;
            }

            try
            {
                harmony.Patch(target,
                    prefix: logCalls ? new HarmonyMethod(typeof(Core), nameof(Prefix)) : null,
                    finalizer: new HarmonyMethod(typeof(Core), nameof(Finalizer)));
                Plugin.Log?.LogInfo("[AntiCrash] guarding PhotonNetwork." + name);
                PatchCount++;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning("[AntiCrash] failed to patch " + name + ": " + e.Message);
            }
        }

        static bool Prefix(object[] __args)
        {
            if (__args == null || __args.Length == 0)
                return true;

            try
            {
                if (Enabled && __args[0] is Hashtable rpcData &&
                    rpcData.ContainsKey((byte)4) &&
                    rpcData[(byte)4] is object[] ps &&
                    ps.Length > MaxRpcParams)
                {
                    RpcDropped++;
                    Caught++;
                    return false;
                }
            }
            catch { }

            return true;
        }

        static Exception Finalizer(Exception __exception)
        {
            if (__exception == null)
                return null;
            if (!Enabled)
                return __exception;

            Caught++;
            Plugin.Log?.LogWarning("[AntiCrash] blocked RPC exception: " + __exception.GetType().Name);
            return null;
        }
    }
}
