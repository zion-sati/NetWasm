// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface IUnsafeViewClassifier
{
    // Whether the call is Unsafe.As<TFrom, TTo>(ref TFrom), AsRef<T>(ref readonly T) or AsPointer<T>(ref readonly T):
    // the address it is given, as another type.
    bool IsView(CilInstruction instruction);
}
