// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The method an instruction names, with its signature there.
internal sealed record MethodTarget(MethodDefinitionModel Definition, MethodSignatureModel Signature);
