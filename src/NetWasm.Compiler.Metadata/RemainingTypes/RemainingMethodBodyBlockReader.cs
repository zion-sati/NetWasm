// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

// The place of a remaining method's code is one in the older file, and says something else in the assembly's.
internal sealed class RemainingMethodBodyBlockReader(IMetadataMethodBodyBlockReader bodies, IReadOnlySet<EntityKey> remaining, ISymbolFormatter symbols)
    : IMetadataMethodBodyBlockReader
{
    private readonly IMetadataMethodBodyBlockReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IReadOnlySet<EntityKey> _remaining = remaining ?? throw new ArgumentNullException(nameof(remaining));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodBodyBlock Read(PEReader source, MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _remaining.Contains(method.DeclaringType) ? throw new RemainingMethodCodeException(_symbols.Format(method)) : _bodies.Read(source, method);
    }
}
