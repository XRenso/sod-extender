using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace SodExtender
{
    /// <summary>Catches exceptions from mod patches at run time. A patch that throws every frame
    /// would otherwise flood the log and skip the other mods' postfixes on the same method.</summary>
    internal static class PatchGuard
    {
        internal const int MaxErrors = 3;

        private sealed class Owner
        {
            public ModRecord Record;
            public Harmony Harmony;
            public int Errors;
            public string LastError;
        }

        private static readonly Dictionary<Assembly, Owner> _owners = new();
        private static readonly Dictionary<ModRecord, Owner> _byRecord = new();
        private static readonly HashSet<MethodBase> _guarded = new();
        private static readonly Queue<Owner> _toTurnOff = new();
        private static readonly Harmony _guard = new("sod.extender.guard");

        /// <summary>harmony is null for a plugin mod: it makes its own.</summary>
        internal static void Register(Assembly assembly, ModRecord record, Harmony harmony)
        {
            if (!_byRecord.TryGetValue(record, out var owner))
                _byRecord[record] = owner = new Owner { Record = record, Harmony = harmony };
            _owners[assembly] = owner;
        }

        /// <summary>Flag [Guard] GuardPatchMethods: catches exceptions inside the mod's own Prefix and Postfix methods.
        /// The finalizer of Protect is too late for them: after a prefix that throws, the game's method and the patches
        /// of the other mods do not run. MUST run before PatchAll: a guard on a patch method that is already in use
        /// kills the process.</summary>
        internal static void ProtectPatchMethods(Assembly assembly)
        {
            if (!Plugin.GuardPatchMethods) return;
            var used = Harmony.GetAllPatchedMethods().ToList().SelectMany(PatchesOf).Select(p => p.PatchMethod).ToHashSet();
            foreach (var type in assembly.GetTypes())
            {
                if (!type.IsDefined(typeof(HarmonyAttribute), true) || type.ContainsGenericParameters ||
                    typeof(Il2CppObjectBase).IsAssignableFrom(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var prefix = method.Name == "Prefix" || method.IsDefined(typeof(HarmonyPrefix), false);
                    var postfix = method.Name == "Postfix" || method.IsDefined(typeof(HarmonyPostfix), false);
                    // A postfix that returns a value replaces the result: there is no safe value for it here.
                    var isVoid = method.ReturnType == typeof(void);
                    if (!(isVoid && (prefix || postfix)) && !(method.ReturnType == typeof(bool) && prefix && !postfix)) continue;
                    if (method.ContainsGenericParameters || used.Contains(method)) continue;
                    try
                    {
                        _guard.Patch(method, finalizer: new HarmonyMethod(typeof(PatchGuard), isVoid ? nameof(PatchFinalizer) : nameof(BoolPrefixFinalizer)));
                    }
                    catch (Exception ex)
                    {
                        Extender.LogWarning($"No guard on {type.Name}.{method.Name}: {ex.Message}");
                    }
                }
            }
        }

        private static Exception PatchFinalizer(Exception __exception)
            => __exception == null ? null : Finalizer(__exception);

        /// <summary>A bool prefix that throws must not skip the game's method: true = run it.</summary>
        private static Exception BoolPrefixFinalizer(Exception __exception, ref bool __result)
        {
            if (__exception == null) return null;
            __result = true;
            return Finalizer(__exception);
        }

        /// <summary>Adds the finalizer to each method the mod patched, once per method.</summary>
        internal static void Protect(Harmony harmony)
        {
            var finalizer = new HarmonyMethod(typeof(PatchGuard), nameof(Finalizer));
            foreach (var method in harmony.GetPatchedMethods().ToList())
                if (_guarded.Add(method))
                    _guard.Patch(method, finalizer: finalizer);
        }

        private static IEnumerable<Patch> PatchesOf(MethodBase method)
        {
            var info = Harmony.GetPatchInfo(method);
            return info == null ? Enumerable.Empty<Patch>()
                : info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers).Concat(info.ILManipulators);
        }

        private static Owner OwnerOf(Patch patch)
        {
            var assembly = patch.PatchMethod?.DeclaringType?.Assembly;
            return assembly != null && _owners.TryGetValue(assembly, out var owner) ? owner : null;
        }

        /// <summary>Guards methods that a mod patched later than OnLoad, or with its own Harmony instance.
        /// Finds them by the DLL of the patch, so it also covers plugin mods.</summary>
        internal static void ProtectNew()
        {
            var finalizer = new HarmonyMethod(typeof(PatchGuard), nameof(Finalizer));
            foreach (var method in Harmony.GetAllPatchedMethods().ToList())
            {
                if (_guarded.Contains(method)) continue;
                try
                {
                    if (!PatchesOf(method).Any(p => OwnerOf(p) != null)) continue;
                    _guarded.Add(method);
                    _guard.Patch(method, finalizer: finalizer);
                }
                catch (Exception ex)
                {
                    _guarded.Add(method); // do not try again every time
                    Extender.LogWarning($"No guard on {method.DeclaringType?.Name}.{method.Name}: {ex.Message}");
                }
            }
        }

        /// <summary>Removes every patch that comes from the DLLs of this mod, whatever Harmony instance made it.</summary>
        internal static void RemovePatches(ModRecord record)
        {
            foreach (var method in Harmony.GetAllPatchedMethods().ToList())
                foreach (var patch in PatchesOf(method).Where(p => OwnerOf(p)?.Record == record).ToList())
                    _guard.Unpatch(method, patch.PatchMethod);
        }

        private const float LookSeconds = 2f;
        private static float _nextLook;
        private static int _patchedBefore;

        internal static void LookForNewPatches() => _patchedBefore = -1;

        /// <summary>Looks when the number of patched methods changed. Not in a long frame: that is a load.</summary>
        private static void WatchNewPatches()
        {
            if (Time.unscaledTime < _nextLook || Time.unscaledDeltaTime >= StableGate.LongFrameSeconds) return;
            _nextLook = Time.unscaledTime + LookSeconds;
            if (Harmony.GetAllPatchedMethods().Count() == _patchedBefore) return;
            ProtectNew();
            _patchedBefore = Harmony.GetAllPatchedMethods().Count();
        }

        /// <summary>Returns null to swallow a mod's exception. An exception of the game itself passes through.</summary>
        private static Exception Finalizer(Exception __exception)
        {
            if (__exception == null) return null;
            var owner = FindOwner(__exception);
            if (owner == null) return __exception;

            Count(owner, __exception);
            return null;
        }

        /// <summary>Counts an error against a mod in the shared budget. The event dispatcher uses it too.
        /// The turn-off itself waits for Tick, outside the callback.</summary>
        internal static void ReportError(ModRecord record, Exception exception)
        {
            if (record == null || exception == null) return;
            if (!_byRecord.TryGetValue(record, out var owner))
            {
                if (record.Instance?.Harmony == null) return;
                _byRecord[record] = owner = new Owner { Record = record, Harmony = record.Instance.Harmony };
            }
            Count(owner, exception);
        }

        private static void Count(Owner owner, Exception exception)
        {
            if (owner.Record.State == ModState.Failed) return;
            owner.Errors++;
            owner.LastError = exception.GetType().Name + ": " + exception.Message;
            if (owner.Errors <= MaxErrors)
                Extender.LogError($"Mod {owner.Record.Name}, error {owner.Errors}/{MaxErrors}: {exception}");
            if (owner.Errors == MaxErrors)
                _toTurnOff.Enqueue(owner);
        }

        private static Owner FindOwner(Exception exception)
        {
            return FindOwner(new StackTrace(exception));
        }

        /// <summary>The mod whose code is on this stack, or null.</summary>
        internal static ModRecord OwnerOf(StackTrace stack) => FindOwner(stack)?.Record;

        private static Owner FindOwner(StackTrace stack)
        {
            var frames = stack.GetFrames();
            if (frames == null) return null;
            foreach (var frame in frames)
            {
                var assembly = (frame.GetMethod()?.DeclaringType ?? OriginalType(frame))?.Assembly;
                if (assembly != null && _owners.TryGetValue(assembly, out var owner)) return owner;
            }
            return null;
        }

        /// <summary>A guarded patch method runs as a nameless copy. Only Harmony knows the original.
        /// Harmony itself throws on some IL2CPP frames.</summary>
        private static Type OriginalType(StackFrame frame)
        {
            try { return Harmony.GetOriginalMethodFromStackframe(frame)?.DeclaringType; }
            catch (Exception) { return null; }
        }

        // Flag [Guard] DeferUnpatch: turned-off mods wait here until the game is calm.
        private static readonly Queue<Owner> _toUnpatch = new();
        private static readonly StableGate _gate = new();

        /// <summary>Unpatching a method while it runs is unsafe, so this runs from a separate Unity Update.</summary>
        internal static void Tick()
        {
            WatchNewPatches();
            while (_toTurnOff.Count > 0)
            {
                var owner = _toTurnOff.Dequeue();
                var reason = $"{MaxErrors} errors in patches or events, last: {owner.LastError}";
                if (Plugin.DeferUnpatch)
                {
                    // The mod is off now (State = Failed: no events, the finalizer swallows its errors
                    // silently). Its patches stay until the game is calm, see StableGate.
                    Extender.TurnOff(owner.Record, owner.Harmony, reason, unpatchNow: false);
                    _toUnpatch.Enqueue(owner);
                }
                else
                {
                    Extender.TurnOff(owner.Record, owner.Harmony, reason, unpatchNow: true);
                }
            }

            if (_toUnpatch.Count == 0) return;
            var started = SessionData.Instance != null && SessionData.Instance.startedGame;
            if (!_gate.Update(started, Time.unscaledDeltaTime)) return;
            while (_toUnpatch.Count > 0)
            {
                var owner = _toUnpatch.Dequeue();
                Extender.FinishTurnOff(owner.Record, owner.Harmony);
            }
        }
    }

    public class ExtenderBehaviour : MonoBehaviour
    {
        public ExtenderBehaviour(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            PatchGuard.Tick();
            Extender.Tick();
            Events.Tick();
            StatusPanel.Tick();
        }
    }
}
