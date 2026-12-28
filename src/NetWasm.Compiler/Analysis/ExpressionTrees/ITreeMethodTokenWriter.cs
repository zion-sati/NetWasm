// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal interface ITreeMethodTokenWriter
{
    // Puts a call that returns a MethodInfo in place of the token, the GetMethodFromHandle call and the cast that name a
    // method in a tree, which end at the cast (TreeMethodReader reads them).
    void Write(ImmutableArray<CilInstruction>.Builder instructions, int cast, MethodInstanceModel call);
}
