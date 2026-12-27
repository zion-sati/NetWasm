// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits;

/// <summary>
/// A build changed a file that this process has loaded as code. .NET keeps the old one, so the edits go on in a new process.
/// </summary>
internal sealed class NewProcessException(string reason) : Exception(reason);
