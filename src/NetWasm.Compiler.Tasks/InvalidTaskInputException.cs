// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks;

// An input a task rejects, from a property the project sets or from what the application reaches: a deliberate failure
// whose message says all a user needs.
internal sealed class InvalidTaskInputException(string message) : InvalidOperationException(message);
