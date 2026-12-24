// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

// An argument every use of which reads it in place, and whether it is used only in the entry block before anything that
// could collect, which makes it no root.
internal sealed record ScannedFieldArgument(FieldArgumentUses Uses, bool Confined);
