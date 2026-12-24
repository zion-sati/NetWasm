// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// What a field holds a constant as: a reference of its own type, or a primitive.
internal sealed record ConstantFieldStorage(bool Reference, CliTypeIdentity Type);
