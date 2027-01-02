// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The generic definitions any of whose instantiations a program can make the Type object of, because it looks one up in the
// type table by a definition it names.
internal sealed class InstantiatedDefinitions
{
    private readonly HashSet<CliTypeIdentity> _definitions = [];

    internal bool Add(CliTypeIdentity definition) => _definitions.Add(definition);

    internal bool Instantiates(CliTypeIdentity type) =>
        _definitions.Count != 0 && type.Shape == CliTypeShape.GenericInstantiation && _definitions.Contains(type.ElementType!);
}
