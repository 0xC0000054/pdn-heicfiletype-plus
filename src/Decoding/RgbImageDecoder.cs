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
using PaintDotNet.FileTypes;
using PaintDotNet.Imaging;
using PaintDotNet.Rendering;
using System;

namespace HeicFileTypePlus.Decoding
{
    internal static class RgbImageDecoder
    {
        public static IBitmap CopyFromHeifImage(
            IImagingFactory factory,
            HeifImage heifImage)
        {
            int bitDepth = heifImage.BitDepth;
            bool hasAlpha = heifImage.HasAlphaChannel;
            bool isAlphaPremultiplied = heifImage.IsAlphaChannelPremultiplied;
            bool isPlanar = heifImage.Chroma == HeifChroma.Yuv444;

            IBitmap bitmap;

            if (bitDepth == 8)
            {
                if (hasAlpha)
                {
                    if (isAlphaPremultiplied)
                    {
                        if (isPlanar)
                        {
                            bitmap = CopyPlanarRgba<ColorGray8, ColorPrgba32>(factory, heifImage);
                        }
                        else
                        {
                            bitmap = CopyInterleaved<ColorPrgba32>(factory, heifImage);
                        }
                    }
                    else
                    {
                        if (isPlanar)
                        {
                            bitmap = CopyPlanarRgba<ColorGray8, ColorRgba32>(factory, heifImage);
                        }
                        else
                        {
                            bitmap = CopyInterleaved<ColorRgba32>(factory, heifImage);
                        }
                    }
                }
                else
                {
                    if (isPlanar)
                    {
                        bitmap = CopyPlanarRgb<ColorGray8, ColorRgb24>(factory, heifImage);
                    }
                    else
                    {
                        bitmap = CopyInterleaved<ColorRgb24>(factory, heifImage);
                    }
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
                        if (isPlanar)
                        {
                            bitmap = CopyPlanarRgba<ColorGray16, ColorPrgba64>(factory, heifImage);
                        }
                        else
                        {
                            bitmap = CopyInterleaved<ColorPrgba64>(factory, heifImage);
                        }
                    }
                    else
                    {
                        if (isPlanar)
                        {
                            bitmap = CopyPlanarRgba<ColorGray16, ColorRgba64>(factory, heifImage);
                        }
                        else
                        {
                            bitmap = CopyInterleaved<ColorRgba64>(factory, heifImage);
                        }
                    }
                    highBitDepthExpansion.ExpandRgba(bitmap.Cast<ColorRgba64>());
                }
                else
                {
                    if (isPlanar)
                    {
                        bitmap = CopyPlanarRgb<ColorGray16, ColorRgb48>(factory, heifImage);
                    }
                    else
                    {
                        bitmap = CopyInterleaved<ColorRgb48>(factory, heifImage);
                    }
                    highBitDepthExpansion.ExpandRgb(bitmap.Cast<ColorRgb48>());
                }
            }

            return bitmap;
        }

        private static unsafe IBitmap<TPixel> CopyInterleaved<TPixel>
            (IImagingFactory imagingFactory, HeifImage image)
            where TPixel : unmanaged, INaturalPixelInfo
        {
            HeifImageChannel interleavedChannel = image.GetChannel(HeifChannel.Interleaved);

            int width = image.Width;
            int height = image.Height;

            RegionPtr<TPixel> srcRegion = new((TPixel*)interleavedChannel.scan0,
                                                   width,
                                                   height,
                                                   interleavedChannel.stride);

            IBitmap<TPixel> bitmap = imagingFactory.CreateBitmap<TPixel>(image.Width, image.Height);

            using IBitmapLock<TPixel> bitmapLock = bitmap.Lock(BitmapLockOptions.ReadWrite);
            {
                srcRegion.CopyTo(bitmapLock.AsRegionPtr());
            }

            return bitmap;
        }


