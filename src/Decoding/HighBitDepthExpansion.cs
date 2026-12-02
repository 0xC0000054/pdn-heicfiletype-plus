// This file is part of pdn-heicfiletype-plus, a libheif-based HEIC
// FileType plugin for Paint.NET.
//
// Copyright (C) 2020, 2021, 2022, 2024, 2025, 2026 Nicholas Hayes
//
// pdn-heicfiletype-plus is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// pdn-heicfiletype-plus is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using PaintDotNet;
using PaintDotNet.Imaging;
using System;

namespace HeicFileTypePlus.Decoding
{
    internal sealed class HighBitDepthExpansion
    {
        private readonly int maxValue;
        private readonly ushort[] lookupTable;

        public HighBitDepthExpansion(int bitDepth)
        {
            if (bitDepth != 10 && bitDepth != 12 && bitDepth != 16)
            {
                throw new FormatException($"Unsupported HEIF image bit depth: {bitDepth}.");
            }

            int count = 1 << bitDepth;
            this.maxValue = count - 1;

            this.lookupTable = new ushort[count];

            // Reciprocal multiplication is used to avoid having to repeatedly divide
            // by the max value.
            float depthRangeToFloatMultiplier = 1f / this.maxValue;
            const float floatToFullRangeMultiplier = ushort.MaxValue;

            for (int i = 0; i < count; i++)
            {
                // Expand the (possibly) limited range value to the full 16-bit integer range.
                // Most high bit depth HEIF images use 10-bit or 12-bit.
                //
                // First we convert the limited range value to a float in the range of 0.0-1.0.
                // Then we map that float value to the 16-bit integer range.

                float depthRangeFloatNormalized = i * depthRangeToFloatMultiplier;

                this.lookupTable[i] = (ushort)(depthRangeFloatNormalized * floatToFullRangeMultiplier);
            }
        }

        public unsafe void ExpandRgb(IBitmap<ColorRgb48> bitmap)
        {
            using (IBitmapLock<ColorRgb48> bitmapLock = bitmap.Lock(BitmapLockOptions.ReadWrite))
            {
                RegionPtr<ColorRgb48> region = bitmapLock.AsRegionPtr();

                for (int y = 0; y < region.Height; y++)
                {
                    RegionRowPtr<ColorRgb48> row = region.Rows[y];

                    ColorRgb48* ptr = row.Ptr;
                    ColorRgb48* endPtr = row.EndPtr;

                    while (ptr < endPtr)
                    {
                        ptr->R = GetExpandedValue(ptr->R);
                        ptr->G = GetExpandedValue(ptr->G);
                        ptr->B = GetExpandedValue(ptr->B);

                        ptr++;
                    }
                }
            }
        }

        public unsafe void ExpandRgba(IBitmap<ColorRgba64> bitmap)
        {
            using (IBitmapLock<ColorRgba64> bitmapLock = bitmap.Lock(BitmapLockOptions.ReadWrite))
            {
                RegionPtr<ColorRgba64> region = bitmapLock.AsRegionPtr();

                for (int y = 0; y < region.Height; y++)
                {
                    RegionRowPtr<ColorRgba64> row = region.Rows[y];

                    ColorRgba64* ptr = row.Ptr;
                    ColorRgba64* endPtr = row.EndPtr;

                    while (ptr < endPtr)
                    {
                        ptr->R = GetExpandedValue(ptr->R);
                        ptr->G = GetExpandedValue(ptr->G);
                        ptr->B = GetExpandedValue(ptr->B);
                        ptr->A = GetExpandedValue(ptr->A);

                        ptr++;
                    }
                }
            }
        }

        private ushort GetExpandedValue(ushort limitedRangeValue)
        {
            int clampedValue = limitedRangeValue & this.maxValue;

            return this.lookupTable[clampedValue];
        }
    }
}
