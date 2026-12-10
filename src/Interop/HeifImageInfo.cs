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

using System.Runtime.InteropServices;

namespace HeicFileTypePlus.Interop
{
    [StructLayout(LayoutKind.Sequential)]
    internal sealed class HeifImageInfo
    {
        public HeifColorSpace colorSpace;
        public HeifChroma chroma;
        public int width;
        public int height;

        public HeifImageInfo()
        {
            this.colorSpace = HeifColorSpace.Undefined;
            this.chroma = HeifChroma.Undefined;
            this.width = 0;
            this.height = 0;
        }
    }
}
