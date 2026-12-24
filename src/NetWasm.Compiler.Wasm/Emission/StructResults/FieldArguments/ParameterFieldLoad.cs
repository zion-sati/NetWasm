// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// A field load at the offset that reads a lane of the argument, from the parameter holding it.
internal sealed record ParameterFieldLoad(int Offset, int Parameter, CliValueKind Kind);
