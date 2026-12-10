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

using System;
using System.Runtime.InteropServices;

namespace HeicFileTypePlus.Interop
{
    internal static class HeicIO_x64
    {
        private const string DllName = "HeicFileTypePlusIO_x64.dll";

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern SafeHeifContextX64 CreateContext();

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool DeleteContext(IntPtr context);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool DeleteImageHandle(IntPtr handle);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool DeleteImage(IntPtr handle);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status LoadFileIntoContext(
            SafeHeifContext context,
            SafeHandle callbacks,
            [MarshalAs(UnmanagedType.FunctionPtr)] HeicErrorDetailsCopy copyErrorDetails);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetPrimaryImage(SafeHeifContext context,
                                                      out SafeHeifImageHandleX64 primaryImageHandle,
                                                      [In, Out] ImageHandleInfo info,
                                                      [MarshalAs(UnmanagedType.FunctionPtr)] HeicErrorDetailsCopy copyErrorDetails);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status DecodeImage(SafeHeifImageHandle imageHandle,
                                                  HeifColorSpace colorSpace,
                                                  HeifChroma chroma,
                                                  out SafeHeifImageX64 outImage,
                                                  [In, Out] HeifImageInfo info);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern unsafe byte* GetHeifImageChannel(SafeHeifImage image, HeifChannel channel, out int stride);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetICCProfileSize(SafeHeifImageHandle imageHandle, out nuint size);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetICCProfile(SafeHeifImageHandle imageHandle, byte[] buffer, nuint bufferSize);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetCICPColorData(SafeHeifImageHandle imageHandle,
                                                       out NativeCicp cicp);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetMaxContentLightLevel(SafeHeifImageHandle imageHandle, out ushort maxContentLightLevel);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetMaxDisplayMasteringLuminance(SafeHeifImageHandle imageHandle,
                                                                      out double maxDisplayMasteringLuminance);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetMetadataId(SafeHeifImageHandle imageHandle, MetadataType type, out uint id);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetMetadataSize(SafeHeifImageHandle imageHandle, uint id, out nuint size);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status GetMetadata(SafeHeifImageHandle imageHandle, uint id, byte[] buffer, nuint bufferSize);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status CreateHeifImage(HeifColorSpace colorSpace,
                                                      HeifChroma chroma,
                                                      int width,
                                                      int height,
                                                      int bitDepth,
                                                      [MarshalAs(UnmanagedType.U1)] bool hasAlphaChannel,
                                                      [MarshalAs(UnmanagedType.U1)] bool isAlphaChannelPremultiplied,
                                                      out SafeHeifImageX64 image);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static unsafe extern Status SetHeifImageColorInfo(SafeHeifImage image, byte* iccProfile, nuint iccProfileSize, in NativeCicp cicp);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status EncodeHeifImage(SafeHeifContext context,
                                                      SafeHeifImage image,
                                                      EncoderOptions options,
                                                      out SafeHeifImageHandleX64 encodedImageHandle);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static unsafe extern Status SetEncodedImageMetadata(SafeHeifContext context,
                                                                     SafeHeifImageHandle imageHandle,
                                                                     MetadataType type,
                                                                     byte* buffer,
                                                                     int bufferSize);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern Status WriteEncodedImage(SafeHeifContext context, SafeHandle callbacks);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern unsafe nuint GetLibDe265VersionString(byte* buffer, nuint length);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern unsafe nuint GetLibHeifVersionString(byte* buffer, nuint length);

        [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
        internal static extern unsafe nuint GetX265VersionString(byte* buffer, nuint length);
    }
}
