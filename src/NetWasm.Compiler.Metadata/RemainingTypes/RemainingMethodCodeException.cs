// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

/// <summary>An edit needs the code of a method whose type is gone: it has none any more but what the running program has.</summary>
public sealed class RemainingMethodCodeException(string method) : Exception($"{method} was removed, and the edit needs its code");
