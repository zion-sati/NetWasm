// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal interface ISlotDeclaredTypeReader
{
    // The type a local or argument is declared with: a local's from the body's local signature, an argument's as the
    // body's method instance declares it (IArgumentTypeReader), or from the definition's signature for a body without
    // one. Null for a local past the declarations, an argument past the signature, or the receiver of a body without
    // an instance.
    CliTypeIdentity? Read(CilMethodBody body, Slot slot);
}
