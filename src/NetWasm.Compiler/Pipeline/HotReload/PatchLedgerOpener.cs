// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class PatchLedgerOpener : IPatchLedgerOpener
{
    public PatchLedger? Open(CompilerOptions options, int stringTypeId, ProgramNumbers numbers, ImmutableArray<GivenStaticConstructor> staticConstructors)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(numbers);
        return options.HotReloadAssemblies.IsEmpty || options.VerifyCompiledUnits
            ? null
            : new(numbers.NextAddress!.Value, numbers.EndAddress!.Value, stringTypeId, numbers.NextFunction, numbers.EndFunction!.Value) { StaticConstructors = staticConstructors };
    }
}
