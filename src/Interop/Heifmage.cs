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
using System;

namespace HeicFileTypePlus.Interop
{
    internal sealed class HeifImage : Disposable
    {
        private readonly SafeHeifImage image;

        public HeifImage(IHeifImageHandle imageHandle, SafeHeifImage image, HeifImageInfo info)
        {
            this.image = image ?? throw new ArgumentNullException(nameof(image));
            this.ColorSpace = info.colorSpace;
            this.Chroma = info.chroma;
            this.Width = info.width;
            this.Height = info.height;
            this.BitDepth = imageHandle.BitDepth;
            this.HasAlphaChannel = imageHandle.HasAlphaChannel;
            this.IsAlphaChannelPremultiplied = imageHandle.IsAlphaChannelPremultiplied;
        }

        public HeifImage(HeifColorSpace colorSpace,
                         HeifChroma chroma,
                         int width,
                         int height,
                         int bitDepth,
                         bool hasAlphaChannel,
                         bool isAlphaChannelPremultiplied)
        {
            this.ColorSpace = colorSpace;
            this.Chroma = chroma;
            this.Width = width;
            this.Height = height;
            this.BitDepth = bitDepth;
            this.HasAlphaChannel = hasAlphaChannel;
            this.IsAlphaChannelPremultiplied = isAlphaChannelPremultiplied;
            this.image = HeicNative.CreateImage(colorSpace,
                                                chroma,
                                                width,
                                                height,
                                                bitDepth,
                                                hasAlphaChannel,
                                                isAlphaChannelPremultiplied);
        }

        public HeifColorSpace ColorSpace { get; }

        public HeifChroma Chroma { get; }

        public int Width { get; }

        public int Height { get; }

        public int BitDepth { get; }

        public bool HasAlphaChannel { get; }

        public bool IsAlphaChannelPremultiplied { get; }

        public SafeHeifImage SafeHeifImage
        {
            get
            {
                ObjectDisposedException.ThrowIf(this.IsDisposed, this);

                return this.image;
            }
        }

        public unsafe HeifImageChannel GetChannel(HeifChannel channel)
        {
            byte* scan0 = HeicNative.GetHeifImageChannel(this.image, channel, out int stride);

            if (scan0 == null)
            {
                throw new FormatException($"The {channel} channel does not exist in the image.");
            }

            return new(scan0, stride, this.Width, this.Height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.image.Dispose();
            }

            base.Dispose(disposing);
        }

    }
}
