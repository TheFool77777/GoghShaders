using System;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using MelonLoader;

namespace GoghShaders.Core
{
    /// <summary>The effect files embedded in GoghShaders.dll (see GoghShaders.csproj): read in memory, or located inside the DLL file.</summary>
    internal static class EmbeddedResource
    {
        public static byte[] Read(string name)
        {
            try
            {
                using var res = typeof(EmbeddedResource).Assembly.GetManifestResourceStream(name);
                if (res == null) return null;
                using var ms = new MemoryStream();
                res.CopyTo(ms);
                return ms.ToArray();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[AgyGfx] Reading {name}: {ex.Message}");
                return null;
            }
        }

        /// <summary>Byte offset and length of an embedded resource's data inside the DLL file on disk.</summary>
        public static bool TryLocate(string dllPath, string name, out long offset, out int length)
        {
            offset = 0;
            length = 0;
            try
            {
                using var fs = new FileStream(dllPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var pe = new PEReader(fs, PEStreamOptions.LeaveOpen);
                var cor = pe.PEHeaders.CorHeader;
                if (cor == null) return false;
                int rva = cor.ResourcesDirectory.RelativeVirtualAddress;
                long blob = -1;
                foreach (var s in pe.PEHeaders.SectionHeaders)
                {
                    if (rva >= s.VirtualAddress && rva < s.VirtualAddress + Math.Max(s.VirtualSize, s.SizeOfRawData))
                    {
                        blob = (long)rva - s.VirtualAddress + s.PointerToRawData;
                        break;
                    }
                }
                if (blob < 0) return false;

                var md = pe.GetMetadataReader();
                foreach (var h in md.ManifestResources)
                {
                    var r = md.GetManifestResource(h);
                    if (!r.Implementation.IsNil || md.GetString(r.Name) != name) continue;
                    long at = blob + r.Offset;   // each resource is a 4-byte length followed by its data
                    var len = new byte[4];
                    fs.Position = at;
                    if (fs.Read(len, 0, 4) != 4) return false;
                    length = BitConverter.ToInt32(len, 0);
                    offset = at + 4;
                    return length > 0 && offset + length <= fs.Length;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[AgyGfx] Locating {name}: {ex.Message}");
            }
            return false;
        }

        /// <summary>Where GoghShaders.dll is on disk.</summary>
        public static string DllPath()
        {
            string p = null;
            try { p = typeof(EmbeddedResource).Assembly.Location; } catch { }
            if (string.IsNullOrEmpty(p) || !File.Exists(p))
                p = Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "GoghShaders.dll");
            return p;
        }
    }
}
