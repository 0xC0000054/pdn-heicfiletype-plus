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

using HeicFileTypePlus.Exif;
using HeicFileTypePlus.Interop;
using PaintDotNet;
using PaintDotNet.FileTypes;
using PaintDotNet.Imaging;
using PaintDotNet.Rendering;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HeicFileTypePlus
{
    internal static class HeicSave
    {
        // The libheif x265 encoder cannot encode images
        // with dimensions that are smaller than this value.
        private const int MinimumEncodeSize = 64;

        public static void Save(
            IReadOnlyFileTypeDocument input,
            Stream output,
            int quality,
            bool lossless,
            YUVChromaSubsampling chromaSubsampling,
            EncoderPreset preset,
            EncoderTuning tuning,
            int tuIntraDepth,
            ProgressEventHandler progressEventHandler)
        {
            if (input.Size.Width < MinimumEncodeSize || input.Size.Height < MinimumEncodeSize)
            {
                throw new FormatException($"The image must be at least { MinimumEncodeSize }x{ MinimumEncodeSize } pixels.");
            }

            // TODO: support more pixel formats
            using IFileTypeCompositeBitmap<ColorBgra32> compositeBitmap = input.GetCompositeBitmap<ColorBgra32>();
            using IFileTypeBitmapLock<ColorBgra32> compositeLock = compositeBitmap.Lock();

            EncoderMetadata metadata = CreateEncoderMetadata(input);

            // Images that have a non-sRGB ICC profile will not be automatically converted to gray scale.
            bool grayscale = metadata.iccProfile.IsEmpty && IsGrayscaleImage(compositeLock);

            EncoderOptions options = new()
            {
                quality = quality,
                // YUV 4:0:0 is always used for gray-scale images because it
                // produces the smallest file size with no quality loss.
                yuvFormat = grayscale ? YUVChromaSubsampling.Subsampling400 : chromaSubsampling,
                preset = preset,
                tuning = tuning,
                tuIntraDepth = tuIntraDepth,
                lossless = lossless,
            };

            // Use BT.709 with sRGB transfer characteristics as the default.
            CicpColorSpace colorData = new(CicpColorPrimaries.Bt709,
                                           CicpTransferCharacteristics.Srgb,
                                           CicpMatrixCoefficients.Bt709,
                                           CicpVideoFullRangeFlag.Full);

            if (quality == 100 && !grayscale)
            {
                // The Identity matrix coefficient places the RGB values into the YUV planes without any conversion.
                // This reduces the compression efficiency, but allows for fully lossless encoding.

                options.yuvFormat = YUVChromaSubsampling.IdentityMatrix;
                colorData = new(CicpColorPrimaries.Bt709,
                                CicpTransferCharacteristics.Srgb,
                                CicpMatrixCoefficients.Identity,
                                CicpVideoFullRangeFlag.Full);
            }

            HeifColorSpace colorSpace = HeifColorSpace.Rgb;
            HeifChroma chroma = HeifChroma.Yuv444;

            if (grayscale)
            {
                colorSpace = HeifColorSpace.Monochrome;
                chroma = HeifChroma.Planar;
            }

            bool hasAlphaChannel = HasTransparency(compositeLock);

            progressEventHandler?.Invoke(null, new ProgressEventArgs(ProgressStep.BeforeImageConversion));

            using (SafeHeifContext context = HeicNative.CreateContext())
            using (HeifFileIO fileIO = new(output, leaveOpen: true))
            using (HeifImage image = new(colorSpace,
                                         chroma,
                                         compositeBitmap.Size.Width,
                                         compositeBitmap.Size.Height,
                                         bitDepth: 8,
                                         hasAlphaChannel,
                                         isAlphaChannelPremultiplied: false))
            {
                if (grayscale)
                {
                    if (hasAlphaChannel)
                    {
                        WriteGrayscaleAlphaToHeifImage(compositeLock, image);
                    }
                    else
                    {
                        WriteGrayscaleToHeifImage(compositeLock, image);
                    }
                }
                else
                {
                    if (hasAlphaChannel)
                    {
                        WriteRgbaToHeifImage(compositeLock, image);
                    }
                    else
                    {
                        WriteRgbToHeifImage(compositeLock, image);
                    }
                }

                HeicNative.SetHeifImageColorInfo(image, metadata.iccProfile, colorData);

                progressEventHandler?.Invoke(null, new ProgressEventArgs(ProgressStep.BeforeCompression));

                using (SafeHeifImageHandle encodedImageHandle = HeicNative.EncodeHeifImage(context, image, options))
                {
                    progressEventHandler?.Invoke(null, new ProgressEventArgs(ProgressStep.AfterCompression));

                    HeicNative.SetEncodedImageMetadata(context, encodedImageHandle, MetadataType.Exif, metadata.exif);
                    HeicNative.SetEncodedImageMetadata(context, encodedImageHandle, MetadataType.Xmp, metadata.xmp);
                    HeicNative.WriteEncodedImage(context, fileIO);

                    progressEventHandler?.Invoke(null, new ProgressEventArgs(ProgressStep.AfterFileWrite));
                }                
            }
        }

        private static EncoderMetadata CreateEncoderMetadata(IReadOnlyFileTypeDocument doc)
        {
            byte[]? iccProfileBytes = null;
            byte[]? exifBytes = null;
            byte[]? xmpBytes = null;

            Exif.ExifColorSpace exifColorSpace = Exif.ExifColorSpace.Srgb;

            // We do not set an ICC profile for sRGB images as HEIF can signal that
            // using its built-in color space encoding, and sRGB is the default for
            // images without an ICC profile.
            using IColorContext colorContext = doc.GetColorContext();
            if (colorContext.Type != ColorContextType.ExifColorSpace
                || colorContext.ExifColorSpace != PaintDotNet.Imaging.ExifColorSpace.Srgb)
            {
                iccProfileBytes = colorContext.GetProfileBytes().ToArray();

                if (iccProfileBytes.Length > 0)
                {
                    exifColorSpace = Exif.ExifColorSpace.Uncalibrated;
                }
            }

            IReadOnlyFileTypeDocumentMetadata metadata = doc.Metadata; 
            Dictionary<ExifPropertyPath, ExifValue>? exifMetadata = GetExifMetadataFromDocument(metadata.Exif);

            if (exifMetadata != null)
            {
                exifMetadata.Remove(ExifPropertyKeys.Image.InterColorProfile.Path);

                if (iccProfileBytes != null)
                {
                    // Remove the InteroperabilityIndex and related tags, these tags should
                    // not be written if the image has an ICC color profile.
                    exifMetadata.Remove(ExifPropertyKeys.Interop.InteroperabilityIndex.Path);
                    exifMetadata.Remove(ExifPropertyKeys.Interop.InteroperabilityVersion.Path);
                }

                exifBytes = new ExifWriter(doc.Size, exifMetadata, exifColorSpace).CreateExifBlob();
            }

            XmpPacket? xmpPacket = metadata.Xmp.XmpPacket;
            if (xmpPacket != null)
            {
                string packetAsString = xmpPacket.ToString(XmpPacketWrapperType.ReadOnly);

                xmpBytes = System.Text.Encoding.UTF8.GetBytes(packetAsString);
            }

            return new EncoderMetadata(iccProfileBytes, exifBytes, xmpBytes);
        }

        private static Dictionary<ExifPropertyPath, ExifValue>? GetExifMetadataFromDocument(IReadOnlyFileTypeExifMetadata metadata)
        {
            Dictionary<ExifPropertyPath, ExifValue>? items = null;

            IEnumerable<ExifPropertyItem> exifProperties = metadata.Items;

            if (exifProperties.Any())
            {
                items = [];

                foreach (ExifPropertyItem property in exifProperties)
                {
                    items.TryAdd(property.Path, property.Value);
                }
            }

            return items;
        }

        private static unsafe bool HasTransparency(IFileTypeBitmapLock<ColorBgra32> bitmapLock)
        {
            RegionPtr<ColorBgra32> regionPtr = bitmapLock.AsRegionPtr();

            for (int y = 0; y < regionPtr.Height; y++)
            {
                RegionRowPtr<ColorBgra32> row = regionPtr.Rows[y];
                ColorBgra32* ptr = row.Ptr;
                ColorBgra32* ptrEnd = row.EndPtr;

                while (ptr < ptrEnd)
                {
                    if (ptr->A < 255)
                    {
                        return true;
                    }

                    ptr++;
                }
            }

            return false;
        }

        private static unsafe bool IsGrayscaleImage(IFileTypeBitmapLock<ColorBgra32> bitmapLock)
        {
            RegionPtr<ColorBgra32> regionPtr = bitmapLock.AsRegionPtr();

            for (int y = 0; y < regionPtr.Height; y++)
            {
                RegionRowPtr<ColorBgra32> row = regionPtr.Rows[y];
                ColorBgra32* ptr = row.Ptr;
                ColorBgra32* ptrEnd = row.EndPtr;

                while (ptr < ptrEnd)
                {
                    if (!(ptr->R == ptr->G && ptr->G == ptr->B))
                    {
                        return false;
                    }

                    ptr++;
                }
            }

            return true;
        }

        private static void WriteGrayscaleToHeifImage(IFileTypeBitmapLock<ColorBgra32> bitmapLock, HeifImage heifImage)
        {
            HeifImageChannel grayChannel = heifImage.GetChannel(HeifChannel.Y);

            // Extract the blue color channel, for a grayscale image it doesn't matter which color channel we read.
            PixelKernels.ExtractChannel(grayChannel.AsRegionPtr<byte>(), bitmapLock.AsRegionPtr(), 0);
        }

        private static void WriteGrayscaleAlphaToHeifImage(IFileTypeBitmapLock<ColorBgra32> bitmapLock, HeifImage heifImage)
        {
            HeifImageChannel grayChannel = heifImage.GetChannel(HeifChannel.Y);
            HeifImageChannel alphaChannel = heifImage.GetChannel(HeifChannel.Alpha);

            RegionPtr<ColorBgra32> sourceRegion = bitmapLock.AsRegionPtr();
            RegionPtr<byte> grayRegion = grayChannel.AsRegionPtr<byte>();
            RegionPtr<byte> alphaRegion = alphaChannel.AsRegionPtr<byte>();

            for (int y = 0; y < sourceRegion.Height; y++)
            {
                RegionRowPtr<ColorBgra32> sourceRow = sourceRegion.Rows[y];
                RegionRowPtr<byte> grayDestRow = grayRegion.Rows[y];
                RegionRowPtr<byte> alphaDestRow = alphaRegion.Rows[y];

                for (int x = 0; x < sourceRow.Width; x++)
                {
                    ColorBgra32 source = sourceRow[x];

                    grayDestRow[x] = source.B;
                    alphaDestRow[x] = source.A;
                }
            }
        }

        private static void WriteRgbToHeifImage(IFileTypeBitmapLock<ColorBgra32> bitmapLock, HeifImage heifImage)
        {
            HeifImageChannel redChannel = heifImage.GetChannel(HeifChannel.R);
            HeifImageChannel greenChannel = heifImage.GetChannel(HeifChannel.G);
            HeifImageChannel blueChannel = heifImage.GetChannel(HeifChannel.B);

            RegionPtr<ColorBgra32> sourceRegion = bitmapLock.AsRegionPtr();
            RegionPtr<byte> redRegion = redChannel.AsRegionPtr<byte>();
            RegionPtr<byte> greenRegion = greenChannel.AsRegionPtr<byte>();
            RegionPtr<byte> blueRegion = blueChannel.AsRegionPtr<byte>();

            for (int y = 0; y < sourceRegion.Height; y++)
            {
                RegionRowPtr<ColorBgra32> sourceRow = sourceRegion.Rows[y];
                RegionRowPtr<byte> redDestRow = redRegion.Rows[y];
                RegionRowPtr<byte> greenDestRow = greenRegion.Rows[y];
                RegionRowPtr<byte> blueDestRow = blueRegion.Rows[y];

                for (int x = 0; x < sourceRow.Width; x++)
                {
                    ColorBgra32 source = sourceRow[x];

                    redDestRow[x] = source.R;
                    greenDestRow[x] = source.G;
                    blueDestRow[x] = source.B;
                }
            }
        }

        private static void WriteRgbaToHeifImage(IFileTypeBitmapLock<ColorBgra32> bitmapLock, HeifImage heifImage)
        {
            HeifImageChannel redChannel = heifImage.GetChannel(HeifChannel.R);
            HeifImageChannel greenChannel = heifImage.GetChannel(HeifChannel.G);
            HeifImageChannel blueChannel = heifImage.GetChannel(HeifChannel.B);
            HeifImageChannel alphaChannel = heifImage.GetChannel(HeifChannel.Alpha);

            RegionPtr<ColorBgra32> sourceRegion = bitmapLock.AsRegionPtr();
            RegionPtr<byte> redRegion = redChannel.AsRegionPtr<byte>();
            RegionPtr<byte> greenRegion = greenChannel.AsRegionPtr<byte>();
            RegionPtr<byte> blueRegion = blueChannel.AsRegionPtr<byte>();
            RegionPtr<byte> alphaRegion = alphaChannel.AsRegionPtr<byte>();

            for (int y = 0; y < sourceRegion.Height; y++)
            {
                RegionRowPtr<ColorBgra32> sourceRow = sourceRegion.Rows[y];
                RegionRowPtr<byte> redDestRow = redRegion.Rows[y];
                RegionRowPtr<byte> greenDestRow = greenRegion.Rows[y];
                RegionRowPtr<byte> blueDestRow = blueRegion.Rows[y];
                RegionRowPtr<byte> alphaDestRow = alphaRegion.Rows[y];

                for (int x = 0; x < sourceRow.Width; x++)
                {
                    ColorBgra32 source = sourceRow[x];

                    redDestRow[x] = source.R;
                    greenDestRow[x] = source.G;
                    blueDestRow[x] = source.B;
                    alphaDestRow[x] = source.A;
                }
            }
        }

        private static class ProgressStep
        {
            public const double BeforeImageConversion = 25.0;
            public const double BeforeCompression = 50.0;
            public const double AfterCompression = 75.0;
            public const double AfterFileWrite = 100.0;
        }
    }
}
