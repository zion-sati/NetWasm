// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Runtime.Pack.Materialization;

using System;

// A native tool the runtime runs exited with an error. Its message names the tool, its exit code and the log that keeps
// its whole output, with an excerpt: the tool's output, not the stack that ran it, says what went wrong.
internal sealed class RuntimeToolFailureException(string message) : InvalidOperationException(message);
