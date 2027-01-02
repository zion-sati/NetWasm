// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnableArgumentClassifier
{
    // Whether the callee can take what the reference argument refers to by value and return it, for a caller that lends it a
    // variable: it always refers to that variable, and nothing holds the reference once the callee has returned.
    bool CanReturn(MethodInstanceModel callee, int argument);
}
