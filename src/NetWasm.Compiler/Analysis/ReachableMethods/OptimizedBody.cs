// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// The body as the analysis started from it, validated, and the one it ends with: optimized, with the code nothing reaches
// erased, and validated again. Unoptimized: the optimizer left the starting body as it was.
internal sealed record OptimizedBody(ManagedMethodBody Original, ManagedMethodBody Final, bool Unoptimized);
