using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace SodExtender
{
    /// <summary>The Preview.png of each mod, made small and square. One picture per frame: a big one takes several ms.</summary>
    internal static class ModLogos
    {
        private const int Size = 220;
        private const long MaxBytes = 16 * 1024 * 1024;
        private static readonly Dictionary<string, Texture2D> _ready = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<(string File, RawImage Target)> _queue = new();

        /// <summary>False: the mod has no picture, show a letter.</summary>
        internal static bool Show(string directory, RawImage target)
        {
            var file = directory == null ? null : Path.Combine(directory, "Preview.png");
            if (file == null) return false;
            if (_ready.TryGetValue(file, out var known))
            {
                if (known == null) return false;
                Put(target, known);
                return true;
            }
            var info = new FileInfo(file);
            if (!info.Exists || info.Length > MaxBytes) return false;
            _queue.Enqueue((file, target));
            return true;
        }

        internal static void Tick()
        {
            if (_queue.Count == 0) return;
            var (file, target) = _queue.Dequeue();
            if (target == null) return; // the page is closed
            if (!_ready.TryGetValue(file, out var small))
            {
                try { small = Load(file); }
                catch (Exception ex) { Extender.LogWarning($"No logo from {file}: {ex.Message}"); }
                _ready[file] = small;
            }
            if (small != null) Put(target, small);
        }

        private static void Put(RawImage target, Texture2D picture)
        {
            target.texture = picture;
            target.color = Color.white;
        }

        private static Texture2D Load(string file)
        {
            var big = new Texture2D(2, 2, TextureFormat.RGBA32, true); // with mipmaps, or the small copy flickers
            RenderTexture target = null;
            var before = RenderTexture.active;
            try
            {
                if (!ImageConversion.LoadImage(big, File.ReadAllBytes(file))) throw new InvalidDataException("not a picture");
                big.filterMode = FilterMode.Trilinear;
                target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                float side = Mathf.Min(big.width, big.height);
                var scale = new Vector2(side / big.width, side / big.height);
                Graphics.Blit(big, target, scale, (Vector2.one - scale) / 2f);
                RenderTexture.active = target;
                var small = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                small.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                small.Apply(false, true);
                return small;
            }
            finally
            {
                RenderTexture.active = before;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(big);
            }
        }
    }
}
