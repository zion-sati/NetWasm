// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

// Why a translated accessor throws when called; Undefined says what desktop would do instead of throwing.
internal sealed record UnsafeAccessorTranslationIssue(UnsafeAccessorFailure Failure, string? Undefined = null);
