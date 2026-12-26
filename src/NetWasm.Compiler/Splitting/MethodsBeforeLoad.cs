// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

/// <summary>
/// The methods that can run before a piece loads: methods by definition, constructed generic methods by canonical name.
/// </summary>
internal sealed record MethodsBeforeLoad(IReadOnlySet<EntityKey> Methods, IReadOnlySet<string> Constructed);
