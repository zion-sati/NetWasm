// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

// A reference read as another type.
namespace NetWasm
{
    // The life of an exception, which the compiler calls. An object can be in flight and handled at the same time, as when a catch
    // throws it again, so its throws are counted: the end of the last one deletes it.
    internal static unsafe class ThrownExceptions
    {
        // Before every throw. Throwing a null stops the program.
        private static object Count(object thrown)
        {
            (*(Exception*)&thrown).Throws++;
            return thrown;
        }

        // At the end of a catch, and where another exception replaces one in flight. The host's exceptions have no object.
        private static void Release(object thrown)
        {
            if (thrown == null) return;
            var exception = *(Exception*)&thrown;
            if (--exception.Throws == 0) exception.Delete();
        }
    }
}
