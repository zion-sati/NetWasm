// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Fusion;

// Fields can stand for such an object as well, once the constructor is inlined after a creation that only makes it. Not where
// the constructor starts the class's initializer: its call then stays.
internal sealed class WorkingConstructorReader(
    IReplaceableClassReader classes,
    IReplaceableObjectTypeReader filled,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IParameterUseSummarizer uses) : IWorkingConstructorReader
{
    private readonly IReplaceableClassReader _classes = classes ?? throw new ArgumentNullException(nameof(classes));
    private readonly IReplaceableObjectTypeReader _filled = filled ?? throw new ArgumentNullException(nameof(filled));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IParameterUseSummarizer _uses = uses ?? throw new ArgumentNullException(nameof(uses));

    public MethodInstanceModel? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return _classes.Read(instruction) is { Definition.HasManagedBody: true } constructor && _filled.Read(instruction) is null &&
            !_initializationTriggers.Classify(constructor.Definition) &&
            _uses.Summarize(constructor, 0, constructor.DeclaringType) is { Returns: false }
                ? constructor
                : null;
    }
}
