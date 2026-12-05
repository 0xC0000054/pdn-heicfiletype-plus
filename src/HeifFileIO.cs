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
using System;
using System.Buffers;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace HeicFileTypePlus
{
    internal sealed class HeifFileIO : Disposable
    {
        private const int MinPooledBufferSize = 1024 * 1024; // 1 MB
        private const int Success = 0;
        private const int Failure = 1;

        private readonly SafeCoTaskMemHandle ioCallbacksHandle;
        private readonly Stream stream;
        private readonly bool leaveOpen;
        private readonly HeicIOCallbackRead read;
        private readonly HeicIOCallbackWrite write;
        private readonly HeicIOCallbackSeek seek;
        private readonly HeicIOCallbackGetPosition getPosition;
        private readonly HeicIOCallbackGetSize getSize;

        public HeifFileIO(Stream stream, bool leaveOpen)
        {
            ArgumentNullException.ThrowIfNull(stream, nameof(stream));

            this.stream = stream;
            this.leaveOpen = leaveOpen;
            this.read = Read;
            this.write = Write;
            this.seek = Seek;
            this.getPosition = GetPosition;
            this.getSize = GetSize;
            // The callbacks structure is allocated in unmanaged memory because some
            // of the native code will keep a copy for use across calls.
            // This mainly affects file loading, where the callbacks must remain valid
            // for the lifetime of the SafeHeifContext handle.
            this.ioCallbacksHandle = SafeCoTaskMemHandle.Allocate(IOCallbacks.SizeOf);

            unsafe
            {
                IOCallbacks* callbacks = (IOCallbacks*)this.ioCallbacksHandle.DangerousGetHandle();
                callbacks->Read = Marshal.GetFunctionPointerForDelegate(this.read);
                callbacks->Write = Marshal.GetFunctionPointerForDelegate(this.write);
                callbacks->Seek = Marshal.GetFunctionPointerForDelegate(this.seek);
                callbacks->GetPosition = Marshal.GetFunctionPointerForDelegate(this.getPosition);
                callbacks->GetSize = Marshal.GetFunctionPointerForDelegate(this.getSize);
            }
        }

        public SafeHandle IOCallbacksHandle
        {
            get
            {
                ObjectDisposedException.ThrowIf(this.IsDisposed, this);

                return this.ioCallbacksHandle;
            }
        }

        public ExceptionDispatchInfo? CallbackExceptionInfo
        {
            get;
            private set;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.ioCallbacksHandle?.Dispose();

                if (!this.leaveOpen)
                {
                    this.stream.Dispose();
                }                
            }

            base.Dispose(disposing);
        }

        private unsafe int Read(IntPtr buffer, nuint count)
        {
            try
            {
                if (count <= int.MaxValue)
                {
                    this.stream.ReadExactly(new Span<byte>((byte*)buffer, (int)count));
                }
                else
                {
                    ReadFromStreamSlow((byte*)buffer, count);
                }                

                return Success;
            }
            catch (Exception ex)
            {
                this.CallbackExceptionInfo = ExceptionDispatchInfo.Capture(ex);
                return Failure;
            }
        }

        private unsafe int Write(IntPtr buffer, nuint count)
        {
            try
            {
                if (count <= int.MaxValue)
                {
                    this.stream.Write(new ReadOnlySpan<byte>((byte*)buffer, (int)count));
                }
                else
                {
                    WriteToStreamSlow((byte*)buffer, count);
                }

                return Success;
            }
            catch (Exception ex)
            {
                this.CallbackExceptionInfo = ExceptionDispatchInfo.Capture(ex);
                return Failure;
            }
        }

        private int Seek(long position)
        {
            int result = Success;

            try
            {
                this.stream.Seek(position, SeekOrigin.Begin);
            }
            catch (Exception ex)
            {
                this.CallbackExceptionInfo = ExceptionDispatchInfo.Capture(ex);
                result = Failure;
            }

            return result;
        }

        private long GetPosition()
        {
            return this.stream.Position;
        }

        private long GetSize()
        {
            return this.stream.Length;
        }

        private unsafe void ReadFromStreamSlow(byte* buffer, nuint count)
        {
            byte[] rentedBuffer = ArrayPool<byte>.Shared.Rent(MinPooledBufferSize);

            try
            {
                nuint rentedBufferLength = (nuint)rentedBuffer.Length;
                nuint totalBytesRead = 0;

                while (totalBytesRead < count)
                {
                    int streamBytesRead = this.stream.Read(rentedBuffer,
                                                           0,
                                                           (int)Math.Min(rentedBufferLength, count - totalBytesRead));

                    if (streamBytesRead == 0)
                    {
                        throw new EndOfStreamException();
                    }

                    ReadOnlySpan<byte> source = new(rentedBuffer, 0, streamBytesRead);

                    source.CopyTo(new Span<byte>(buffer + totalBytesRead, streamBytesRead));

                    totalBytesRead += (nuint)streamBytesRead;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rentedBuffer);
            }
        }

        private unsafe void WriteToStreamSlow(byte* buffer, nuint count)
        {
            byte[] rentedBuffer = ArrayPool<byte>.Shared.Rent(MinPooledBufferSize);

            try
            {
                nuint rentedBufferLength = (nuint)rentedBuffer.Length;
                nuint offset = 0;

                while (offset < count)
                {
                    int copySize = (int)Math.Min(rentedBufferLength, count - offset);

                    new ReadOnlySpan<byte>(buffer + offset, copySize).CopyTo(rentedBuffer);

                    this.stream.Write(rentedBuffer, 0, copySize);

                    offset += (nuint)copySize;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rentedBuffer);
            }
        }
    }
}
