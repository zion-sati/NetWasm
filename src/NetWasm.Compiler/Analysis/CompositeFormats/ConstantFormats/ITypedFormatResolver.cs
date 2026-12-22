// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ITypedFormatResolver
{
    // TypedCompositeFormat's Format or AppendFormat for the call, with its argument and hole types.
    MethodInstanceModel Resolve(CompositeFormatCall call, ImmutableArray<CliTypeIdentity> typeArguments);
}
