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

using System.Runtime.InteropServices.Marshalling;

namespace HeicFileTypePlus.Interop
{
    internal sealed partial class EncoderOptions
    {
        [CustomMarshaller(typeof(EncoderOptions), MarshalMode.ManagedToUnmanagedIn, typeof(Marshaller))]
        internal static class Marshaller
        {
            // This must be kept in sync with EncoderOptions in HeicFileTypePlusIO.h
            internal struct NativeEncoderOptions
            {
                public int quality;
                public YUVChromaSubsampling yuvFormat;
                public EncoderPreset preset;
                public EncoderTuning tuning;
                public int tuIntraDepth;
                public byte lossless;
            }

            public static NativeEncoderOptions ConvertToUnmanaged(EncoderOptions managed)
            {
                return new()
                {
                    quality = managed.quality,
                    yuvFormat = managed.yuvFormat,
                    preset = managed.preset,
                    tuning = managed.tuning,
                    tuIntraDepth = managed.tuIntraDepth,
                    lossless = (byte)(managed.lossless ? 1 : 0)
                };
            }
        }
    }
}
