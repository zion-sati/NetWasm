// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IParameterTypeTableWriter
{
    // Adds the table of the parameters' type ids to the segments and returns its address, or 0 for no parameters.
    int Write(ImmutableArray<CliTypeIdentity> parameters, List<DataSegment> segments);
}
