using System;
using System.Runtime.InteropServices;
using System.Text;
using Il2CppInterop.Runtime;
using MelonLoader;

namespace GoghShaders.Core
{
    /// <summary>
    /// Developer-only: opens a Workshop room in the game's own room viewer (the same request the game's
    /// Workshop browser sends), so a build can be checked in a specific room. Armed only when the
    /// UserData/GoghShaders/auto folder exists.
    /// </summary>
    internal static class AgyAutoView
    {
        private static Il2CppProject.HomeScene.MoveToRoomViewingProcessProvider _prov;
        public static string LastScene = "";

        private static void Capture(Il2CppProject.HomeScene.MoveToRoomViewingProcessProvider __instance) { _prov = __instance; }

        public static void Init(HarmonyLib.Harmony harmony)
        {
            try
            {
                string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "GoghShaders", "auto");
                if (!System.IO.Directory.Exists(dir)) return;
                var target = typeof(Il2CppProject.HomeScene.MoveToRoomViewingProcessProvider).GetMethod("Provide");
                harmony.Patch(target, prefix: new HarmonyLib.HarmonyMethod(typeof(AgyAutoView).GetMethod(nameof(Capture), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            }
            catch (Exception ex) { MelonLogger.Warning("[AgyAuto] view hook: " + ex.Message); }
        }

        public static unsafe string Push(ulong id)
        {
            var prov = _prov; if (prov == null) return "provider not captured";
            var consumer = prov.MoveToRoomViewingRequestConsumer; if (consumer == null) return "consumer null";
            IntPtr obj = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)(object)consumer).Pointer;
            var info = new Il2CppProject.SteamWorks.SteamWorkshopRoomInfo(Il2CppProject.SteamWorks.SteamWorkshopRoomInfo.DefaultData);
            info.PublishedFileId = id; info.Title = "view"; info.IsInstalled = false; info.IsSubscribed = false;
            var tcs = new Il2CppCysharp.Threading.Tasks.UniTaskCompletionSource();
            var req = new Il2CppProject.HomeScene.MoveToRoomViewingRequest(info, tcs);
            IntPtr reqPtr = ((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)(object)req).Pointer;
            IntPtr klass = IL2CPP.il2cpp_object_get_class(obj);
            IntPtr iter = IntPtr.Zero, m, push = IntPtr.Zero;
            while ((m = IL2CPP.il2cpp_class_get_methods(klass, ref iter)) != IntPtr.Zero)
            {
                string n = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_method_get_name(m)) ?? "";
                if (n.Contains("PushRequest")) push = m;
            }
            if (push == IntPtr.Zero) return "PushRequest not found";
            bool vt = IL2CPP.il2cpp_class_is_valuetype(IL2CPP.il2cpp_object_get_class(reqPtr));
            void** args = stackalloc void*[1];
            args[0] = vt ? (void*)IL2CPP.il2cpp_object_unbox(reqPtr) : (void*)reqPtr;
            IntPtr exc = IntPtr.Zero;
            IL2CPP.il2cpp_runtime_invoke(push, obj, args, ref exc);
            return exc != IntPtr.Zero ? "PushRequest threw" : "pushed";
        }
    }
}
