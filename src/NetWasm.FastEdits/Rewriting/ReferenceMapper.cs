// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using Mono.Cecil;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Finds for what a body in one assembly names the same in another one that defines the same. What it defines itself is found by
/// the names of the outlines, the rest is imported.
/// </summary>
/// <param name="from">The tokens of the assembly that the body is from, by name.</param>
/// <param name="to">Those of the other one.</param>
internal sealed class ReferenceMapper(ModuleDefinition into, FrozenDictionary<string, int> from, FrozenDictionary<string, int> to)
{
    private readonly FrozenDictionary<int, string> _names = from.ToFrozenDictionary(static name => name.Value, static name => name.Key);
    private readonly GenericParameters _parameters = new(into);

    public TypeReference Map(TypeReference type)
    {
        switch (type)
        {
            case TypeDefinition definition:
                return (TypeDefinition)Find(definition);
            case GenericParameter parameter:
                return _parameters.Get(parameter.Type, parameter.Position);
            case GenericInstanceType instance:
                var generic = new GenericInstanceType(Map(instance.ElementType));
                foreach (var argument in instance.GenericArguments) generic.GenericArguments.Add(Map(argument));
                return generic;
            case ArrayType { IsVector: true } array:
                return new ArrayType(Map(array.ElementType));
            case ArrayType array:
                var copy = new ArrayType(Map(array.ElementType), array.Rank);
                for (var i = 0; i < array.Rank; i++) copy.Dimensions[i] = array.Dimensions[i];
                return copy;
            case ByReferenceType reference:
                return new ByReferenceType(Map(reference.ElementType));
            case PointerType pointer:
                return new PointerType(Map(pointer.ElementType));
            case PinnedType pinned:
                return new PinnedType(Map(pinned.ElementType));
            case RequiredModifierType modified:
                return new RequiredModifierType(Map(modified.ModifierType), Map(modified.ElementType));
            // A function pointer, or what C# does not write.
            case TypeSpecification:
                throw new BuildNeededException($"A method uses {type.FullName}.");
            default:
                return into.ImportReference(type);
        }
    }

    public MethodReference Map(MethodReference method)
    {
        switch (method)
        {
            case MethodDefinition definition:
                return (MethodDefinition)Find(definition);
            case GenericInstanceMethod instance:
                var generic = new GenericInstanceMethod(Map(instance.ElementMethod));
                foreach (var argument in instance.GenericArguments) generic.GenericArguments.Add(Map(argument));
                return generic;
        }
        var copy = new MethodReference(method.Name, Map(method.ReturnType), Map(method.DeclaringType))
        {
            HasThis = method.HasThis,
            ExplicitThis = method.ExplicitThis,
            CallingConvention = method.CallingConvention,
        };
        foreach (var _ in method.GenericParameters) copy.GenericParameters.Add(new GenericParameter(copy));
        foreach (var parameter in method.Parameters) copy.Parameters.Add(new ParameterDefinition(Map(parameter.ParameterType)));
        return copy;
    }

    public FieldReference Map(FieldReference field) =>
        field is FieldDefinition definition ? (FieldDefinition)Find(definition) : new FieldReference(field.Name, Map(field.FieldType), Map(field.DeclaringType));

    private IMetadataTokenProvider Find(IMetadataTokenProvider definition) => into.LookupToken(to[_names[definition.MetadataToken.ToInt32()]]);

    // A generic parameter is only a number in a signature and in a body, so any with that number will do.
    private sealed class GenericParameters
    {
        private readonly TypeReference _type;
        private readonly MethodReference _method;

        public GenericParameters(ModuleDefinition module)
        {
            _type = new("", "_", module, module);
            _method = new("_", module.TypeSystem.Void, _type);
        }

        public GenericParameter Get(GenericParameterType kind, int position)
        {
            var (owner, parameters) = kind == GenericParameterType.Method
                ? ((IGenericParameterProvider)_method, (IList<GenericParameter>)_method.GenericParameters)
                : (_type, _type.GenericParameters);
            while (parameters.Count <= position) parameters.Add(new GenericParameter(owner));
            return parameters[position];
        }
    }
}
