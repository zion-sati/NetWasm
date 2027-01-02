// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IPushedArrayTypeReader
{
    // The SZ array type the value an instruction pushes is DECLARED with, from what it reads or creates; `arrayLocals` are locals
    // known to hold one. The array itself may be of another type, such as a string[] declared as an object[], so this answers
    // which method an interface call reaches, never a type test, GetType, a store's check or an element's exact class.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals);
}
