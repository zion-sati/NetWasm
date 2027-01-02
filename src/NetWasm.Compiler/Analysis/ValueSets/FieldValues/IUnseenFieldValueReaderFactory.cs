// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IUnseenFieldValueReaderFactory
{
    // The reader for a finished program, given the types whose fields code reaches as another type's.
    IUnseenFieldValueReader Create(ReachableProgram program, IReadOnlySet<(CliTypeIdentity Type, bool Statics)> viewed);
}
