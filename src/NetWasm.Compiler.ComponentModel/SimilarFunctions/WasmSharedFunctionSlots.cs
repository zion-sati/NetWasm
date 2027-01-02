// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// What the shared bodies call through a table: the functions, by index and in the order of their slots, and for each shared function the slot each of its
// copies hands over, by copy; none for a shared function whose copies call the same functions.
public sealed record WasmSharedFunctionSlots(IReadOnlyList<uint> Functions, IReadOnlyList<IReadOnlyList<uint>> FirstSlots);
