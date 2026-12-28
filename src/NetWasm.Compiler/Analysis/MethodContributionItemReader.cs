// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// The types, strings, methods, fields and entities a method names and how, its dispatches by declaration, its callable
/// methods and descriptors, its exception needs and catch types, the fields it writes, the types a constructor's fields of type
/// Type start with and what it requires of the runtime.
/// </summary>
internal sealed class MethodContributionItemReader(
    IContributedStringReader strings,
    IFieldWriteFinder fieldWrites,
    ITypeFieldInitializerReader typeFields) : IMethodContributionItemReader
{
    private readonly IContributedStringReader _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IFieldWriteFinder _fieldWrites = fieldWrites ?? throw new ArgumentNullException(nameof(fieldWrites));
    private readonly ITypeFieldInitializerReader _typeFields = typeFields ?? throw new ArgumentNullException(nameof(typeFields));

    public void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(give);
        var facts = analysis.Instructions;
        var items = new List<string>();
        void Give(int kind)
        {
            give(kind, items);
            items.Clear();
        }

        foreach (var type in facts.RuntimeTypes) items.Add(type.CanonicalName);
        Give(ProgramItemKinds.RuntimeTypes);
        foreach (var type in facts.TypeObjects) items.Add(type.CanonicalName);
        Give(ProgramItemKinds.TypeObjects);
        foreach (var type in facts.ConstructedTypes) items.Add(type.CanonicalName);
        Give(ProgramItemKinds.ConstructedTypes);
        foreach (var type in facts.AllocatedTypes) items.Add(type.CanonicalName);
        Give(ProgramItemKinds.AllocatedTypes);
        foreach (var type in facts.Types) items.Add(type.ToString());
        Give(ProgramItemKinds.Types);
        items.AddRange(_strings.Read(analysis));
        Give(5);
        foreach (var method in facts.Methods) items.Add(ProgramItemNames.Of(method));
        Give(ProgramItemKinds.CalledMethods);
        foreach (var entity in facts.Entities) items.Add(ProgramItemNames.Of(entity));
        Give(ProgramItemKinds.NamedEntities);
        foreach (var field in facts.Fields) items.Add(field.CanonicalName);
        Give(ProgramItemKinds.Fields);
        foreach (var dispatch in facts.Dispatches) items.Add(ProgramItemNames.Of(dispatch.Declaration));
        Give(ProgramItemKinds.Dispatches);
        foreach (var method in facts.CallableMethods) items.Add(method.CanonicalName);
        Give(ProgramItemKinds.CallableMethods);
        foreach (var method in facts.MethodDescriptors) items.Add(method.CanonicalName);
        Give(11);
        foreach (var field in facts.FieldDescriptors) items.Add(field.CanonicalName);
        Give(12);
        foreach (var method in facts.NativeCallbacks) items.Add(method.CanonicalName);
        Give(13);
        foreach (var site in facts.CallSites) items.Add(ProgramItemNames.Of(site));
        Give(ProgramItemKinds.CallSites);
        foreach (var requirement in analysis.Exceptions) items.Add(ProgramItemNames.Of(requirement));
        Give(ProgramItemKinds.RuntimeExceptions);
        foreach (var type in analysis.CatchTypes) items.Add(type.ToString());
        Give(16);
        foreach (var type in analysis.RequiredTypes) items.Add(type.CanonicalName);
        Give(17);
        // The fields it writes, static and instance: whether any reachable code writes a field decides whether the
        // unwritten-field folds fold every load of it, in any method.
        var instructions = analysis.Body.Body.Instructions;
        foreach (var index in _fieldWrites.Find(analysis.Body.Body))
            items.Add(CilOperands.FieldKey(instructions[index].Operand).ToString());
        Give(ProgramItemKinds.FieldWrites);
        items.AddRange(_typeFields.Read(analysis));
        Give(ProgramItemKinds.TypeFieldInitializers);
        // Whether any method makes an array with lower bounds decides how every method reads a rectangular one.
        if (instructions.Any(static instruction => instruction.Operation == CilOperation.NewBoundedRectangularArray))
            items.Add(nameof(CilOperation.NewBoundedRectangularArray));
        if (facts.RequiresTypeFacts) items.Add(nameof(facts.RequiresTypeFacts));
        if (facts.RequiresGenericArguments) items.Add(nameof(facts.RequiresGenericArguments));
        if (facts.RequiresMemberNames) items.Add(nameof(facts.RequiresMemberNames));
        if (facts.RequiresDeclaringTypes) items.Add(nameof(facts.RequiresDeclaringTypes));
        if (facts.RequiresGenericDefinitions) items.Add(nameof(facts.RequiresGenericDefinitions));
        if (facts.RequiresAssemblies) items.Add(nameof(facts.RequiresAssemblies));
        if (facts.RequiresElementTypes) items.Add(nameof(facts.RequiresElementTypes));
        if (facts.RequiresTypeAttributes) items.Add(nameof(facts.RequiresTypeAttributes));
        if (facts.RequiresInterfaces) items.Add(nameof(facts.RequiresInterfaces));
        if (facts.RequiresManifestResources) items.Add(nameof(facts.RequiresManifestResources));
        if (facts.RequiresAssemblyNames) items.Add(nameof(facts.RequiresAssemblyNames));
        if (facts.RequiresAssemblyEnumeration) items.Add(nameof(facts.RequiresAssemblyEnumeration));
        if (facts.RequiresNullableUnderlyingTypes) items.Add(nameof(facts.RequiresNullableUnderlyingTypes));
        if (facts.LooksUpUnknownDefinition) items.Add(nameof(facts.LooksUpUnknownDefinition));
        foreach (var definition in facts.LookedUpDefinitions) items.Add(nameof(facts.LookedUpDefinitions) + ":" + definition.CanonicalName);
        Give(ProgramItemKinds.Facts);
    }
}
