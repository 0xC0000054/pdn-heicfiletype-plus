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

using HeicFileTypePlus.Interop;
using PaintDotNet;
using PaintDotNet.Imaging;
using System;

namespace HeicFileTypePlus.Decoding
{
    internal static class MonochromeImageDecoder
    {
        public static IBitmap CopyFromHeifImage(
            IImagingFactory factory,
            HeifImage heifImage)
        {
            int bitDepth = heifImage.BitDepth;
            bool hasAlpha = heifImage.HasAlphaChannel;
            bool isAlphaPremultiplied = heifImage.IsAlphaChannelPremultiplied;

            IBitmap bitmap;

            if (bitDepth == 8)
            {
                if (hasAlpha)
                {
                    if (isAlphaPremultiplied)
                    {
                        bitmap = CopyGrayAlphaToRgbaBitmap<ColorGray8, ColorGray8, ColorPrgba32>(factory, heifImage);
                    }
                    else
                    {
                        bitmap = CopyGrayAlphaToRgbaBitmap<ColorGray8, ColorGray8, ColorRgba32>(factory, heifImage);
                    }
                }
                else
                {
                    bitmap = CopyGrayToRgbBitmap<ColorGray8, ColorRgb24>(heifImage);
                }
            }
            else
            {
                if (bitDepth != 10 && bitDepth != 12 && bitDepth != 16)
                {
                    throw new FormatException($"Unsupported HEIF image bit depth: {bitDepth}.");
                }

                HighBitDepthExpansion highBitDepthExpansion = new(bitDepth);

                if (hasAlpha)
                {
                    if (isAlphaPremultiplied)
                    {
                        bitmap = CopyGrayAlphaToRgbaBitmap<ColorGray16, ColorGray16, ColorPrgba64>(factory, heifImage);
                    }
                    else
                    {
                        bitmap = CopyGrayAlphaToRgbaBitmap<ColorGray16, ColorGray16, ColorRgba64>(factory, heifImage);
                    }
                    highBitDepthExpansion.ExpandRgba(bitmap.Cast<ColorRgba64>());
                }
                else
                {
                    bitmap = CopyGrayToRgbBitmap<ColorGray16, ColorRgb48>(heifImage);
                    highBitDepthExpansion.ExpandRgb(bitmap.Cast<ColorRgb48>());
                }
            }

            return bitmap;
        }

        private static unsafe IBitmap<TPixelRgb> CopyGrayToRgbBitmap<TPixelGray, TPixelRgb>
            (HeifImage heifImage)
            where TPixelGray : unmanaged, INaturalPixelInfo
            where TPixelRgb : unmanaged, INaturalPixelInfo
        {
            HeifImageChannel grayChannel = heifImage.GetChannel(HeifChannel.Y);

            // PDN doesn't support Gray8 formats yet, so we convert to RGB ourselves
            RegionPtr<TPixelGray> grayRegionPtr = new(
                (TPixelGray*)grayChannel.scan0,
                heifImage.Width,
                heifImage.Height,
                grayChannel.stride);

            using IBitmapSource<TPixelGray> grayBitmap = new RegionPtrBitmapSource<TPixelGray>(grayRegionPtr);
            using IBitmapSource<TPixelRgb> rgbBitmap = grayBitmap.CreateFormatConverter<TPixelRgb>();
            return rgbBitmap.ToBitmap();
        }


        private static unsafe IBitmap<TPixelRgba> CopyGrayAlphaToRgbaBitmap<TPixelGray, TPixelAlpha, TPixelRgba>
            (IImagingFactory imagingFactory, HeifImage heifImage)
            where TPixelGray : unmanaged, INaturalPixelInfo
            where TPixelAlpha : unmanaged, INaturalPixelInfo
            where TPixelRgba : unmanaged, INaturalPixelInfo
        {
            HeifImageChannel grayChannel = heifImage.GetChannel(HeifChannel.Y);
            HeifImageChannel alphaChannel = heifImage.GetChannel(HeifChannel.Alpha);

            RegionPtr<TPixelGray> grayRegionPtr = new(
                (TPixelGray*)grayChannel.scan0,
                heifImage.Width,
                heifImage.Height,
                grayChannel.stride);

            RegionPtr<TPixelAlpha> alphaRegionPtr = new(
                (TPixelAlpha*)alphaChannel.scan0,
                heifImage.Width,
                heifImage.Height,
                alphaChannel.stride);

            using IBitmapSource<TPixelGray> grayBitmap = new RegionPtrBitmapSource<TPixelGray>(grayRegionPtr);
            using IBitmapSource<TPixelAlpha> alphaBitmap = new RegionPtrBitmapSource<TPixelAlpha>(alphaRegionPtr);
            using IBitmapSource<TPixelRgba> rgbaBitmap = imagingFactory.CreateBitmapFromChannels<TPixelRgba>(grayBitmap, grayBitmap, grayBitmap, alphaBitmap);
            return rgbaBitmap.ToBitmap();
        }        
    }
}
