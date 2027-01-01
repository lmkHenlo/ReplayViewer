using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using FMOD;
using FMOD.Studio;

namespace ReplayViewer
{
    /// <summary>What FMOD said no to.</summary>
    internal sealed class FmodException : Exception
    {
        internal readonly RESULT Result;

        internal FmodException(RESULT result, string what) : base($"{what}: {result}") => Result = result;
    }

    /// <summary>A copy has nothing in it that can be heard.</summary>
    internal sealed class SilentException : Exception
    {
        internal SilentException() : base("It is silent.") { }
    }

    /// <summary>The hidden engine itself doesn't go on. No other sound can be copied after this.</summary>
    internal sealed class EngineStoppedException : Exception
    {
        internal EngineStoppedException(string message, Exception cause = null) : base(message, cause) { }
    }

    internal static class Fmod
    {
        /// <summary>The event sits on the listener: at the origin, both looking the same way.</summary>
        internal static readonly ATTRIBUTES_3D Here = new ATTRIBUTES_3D { forward = new VECTOR { z = 1 }, up = new VECTOR { y = 1 } };

        internal static void Must(this RESULT result, string what)
        {
            if (result != RESULT.OK)
                throw new FmodException(result, what);
        }

        /// <summary>How many effects FMOD kept in use when they were let go of. They stay until the game closes.</summary>
        internal static int Kept { get; private set; }
        // What FMOD may still call must not be collected.
        private static readonly List<object> KeptAlive = new List<object>();

        /// <summary>Releases an effect. FMOD refuses while the effect is still connected, so then it's taken out first.</summary>
        internal static void LetGo(ref DSP dsp, object calls = null)
        {
            if (!dsp.hasHandle())
                return;
            if (!dsp.release().Ok())
            {
                dsp.disconnectAll(true, true);
                if (!dsp.release().Ok())
                {
                    Kept++;
                    lock (KeptAlive)
                        KeptAlive.Add(calls);
                }
            }
            dsp.clearHandle();
        }

        internal static bool Ok(this RESULT result) => result == RESULT.OK;
    }

    /// <summary>
    /// Calls that go straight to FMOD. Other mods patch the game's versions of these to hear about every sound, and would be
    /// told about the hidden engine's sounds, on a thread they don't expect. The recorder of this mod is one of those.
    /// </summary>
    internal static class Direct
    {
        /// <summary>Why the direct calls can't be used, when they can't. The game's versions stand in for them.</summary>
        internal static string Problem { get; private set; }

        internal static RESULT Create(EventDescription description, out EventInstance instance)
        {
            instance = default;
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventDescription_CreateInstance(description.handle, out instance.handle);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return description.createInstance(out instance);
        }

        internal static RESULT Start(EventInstance instance)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventInstance_Start(instance.handle);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return instance.start();
        }

        internal static RESULT Stop(EventInstance instance, STOP_MODE mode)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventInstance_Stop(instance.handle, mode);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return instance.stop(mode);
        }

        internal static RESULT Release(EventInstance instance)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventInstance_Release(instance.handle);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return instance.release();
        }

        internal static RESULT Place(EventInstance instance, ATTRIBUTES_3D at)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventInstance_Set3DAttributes(instance.handle, ref at);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return instance.set3DAttributes(at);
        }

        /// <param name="atOnce">Else it gets there as fast as the sound's makers let it.</param>
        internal static RESULT Set(EventInstance instance, string setting, float value, bool atOnce = true)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_EventInstance_SetParameterByName(instance.handle, Encoding.UTF8.GetBytes(setting + "\0"), value, atOnce);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return instance.setParameterByName(setting, value, atOnce);
        }

        internal static RESULT Load(FMOD.Studio.System system, string file)
        {
            if (Problem == null)
                try
                {
                    return FMOD_Studio_System_LoadBankFile(system.handle, Encoding.UTF8.GetBytes(file + "\0"), LOAD_BANK_FLAGS.NORMAL, out _);
                }
                catch (Exception e) when (IsMissing(e)) { }
            return system.loadBankFile(file, LOAD_BANK_FLAGS.NORMAL, out _);
        }

        private static bool IsMissing(Exception e)
        {
            if (!(e is DllNotFoundException || e is EntryPointNotFoundException))
                return false;
            Problem = e.Message;
            return true;
        }

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventDescription_CreateInstance(IntPtr description, out IntPtr instance);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventInstance_Start(IntPtr instance);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventInstance_Stop(IntPtr instance, STOP_MODE mode);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventInstance_Release(IntPtr instance);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventInstance_Set3DAttributes(IntPtr instance, ref ATTRIBUTES_3D at);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_EventInstance_SetParameterByName(IntPtr instance, byte[] name, float value, bool ignoreSeekSpeed);

        [DllImport(STUDIO_VERSION.dll)]
        private static extern RESULT FMOD_Studio_System_LoadBankFile(IntPtr system, byte[] file, LOAD_BANK_FLAGS flags, out IntPtr bank);
    }
}
