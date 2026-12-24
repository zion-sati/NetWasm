// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// A handler or filter a throw from an await's suspension code skips; a filter ends at its endfilter.
internal sealed record RuntimeAsyncHandlerSkip(CilExceptionRegionKind Kind, CilBodyLabel? FilterEnd);
