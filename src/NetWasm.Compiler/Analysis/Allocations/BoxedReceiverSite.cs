// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// A box that only carries the receiver of a call: its instruction, the cast between them if there is one, the call, and
// the value type the box holds.
internal sealed record BoxedReceiverSite(int Box, int? Cast, int Call, CliTypeIdentity Type);
