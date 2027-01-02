// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;

internal interface IConstructorDereferenceDecider
{
    // Whether a value type's constructor reads a field of one of the arguments, given by index, before it does anything
    // its caller could see: a null reference passed in one of them then throws first.
    bool DereferencesFirst(CilMethodBody constructor, IReadOnlySet<int> arguments);
}
