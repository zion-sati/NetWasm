// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// A method given an address. Constructed: a constructor whose new object is the result of the instruction that calls it.
// Instances of one method are equal by name.
internal readonly record struct AddressedCallee(MethodInstanceModel Callee, bool Constructed)
{
    public bool Equals(AddressedCallee other) => Constructed == other.Constructed && Callee.CanonicalName == other.Callee.CanonicalName;

    public override int GetHashCode() => HashCode.Combine(Callee.CanonicalName, Constructed);
}
