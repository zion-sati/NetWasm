// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Reflection.Metadata
{
    // Calls the handlers that MetadataUpdateHandlerAttribute names, once the running program has an edit. A hot-reload build
    // of a program with handlers exports it, and no other build has it.
    internal static unsafe class MetadataUpdateNotification
    {
        // The compiler gives it another body: Notify of each handler (MetadataUpdateNotificationBodyBuilder).
        internal static void NotifyAll() =>
            throw new PlatformNotSupportedException("Update handlers are called by a body the compiler provides.");

        // null says that any type may have changed. As on desktop .NET, one that fails keeps no other from its turn.
        private static void Notify(delegate*<Type[]?, void> handler)
        {
            try
            {
                handler(null);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
            }
        }
    }
}
