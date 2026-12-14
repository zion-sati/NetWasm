// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining;

// What becomes of a region.
internal enum WasmOutlineRegionKind
{
    // The region moves into a function of its own, which the body calls in its place, and the body goes on as the
    // region would have: it returns what the region returned and branches where it branched. The region starts where
    // its block's operand stack is empty and ends in an instruction that does not fall through (return, br, br_table,
    // unreachable, throw, throw_ref, a tail call) or at its block's last instruction, falling into the block's end.
    Tail,

    // The region stays in the body; only its leading instructions go.
    Kept,
}

// A region of a body (WasmBody): instructions Start to End, End included, at one depth, none of them closing a
// construct opened before Start. The region's first DropLeading instructions are calls of functions that take and
// return nothing, which the body drops (a marker its producer writes to find the region). HandlersIgnoreRegionWrites
// says that no handler around the region reads a local the region writes after an exception leaves the region: without
// it, a region inside a try or try_table writes no local that the body reads outside the region.
internal readonly record struct WasmOutlineRegion(
    int Start,
    int End,
    WasmOutlineRegionKind Kind,
    int DropLeading,
    bool HandlersIgnoreRegionWrites);
