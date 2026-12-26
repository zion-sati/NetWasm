// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>What the last full compile kept of the program, for methods analyzed alone: the types it allocates and the methods it has.</summary>
internal sealed record EditedProgram(IReadOnlyCollection<CliTypeIdentity> AllocatedTypes, IReadOnlyDictionary<EntityKey, string> Methods);
