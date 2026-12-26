// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;

namespace System.Runtime.CompilerServices
{
    // Qualification builds only (NetWasmValueSetAudit): the compiler calls Fail where code starts that its value set analysis
    // found nothing to run. As ReceiverFlowAudit's, the exception carries the message.
    internal static class ValueSetAudit
    {
        private static string? s_failure;

        [DoesNotReturn]
        internal static void Fail(string message)
        {
            s_failure ??= message;
            throw new InvalidProgramException(message);
        }

        // Where a method the host calls returns: the program may have caught what Fail threw.
        internal static void Check()
        {
            if (s_failure is { } message) throw new InvalidProgramException(message);
        }
    }
}
