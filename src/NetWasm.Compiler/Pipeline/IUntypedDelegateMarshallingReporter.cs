// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// Reports the reached calls that convert between a delegate and a native function pointer without naming the delegate's type.
internal interface IUntypedDelegateMarshallingReporter
{
    void Report(ReachableProgram program, ISymbolFormatter symbols);
}
