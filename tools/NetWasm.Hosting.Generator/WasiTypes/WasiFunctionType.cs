// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>What a function takes and what it gives, in TypeScript.</summary>
internal sealed record WasiFunctionType(string Parameters, string Answer);
