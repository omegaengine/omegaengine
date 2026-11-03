/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.IO;
using FontStashSharp.Interfaces;
using FontStashSharp.Rasterizers.StbTrueTypeSharp;

namespace OmegaGUI.Render;

/// <summary>
/// Makes FontStashSharp rasterize the glyphs of an installed font using GDI.
/// </summary>
/// <remarks>
/// FontStashSharp's own rasterizer ignores hinting, so the stems of small glyphs end up between pixels and look blurry.
/// GDI's hinted glyphs are aligned to the pixel grid and match the advance widths from <see cref="SystemFontData.GetCharWidths"/>.
/// </remarks>
/// <param name="faceName">The name of the font family, e.g. <c>Arial</c>.</param>
/// <param name="weight">The weight of the font.</param>
internal sealed class HintedFontLoader(string faceName, FontWeight weight) : IFontLoader
{
    private readonly StbTrueTypeSharpLoader _loader = new(new StbTrueTypeSharpSettings());

    public IFontSource Load(byte[] data) => new Source(_loader.Load(data), faceName, weight);

    /// <summary>
    /// Replaces the glyph shapes of another font source. Falls back to it for glyphs GDI can not rasterize.
    /// </summary>
    private sealed class Source(IFontSource inner, string faceName, FontWeight weight) : IFontSource
    {
        private HintedGlyph? GetGlyph(int glyphId, float fontSize)
        {
            try
            {
                return SystemFontData.GetGlyph(faceName, weight, (int)MathF.Round(fontSize), glyphId);
            }
            #region Error handling
            catch (IOException)
            {
                return null;
            }
            #endregion
        }

        public void GetGlyphMetrics(int glyphId, float fontSize, out int advance, out int x0, out int y0, out int x1, out int y1)
        {
            if (GetGlyph(glyphId, fontSize) is {} glyph)
            {
                advance = glyph.Advance;
                x0 = glyph.Bounds.Left;
                y0 = glyph.Bounds.Top;
                x1 = glyph.Bounds.Right;
                y1 = glyph.Bounds.Bottom;
            }
            else inner.GetGlyphMetrics(glyphId, fontSize, out advance, out x0, out y0, out x1, out y1);
        }

        public void RasterizeGlyphBitmap(int glyphId, float fontSize, byte[] buffer, int startIndex, int outWidth, int outHeight, int outStride)
        {
            if (GetGlyph(glyphId, fontSize) is {} glyph)
            {
                int width = Math.Min(outWidth, glyph.Bounds.Width), height = Math.Min(outHeight, glyph.Bounds.Height);
                for (int y = 0; y < height; y++)
                    Array.Copy(glyph.Coverage, y * glyph.Bounds.Width, buffer, startIndex + y * outStride, width);
            }
            else inner.RasterizeGlyphBitmap(glyphId, fontSize, buffer, startIndex, outWidth, outHeight, outStride);
        }

        public void GetMetricsForSize(float fontSize, out int ascent, out int descent, out int lineHeight)
            => inner.GetMetricsForSize(fontSize, out ascent, out descent, out lineHeight);

        public int? GetGlyphId(int codepoint) => inner.GetGlyphId(codepoint);

        public int GetGlyphKernAdvance(int previousGlyphId, int glyphId, float fontSize)
            => inner.GetGlyphKernAdvance(previousGlyphId, glyphId, fontSize);

        public void Dispose() => inner.Dispose();
    }
}