// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// The address a callee takes as an argument. Instances of one method are equal by name.
internal readonly record struct PassedAddress(MethodInstanceModel Callee, int Argument)
{
    public bool Equals(PassedAddress other) => Argument == other.Argument && Callee.CanonicalName == other.Callee.CanonicalName;

    public override int GetHashCode() => HashCode.Combine(Callee.CanonicalName, Argument);
}
