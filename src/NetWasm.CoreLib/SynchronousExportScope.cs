// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.WebAssembly
{
    // The length of a synchronous WIT export. The Component Model lets a synchronous task block
    // only after it returns, so a blocking wait inside one throws instead of the host trapping.
    // Generated bindings enter the scope through CanonicalAbi.EnterSynchronousExport.
    public readonly struct SynchronousExportScope : IDisposable
    {
        private readonly bool _entered;

        private SynchronousExportScope(bool entered)
        {
            _entered = entered;
        }

        // Synchronous exports entered and not yet returned; a synchronous export calling another
        // through an import cannot reenter the instance, but nesting stays balanced regardless.
        internal static int Depth { get; private set; }

        // True from a wait that ended with its operation still in progress until the outermost export returns:
        // CanonicalAbi.Free then keeps the blocks it is given, the operation's among them.
        internal static bool KeepsFreedBlocks { get; private set; }

        // Throws where the program cannot wait for an operation in progress, whose buffers are then kept.
        internal static void RequireWait()
        {
            if (PlatformWorld.HasSynchronousExports() && Depth != 0)
            {
                KeepsFreedBlocks = true;
                throw new InvalidOperationException(
                    "A synchronous WIT export cannot wait for asynchronous I/O before it returns; use the asynchronous API or declare the export an async func.");
            }
        }

        internal static SynchronousExportScope Enter()
        {
            Depth++;
            return new SynchronousExportScope(true);
        }

        public void Dispose()
        {
            if (_entered)
            {
                Depth--;
                if (Depth == 0)
                {
                    KeepsFreedBlocks = false;
                }
            }
        }
    }
}
