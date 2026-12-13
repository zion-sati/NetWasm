// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.Runtime.Pack;

using System;

// An input the runtime materialization rejects, from a property the project sets or a native library it declares: a
// deliberate failure whose message says all a user needs, followed by the exception that caused it when there is one.
internal sealed class InvalidTaskInputException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException);
