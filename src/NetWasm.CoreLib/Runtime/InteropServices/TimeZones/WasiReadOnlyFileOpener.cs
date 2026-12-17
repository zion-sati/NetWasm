// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Runtime.InteropServices.FileSystem;
    using System.Runtime.InteropServices.WebAssembly;

    internal sealed class WasiReadOnlyFileOpener(
        IWasiDescriptorOpenInvoker invoker) : IReadOnlyFileOpener
    {
        private readonly IWasiDescriptorOpenInvoker _invoker =
            invoker ?? throw new ArgumentNullException();

        public int Open(int directoryHandle, string relativePath)
        {
            if (relativePath == null)
            {
                throw new ArgumentNullException();
            }
            using var path = CanonicalAbi.LowerString(relativePath);
            // result<descriptor, error-code>: a discriminant byte, then at the pointer size the
            // descriptor or the error-code variant, whose other(option<string>) case makes the
            // whole result five pointers.
            var pointer = WasiFileSystemLayout.Pointer;
            var result = CanonicalAbi.Allocate(WasiFileSystemLayout.SmallResultSize, pointer);
            try
            {
                _invoker.Invoke(directoryHandle, path.Address, path.Length, result);
                return CanonicalAbi.ReadByte(result, 0) switch
                {
                    0 => CanonicalAbi.ReadInt32(result, pointer),
                    1 => throw Failure(relativePath, CanonicalAbi.ReadByte(result, pointer)),
                    _ => throw new PlatformNotSupportedException(
                        "WASI filesystem returned an invalid open result."),
                };
            }
            finally
            {
                CanonicalAbi.Free(result);
            }
        }

        // The time zone asset and the symbols sidecars are opened here, so the message names the file.
        private static PlatformNotSupportedException Failure(string relativePath, int code) =>
            new("WASI filesystem could not open " + relativePath + " (error-code=" + code + ").");
    }
}
