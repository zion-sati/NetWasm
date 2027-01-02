// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Code a barebones program may not have, at an offset of the IL as read.
internal readonly record struct BarebonesConstruct(int SourceOffset, string Description);

// A method's construct. Every instance of a generic method has its definition's constructs.
internal readonly record struct BarebonesSite(MethodInstanceModel Method, BarebonesConstruct Construct);
