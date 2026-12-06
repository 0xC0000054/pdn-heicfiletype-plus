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

using HeicFileTypePlus.Decoding;
using HeicFileTypePlus.Exif;
using HeicFileTypePlus.Interop;
using PaintDotNet.Direct2D1;
using PaintDotNet.FileTypes;
using PaintDotNet.Imaging;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;

namespace HeicFileTypePlus
{
    internal static class HeicLoad
    {
        public static IFileTypeDocument Load(IPropertyBasedFileTypeLoadContext fileTypeLoadContext)
        {
            IFileTypeDocument? document = null;

            using (IImagingFactory imagingFactory = ImagingFactory.CreateRef())
            using (HeifFileIO fileIO = new(fileTypeLoadContext.Input, leaveOpen: true))
            using (SafeHeifContext context = HeicNative.CreateContext())
            {
                HeicNative.LoadFileIntoContext(context, fileIO);

                IFileTypeDocumentFactory factory = fileTypeLoadContext.Factory;

                HeifImageHandle? primaryImageHandle = null;
                IBitmap? decoderLayerBitmap = null;
                IBitmapSource? bitmapLayerSource = null;
                IColorContext? documentColorContext = null;

                try
                {
                    primaryImageHandle = HeicNative.GetPrimaryImage(context);
                    HeifColorSpace heifColorSpace = HeifColorSpace.Undefined;
                    HeifChroma heifChroma = HeifChroma.Undefined;

                    using (HeifImage image = primaryImageHandle.Decode(HeifColorSpace.Undefined, HeifChroma.Undefined))
                    {
                        decoderLayerBitmap = image.ColorSpace switch
                        {
                            HeifColorSpace.YCbCr => YCbCrImageDecoder.CopyFromHeifImage(imagingFactory, primaryImageHandle),
                            HeifColorSpace.Rgb => RgbImageDecoder.CopyFromHeifImage(imagingFactory, image),
                            HeifColorSpace.Monochrome => MonochromeImageDecoder.CopyFromHeifImage(imagingFactory, image),
                            _ => throw new FormatException("Unknown HEIF image color space."),
                        };
                        heifColorSpace = image.ColorSpace;
                        heifChroma = image.Chroma;
                    }

                    bool isHdrDocument = false;
                    float? contentMaxLuminanceNits = null;

                    CicpColorSpace? cicpColorSpace = primaryImageHandle.CicpColorSpace;

                    bool isHdrTransfer = primaryImageHandle.BitDepth > 8
                        && cicpColorSpace.HasValue
                        && cicpColorSpace.Value.TransferCharacteristics
                        is CicpTransferCharacteristics.SmpteSt2084PQ
                        or CicpTransferCharacteristics.AribStdB67Hlg
                        && cicpColorSpace.Value.CanColorTransformFrom;

                    if (isHdrTransfer)
                    {
                        CicpColorSpace cicp = cicpColorSpace!.Value;

                        // Decode the HDR (PQ/HLG) content to linear-light and keep it as an HDR document, instead of
                        // flattening it to SDR at load. The output is tagged with the linearized form of the gamut-
                        // appropriate working space (e.g. BT.2020 -> BT.2020 linear), and the document is flagged as
                        // HDR so Paint.NET tone-maps it when importing as or exporting to SDR.
                        using IColorContext recommendedColorContext = imagingFactory.CreateColorContext(cicp.RecommendedColorSpace);
                        documentColorContext = imagingFactory.TryCreateLinearizedColorContext(recommendedColorContext);
                        // If for some reason the color context can't be linearized (shouldn't be possible), fallback to scRGB.
                        documentColorContext ??= imagingFactory.CreateColorContext(CicpColorSpaces.ScRgb);

                        bitmapLayerSource = decoderLayerBitmap.CreateColorTransformer<ColorRgba128Float>(cicp, documentColorContext);
                        isHdrDocument = true;

                        float? maxCLL = primaryImageHandle.MaxContentLightLevel;

                        if (maxCLL.HasValue)
                        {
                            contentMaxLuminanceNits = maxCLL.Value;
                        }
                        else
                        {
                            double? masteringMaxNits = primaryImageHandle.MaxDisplayMasteringLuminance;

                            if (masteringMaxNits.HasValue)
                            {
                                contentMaxLuminanceNits = (float)masteringMaxNits.Value;
                            }
                            else
                            {
                                if (cicp.TransferCharacteristics == CicpTransferCharacteristics.AribStdB67Hlg)
                                {
                                    // HLG should always use 1000 instead of allowing PDN to auto-measure.
                                    contentMaxLuminanceNits = 1000;
                                }
                            }
                        }
                    }
                    else if (cicpColorSpace.HasValue
                        && cicpColorSpace.Value.CanCreateColorContext
                        && factory.SupportedPixelFormats.Contains(decoderLayerBitmap.PixelFormat))
                    {
                        // SDR CICP + CanCreateColorContext: the pixels are already in this color space, so just tag them
                        // with a matching color profile synthesized from the CICP code points.
                        documentColorContext = imagingFactory.CreateColorContext(cicpColorSpace.Value);
                        bitmapLayerSource = decoderLayerBitmap.CreateRef();
                    }
                    else if (cicpColorSpace.HasValue
                        && cicpColorSpace.Value.CanColorTransformFrom
                        && factory.SupportedPixelFormats.Contains(decoderLayerBitmap.PixelFormat))
                    {
                        // SDR CICP + CanColorTransformFrom: the pixels need to be transformed to a color space that is ICC compatible.
                        // This shouldn't happen in practice, but I'm including this for robustness.
                        documentColorContext = imagingFactory.CreateColorContext(cicpColorSpace.Value.RecommendedColorSpace);
                        bitmapLayerSource = decoderLayerBitmap.CreateColorTransformer(cicpColorSpace.Value, documentColorContext, decoderLayerBitmap.PixelFormat);
                    }
                    else if (factory.SupportedPixelFormats.Contains(decoderLayerBitmap.PixelFormat))
                    {
                        // Gray, an embedded ICC profile, or an untagged image: use whatever
                        // color context the decoder produced.

                        if (primaryImageHandle.ColorProfileType == ImageHandleColorProfileType.Icc)
                        {
                            byte[]? iccProfile = primaryImageHandle.GetIccProfile();

                            if (iccProfile != null)
                            {
                                documentColorContext = ColorContextUtil.TryCreateFromRgbProfile(iccProfile, imagingFactory);
                            }
                        }

                        // Fall back to SRGB if we don't have a supported ICC profile.
                        documentColorContext ??= imagingFactory.CreateColorContext(KnownColorSpace.Srgb);
                        bitmapLayerSource = decoderLayerBitmap.CreateRef();
                    }
                    else
                    {
                        if (cicpColorSpace.HasValue)
                        {
                            throw new FormatException($"Unsupported format: {heifColorSpace}, {heifChroma}, CICP: {cicpColorSpace.Value}");
                        }
                        else
                        {
                            throw new FormatException($"Unsupported format: {heifColorSpace}, {heifChroma}");
                        }
                    }

                    document = factory.CreateDocument(bitmapLayerSource.Size, bitmapLayerSource.PixelFormat);
                    document.SetColorContext(documentColorContext);

                    byte[]? exifData = primaryImageHandle.GetExif();

                    if (exifData != null)
                    {
                        ExifValueCollection? metadataEntries = TryParseExifData(exifData);

                        if (metadataEntries != null)
                        {
                            metadataEntries.Remove(ExifPropertyKeys.Image.InterColorProfile.Path);
                            // The HEIF specification states that the EXIF orientation tag is only
                            // informational and should not be used to rotate the image.
                            // See https://github.com/strukturag/libheif/issues/227#issuecomment-642165942
                            metadataEntries.Remove(ExifPropertyKeys.Image.Orientation.Path);

                            using (IFileTypeExifMetadataTransaction exifTx = document.Metadata.Exif.CreateTransaction())
                            {
                                exifTx.SetItems(metadataEntries);
                            }
                        }
                    }

                    byte[]? xmpData = primaryImageHandle.GetXmp();

                    if (xmpData != null)
                    {
                        XmpPacket? packet = XmpPacket.TryParse(xmpData);

                        if (packet != null)
                        {
                            using (IFileTypeXmpMetadataTransaction xmpTx = document.Metadata.Xmp.CreateTransaction())
                            {
                                xmpTx.XmpPacket = packet;
                            }
                        }
                    }

                    if (isHdrDocument)
                    {
                        using (var hdrTx = document.Metadata.Hdr.CreateTransaction())
                        {
                            hdrTx.IsHdrDocument = true;
                            hdrTx.ContentMaxLuminanceNits = contentMaxLuminanceNits;
                        }
                    }

                    using (IFileTypeBitmapLayer bitmapLayer = document.CreateBitmapLayer())
                    {
                        document.Layers.Add(bitmapLayer);

                        using (IFileTypeBitmapSink bitmapLayerSink = bitmapLayer.GetBitmap())
                        {
                            bitmapLayerSink.WriteSource(bitmapLayerSource);
                        }
                    }
                }
                finally
                {
                    primaryImageHandle?.Dispose();
                    decoderLayerBitmap?.Dispose();
                    bitmapLayerSource?.Dispose();
                    documentColorContext?.Dispose();
                }
            }

            return document;
        }

        private static ExifValueCollection? TryParseExifData(byte[] exifData)
        {
            if (exifData is null)
            {
                return null;
            }

            ExifValueCollection? metadataEntries = null;

            // The EXIF data block has a header that indicates the number of bytes
            // that come before the start of the TIFF header.
            // See ISO/IEC 23008-12:2017 section A.2.1.

            if (TryReadInt32BigEndian(exifData, out int tiffStartOffset))
            {
                int startIndex = 4;
                if (tiffStartOffset > 0)
                {
                    startIndex += tiffStartOffset;
                }

                int dataLength = exifData.Length - startIndex;

                if (dataLength > 0)
                {
                    using (MemoryStream stream = new(exifData, startIndex, dataLength))
                    {
                        metadataEntries = ExifParser.Parse(stream);
                    }
                }
            }

            return metadataEntries;

            static bool TryReadInt32BigEndian(ReadOnlySpan<byte> bytes, out int value)
            {
                value = 0;

                if (bytes.Length <= sizeof(int))
                {
                    return false;
                }

                value = BinaryPrimitives.ReadInt32BigEndian(bytes);
                return true;
            }
        }
    }
}
