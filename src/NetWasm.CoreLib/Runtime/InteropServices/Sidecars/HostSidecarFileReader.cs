// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Sidecars
{
    using System.Runtime.InteropServices.JavaScript;

    // Takes a symbols file from the JavaScript host that runs a raw module, which has read and checked it before the program
    // starts. The program then needs none of the code that opens files, streams them and waits for them.
    internal sealed unsafe class HostSidecarFileReader(ushort kind) : ISidecarFileReader
    {
        public byte[] Read(string fileName)
        {
            if (fileName == null)
            {
                throw new ArgumentNullException();
            }
            var length = ReadSymbols(kind, 0);
            if (length < 0)
            {
                throw new PlatformNotSupportedException("the host has no such file");
            }
            var contents = new byte[length];
            fixed (byte* start = contents)
            {
                _ = ReadSymbols(kind, (nint)start);
            }
            return contents;
        }

        // The length of the program's symbols file of a kind (SymbolSidecar), or -1 without one. Copies it to an address
        // other than zero, which has room for all of it. The compiler knows that this service never fails.
        [JSImport("symbols_read", "netwasm.host.v1")]
        private static extern int ReadSymbols(int kind, nint address);
    }
}
