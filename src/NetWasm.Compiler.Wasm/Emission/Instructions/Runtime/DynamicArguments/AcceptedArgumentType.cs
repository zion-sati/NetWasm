// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

// What a boxed argument's value is stored as, and the type ids of the boxes that store it so: the type's own, and those of the enums of it.
internal sealed record AcceptedArgumentType(CliTypeIdentity Stored, ImmutableArray<ProgramNumber> TypeIds);