        private static unsafe IBitmap<TPixelRgb> CopyPlanarRgb<TPixelPlane, TPixelRgb>
            (IImagingFactory imagingFactory, HeifImage image)
            where TPixelPlane : unmanaged, INaturalPixelInfo
            where TPixelRgb : unmanaged, INaturalPixelInfo
        {
            HeifImageChannel redChannel = image.GetChannel(HeifChannel.R);
            HeifImageChannel greenChannel = image.GetChannel(HeifChannel.G);
            HeifImageChannel blueChannel = image.GetChannel(HeifChannel.B);

            RegionPtr<TPixelPlane> redPlane = new((TPixelPlane*)redChannel.scan0,
                                                  image.Width,
                                                  image.Height,
                                                  redChannel.stride);
            RegionPtr<TPixelPlane> greenPlane = new((TPixelPlane*)greenChannel.scan0,
                                                    image.Width,
                                                    image.Height,
                                                    greenChannel.stride);
            RegionPtr<TPixelPlane> bluePlane = new((TPixelPlane*)blueChannel.scan0,
                                                   image.Width,
                                                   image.Height,
                                                   blueChannel.stride);

            using IBitmapSource<TPixelPlane> redBitmap = new RegionPtrBitmapSource<TPixelPlane>(redPlane);
            using IBitmapSource<TPixelPlane> greenBitmap = new RegionPtrBitmapSource<TPixelPlane>(greenPlane);
            using IBitmapSource<TPixelPlane> blueBitmap = new RegionPtrBitmapSource<TPixelPlane>(bluePlane);
            using IBitmapSource<TPixelRgb> rgbBitmap = imagingFactory.CreateBitmapFromChannels<TPixelRgb>(redBitmap, greenBitmap, blueBitmap);
            return rgbBitmap.ToBitmap();
        }

        private static unsafe IBitmap<TPixelRgba> CopyPlanarRgba<TPixelPlane, TPixelRgba>
            (IImagingFactory imagingFactory, HeifImage image)
            where TPixelPlane : unmanaged, INaturalPixelInfo
            where TPixelRgba : unmanaged, INaturalPixelInfo
        {
            HeifImageChannel redChannel = image.GetChannel(HeifChannel.R);
            HeifImageChannel greenChannel = image.GetChannel(HeifChannel.G);
            HeifImageChannel blueChannel = image.GetChannel(HeifChannel.B);
            HeifImageChannel alphaChannel = image.GetChannel(HeifChannel.Alpha);

            RegionPtr<TPixelPlane> redPlane = new((TPixelPlane*)redChannel.scan0,
                                                  image.Width,
                                                  image.Height,
                                                  redChannel.stride);
            RegionPtr<TPixelPlane> greenPlane = new((TPixelPlane*)greenChannel.scan0,
                                                    image.Width,
                                                    image.Height,
                                                    greenChannel.stride);
            RegionPtr<TPixelPlane> bluePlane = new((TPixelPlane*)blueChannel.scan0,
                                                   image.Width,
                                                   image.Height,
                                                   blueChannel.stride);
            RegionPtr<TPixelPlane> alphaPlane = new((TPixelPlane*)alphaChannel.scan0,
                                                    image.Width,
                                                    image.Height,
                                                    alphaChannel.stride);

            using IBitmapSource<TPixelPlane> redBitmap = new RegionPtrBitmapSource<TPixelPlane>(redPlane);
            using IBitmapSource<TPixelPlane> greenBitmap = new RegionPtrBitmapSource<TPixelPlane>(greenPlane);
            using IBitmapSource<TPixelPlane> blueBitmap = new RegionPtrBitmapSource<TPixelPlane>(bluePlane);
            using IBitmapSource<TPixelPlane> alphaBitmap = new RegionPtrBitmapSource<TPixelPlane>(alphaPlane);
            using IBitmapSource<TPixelRgba> rgbaBitmap = imagingFactory.CreateBitmapFromChannels<TPixelRgba>(redBitmap, greenBitmap, blueBitmap, alphaBitmap);
            return rgbaBitmap.ToBitmap();
        }
    }
}
