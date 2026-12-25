// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <param name="Reading">The statements that run before the worker is made, whose first failure would be missed while they wait.</param>
/// <param name="Value">The build's JavaScript value.</param>
internal sealed record WorkerStartup(string Reading, string Value);
