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

using PaintDotNet.Imaging;
using System.Runtime.InteropServices;

namespace HeicFileTypePlus.Interop
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeCicp(CicpColorSpace managed)
    {
        public byte colorPrimaries = (byte)managed.ColorPrimaries;
        public byte transferCharacteristics = (byte)managed.TransferCharacteristics;
        public byte matrixCoefficients = (byte)managed.MatrixCoefficients;
        public byte videoFullRangeFlag = (byte)(managed.VideoFullRangeFlag == CicpVideoFullRangeFlag.Full ? 1 : 0);

        public readonly CicpColorSpace ConvertToManaged()
        {
            return new CicpColorSpace(
                (CicpColorPrimaries)this.colorPrimaries,
                (CicpTransferCharacteristics)this.transferCharacteristics,
                (CicpMatrixCoefficients)this.matrixCoefficients,
                this.videoFullRangeFlag != 0 ? CicpVideoFullRangeFlag.Full : CicpVideoFullRangeFlag.Narrow);
        }
    }
}
