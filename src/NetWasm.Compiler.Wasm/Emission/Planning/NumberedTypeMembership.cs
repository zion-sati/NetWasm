// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>The types whose numbers a plan lists.</summary>
internal sealed class NumberedTypeMembership(IReadOnlySet<ProgramNumber> numbers) : IMembership<NumberedType>
{
    private readonly IReadOnlySet<ProgramNumber> _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public bool Contains(NumberedType item) => _numbers.Contains(item.Number);
}
