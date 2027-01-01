// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// A call that is to pass variables by value and get them back, and the method it calls.
internal sealed record ReturnedArgumentCall(int Call, MethodInstanceModel Callee, ImmutableArray<LentVariable> Lent);

// A variable whose address a call passes as the argument, and the instruction that loads the address.
internal readonly record struct LentVariable(int Argument, int Address, Slot Variable, CliTypeIdentity Type);
