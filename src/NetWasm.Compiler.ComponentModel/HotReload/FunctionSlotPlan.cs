// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// How a module is given its table: what its calls of slotted functions become, the forwarder of each slotted function a
// host enters, in function order, how many functions the module had, and how many
// slots its table has: one for each of them, and those left for the functions patches add.
internal sealed record FunctionSlotPlan(SlottedCalls Calls, SortedDictionary<uint, uint> Forwarders, uint Functions, uint Slots);
