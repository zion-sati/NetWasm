// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// The body a flow follows, and the slots whose address it takes, which a write the flow does not see may change.
internal sealed record FreshObjectMethod(CilMethodBody Body, IReadOnlySet<Slot> Exposed);
