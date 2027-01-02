// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// One block of a constructor as the walk and its step read it: the fields set so far, what each stack value and local
// holds, and what the reading found. Constructor is the one the walk reads and Fields the fields it follows, each
// with its index in Stored and Failures. Without failures (the walk's first pass) nothing fails and nothing is seen;
// with them, a field fails where it is loaded before it is set, and every field not set yet fails where the object is
// seen and at a ret.
internal sealed class ConstructorBlockState(
    MethodInstanceModel constructor,
    IReadOnlyDictionary<EntityKey, int> fields,
    bool[] stored,
    List<ConstructorValue> stack,
    ConstructorValue[] locals,
    bool[]? failures)
{
    public MethodInstanceModel Constructor { get; } = constructor;

    public IReadOnlyDictionary<EntityKey, int> Fields { get; } = fields;

    public bool[] Stored { get; } = stored;

    public List<ConstructorValue> Stack { get; } = stack;

    public ConstructorValue[] Locals { get; } = locals;

    public bool[]? Failures { get; } = failures;

    // The locals given what may be the object, in which every handler may find it.
    public List<int> SpilledLocals { get; } = [];

    // Whether something else saw the object while the walk marked failures.
    public bool Escaped { get; set; }
}
