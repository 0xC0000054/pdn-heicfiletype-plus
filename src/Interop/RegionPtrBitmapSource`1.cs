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
using PaintDotNet.Rendering;

namespace HeicFileTypePlus.Interop
{
    // Wraps an IBitmapSource around a RegionPtr. Note that this is inherently unsafe: this type
    // does not and cannot guarantee that the memory backed by the RegionPtr remains valid for
    // as long as the IBitmapSource is in use. It is the caller's responsibility to ensure that
    // the RegionPtr's backing store stays alive and is not freed or reused for the entire
    // lifetime of the IBitmapSource. In the context of a Paint.NET FileType plugin, this
    // requirement is typically satisfied by only using the IBitmapSource within the lifetime of
    // the corresponding Save or Load operation.
    internal sealed class RegionPtrBitmapSource<TPixel>
        : BitmapSourceBase<TPixel>
          where TPixel : unmanaged, INaturalPixelInfo
    {
        private readonly RegionPtr<TPixel> region;

        public RegionPtrBitmapSource(RegionPtr<TPixel> region)
            : base(region.Size)
        {
            this.region = region;
        }

        protected override void OnCopyPixels(RegionPtr<TPixel> dst, Point2Int32 srcOffset)
        {
            this.region.Slice(srcOffset, dst.Size).CopyTo(dst);
        }
    }
}
