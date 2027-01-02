// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>A program item that is a call, and a method the call may run, with its instance when it is an instantiation.</summary>
internal readonly record struct CalledMethod(InputFingerprint Item, MethodDefinitionModel Method, MethodInstanceModel? Constructed = null);
