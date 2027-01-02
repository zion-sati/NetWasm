// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // C# also needs it to compile an `extension` block: it writes each member a second time, for the compiler to find, with a throw.
    public class NotSupportedException : Exception
    {
        public NotSupportedException() { }

        public NotSupportedException(string message) : base(message) { }

        public NotSupportedException(string message, Exception innerException) : base(message, innerException) { }
    }
}
