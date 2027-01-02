// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits;

/// <summary>
/// This process does not make what a build makes of the project, so all edits of the session are left to builds. The message says
/// why, for the terminal.
/// </summary>
internal sealed class NoFastEditsException(string reason) : Exception(reason);
