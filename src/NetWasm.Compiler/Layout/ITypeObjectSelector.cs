// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Layout;

/// <summary>Selects the types whose Type objects are static data, each once.</summary>
internal interface ITypeObjectSelector
{
    IReadOnlyCollection<TypeObjectSubject> Select();
}
