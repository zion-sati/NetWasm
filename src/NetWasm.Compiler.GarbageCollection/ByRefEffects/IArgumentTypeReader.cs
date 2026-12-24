// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Reads the type of a method's argument by its CIL number.
internal interface IArgumentTypeReader
{
    CliTypeIdentity Read(ManagedMethodBody method, int index);
}
