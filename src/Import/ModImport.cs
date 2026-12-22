using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>Options for a texture read from a converted file. All are optional.</summary>
    public sealed class TextureImportOptions
    {
        /// <summary>
        /// The texture follows RETUBED's Texture Quality setting, as the game's world textures do. Use it for large
        /// surface textures, not for UI, particles, or small ones. Default false.
        /// </summary>
        public bool FollowTextureQuality { get; set; }

        /// <summary>Keeps a copy readable on the CPU (more memory). Default false.</summary>
        public bool Readable { get; set; }
    }

    /// <summary>Where a mesh's data sits in a converted mesh file. The converter writes these numbers beside the mesh.</summary>
    public sealed class MeshLayout
    {
        /// <summary>The mesh's name.</summary>
        public string Name { get; set; } = "Mesh";

        /// <summary>The number of vertices.</summary>
        public int Vertices { get; set; }

        /// <summary>The number of indices.</summary>
        public int Indices { get; set; }

        /// <summary>Which parts the file has: 1 normals, 2 tangents, 4 uv0, 8 uv1, 16 32-bit indices, 32 colors, 64 tangents to compute.</summary>
        public int Flags { get; set; }

        /// <summary>Each submesh's first index and index count.</summary>
        public IList<int[]> Submeshes { get; set; } = new List<int[]>();

        /// <summary>The bounds, as min x, y, z and max x, y, z.</summary>
        public float[] Bounds { get; set; }
    }

    /// <summary>
    /// The C# side of porting content from the first game, H3VR: reading what the mod's converter wrote. Reach it as
    /// <c>mod.Import</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The conversion itself runs in Python, with TubeKit's <c>tubekit_py</c> package (<c>python -m tubekit_py
    /// convert</c>): once on a mod author's PC for the author's own first-game mod, or on the player's PC at first start
    /// (<see cref="ModTasks"/> runs it) for content that cannot be shared, such as H3VR's own. It reads Unity 5.6 files
    /// and writes textures, meshes, sounds, and item packages. This class turns those files into Unity objects.
    /// </para>
    /// <para>
    /// Content converted from anything that is not the mod author's own (H3VR's files, another person's mod) stays on
    /// the player's PC. Never ship it or put it in a repository. The converter marks such a folder, and TubeKit's
    /// packager refuses it.
    /// </para>
    /// <para>Every call that returns a Unity object is for the main thread. Read the bytes on a worker thread first.</para>
    /// </remarks>
    public sealed class ModImport
    {
        readonly TubeMod mod;

        internal ModImport(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>
        /// A texture from a converted texture file (TubeKit's texture format). Its mips
        /// are kept as converted. Null with one warning when the file cannot be read.
        /// </summary>
        /// <param name="file">The file's bytes.</param>
        /// <param name="name">The texture's name.</param>
        /// <param name="options">Texture Quality and readability. Null means the defaults.</param>
        /// <returns>The texture, or null.</returns>
        public Texture2D Texture(byte[] file, string name, TextureImportOptions options = null)
        {
            name = string.IsNullOrEmpty(name) ? "Texture" : name;
            if (!Ready("texture " + name)) return null;
            bool follow = options != null && options.FollowTextureQuality, readable = options != null && options.Readable;
            bool groupMissing = false;
            string why = null;
            var tex = Safe.Run(mod.Log, "Loading the texture " + name,
                               () => ImportUnity.Texture(file, name, follow, readable, out why, out groupMissing), null);
            if (groupMissing)
                mod.Log.InfoOnce("tubekit-import-texture-quality",
                                 "Textures load at full resolution: this RETUBED has no Texture Quality group for them.");
            if (tex == null && why != null) mod.Log.Warning($"The texture {name} could not be loaded. {why}");
            return tex;
        }

        /// <summary>A cubemap from a converted cubemap file, six faces with their mips. Null with one warning when it cannot be read.</summary>
        /// <param name="file">The file's bytes.</param>
        /// <param name="name">The cubemap's name.</param>
        /// <returns>The cubemap, or null.</returns>
        public Cubemap Cubemap(byte[] file, string name)
        {
            name = string.IsNullOrEmpty(name) ? "Cubemap" : name;
            if (!Ready("cubemap " + name)) return null;
            string why = null;
            var cube = Safe.Run(mod.Log, "Loading the cubemap " + name, () => ImportUnity.Cubemap(file, name, out why), null);
            if (cube == null && why != null) mod.Log.Warning($"The cubemap {name} could not be loaded. {why}");
            return cube;
        }

        /// <summary>A mesh from a converted mesh blob. Null with one warning when the blob does not match the layout.</summary>
        /// <param name="blob">The mesh's bytes.</param>
        /// <param name="layout">Where its parts are.</param>
        /// <param name="readable">Keeps it readable on the CPU, as a collider needs.</param>
        /// <returns>The mesh, or null.</returns>
        public Mesh Mesh(byte[] blob, MeshLayout layout, bool readable = false)
        {
            string name = layout?.Name ?? "Mesh";
            if (!Ready("mesh " + name)) return null;
            string why = null;
            var mesh = Safe.Run(mod.Log, "Loading the mesh " + name, () => ImportUnity.Mesh(blob, layout, readable, out why), null);
            if (mesh == null && why != null) mod.Log.Warning($"The mesh {name} could not be loaded. {why}");
            return mesh;
        }

        bool Ready(string what)
        {
            if (TubeFeatures.Import.IsAvailable) return true;
            mod.Log.WarningOnce("tubekit-import-off", $"Converted files cannot be loaded, starting with the {what}. {TubeFeatures.Import.Reason}");
            return false;
        }

        /// <summary>A clip from a converted WAV file. Null with one warning when it cannot be read.</summary>
        /// <param name="file">The file's bytes.</param>
        /// <param name="name">The clip's name.</param>
        /// <returns>The clip, or null.</returns>
        public AudioClip Sound(byte[] file, string name) => mod.Items.LoadWav(file, name);

        /// <summary>A picture file (PNG or JPG) as a sprite, such as a level's thumbnail. Null with one warning when it cannot be read.</summary>
        /// <param name="file">The file's bytes.</param>
        /// <param name="name">The sprite's name.</param>
        /// <returns>The sprite, or null.</returns>
        public Sprite Picture(byte[] file, string name)
        {
            name = string.IsNullOrEmpty(name) ? "Picture" : name;
            if (!Ready("picture " + name)) return null;
            string why = null;
            var sp = Safe.Run(mod.Log, "Loading the picture " + name, () => ImportUnity.Picture(file, name, out why), null);
            if (sp == null && why != null) mod.Log.Warning($"The picture {name} could not be loaded. {why}");
            return sp;
        }
    }

    /// <summary>
    /// The headers of TubeKit's converted files, read without Unity, for checks on any thread and in offline tests.
    /// </summary>
    public static class ImportFormats
    {
        /// <summary>A texture file's header.</summary>
        public sealed class TextureHeader
        {
            /// <summary>The width in pixels.</summary>
            public int Width { get; set; }

            /// <summary>The height in pixels.</summary>
            public int Height { get; set; }

            /// <summary>Unity's texture format number.</summary>
            public int Format { get; set; }

            /// <summary>The number of mip levels.</summary>
            public int Mips { get; set; }

            /// <summary>True for linear data (normal maps, packed maps), false for color.</summary>
            public bool Linear { get; set; }

            /// <summary>The length of the pixel data after the header.</summary>
            public int DataLength { get; set; }
        }

        /// <summary>The header of a texture file, or null with the reason when it is not one.</summary>
        /// <param name="file">The file's bytes.</param>
        /// <param name="why">Why it is not one, or null.</param>
        /// <returns>The header, or null when the bytes are not a texture file of TubeKit's format.</returns>
        public static TextureHeader ReadTextureHeader(byte[] file, out string why)
        {
            if (!ImportFiles.ReadTexture(file, out var h, out why)) return null;
            return new TextureHeader
            {
                Width = h.Width, Height = h.Height, Format = h.Format, Mips = h.Mips, Linear = h.Linear, DataLength = h.DataLength,
            };
        }
    }
}
