// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits;

/// <summary>An edit or a project that only a normal build compiles right. The message says why, for the terminal.</summary>
internal sealed class BuildNeededException(string reason) : Exception(reason);
