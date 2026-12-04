// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Tests;

// Attributes whose equal instances can hash apart on NetWasm. Desktop's Attribute.Equals and Attribute.GetHashCode read
// an instance's fields through reflection; NetWasm's are the instance's identity. An attribute that defines Equals by
// value therefore needs a GetHashCode of its own that does not return to Attribute's, which upstream's sources often
// do (`GetHashCode() => base.GetHashCode()`). For each attribute type that overrides Equals, the GetHashCode it runs
// (its own or the nearest base's below System.Attribute) must exist and must not call System.Attribute.GetHashCode.
internal static class AttributeHashCodeAudit
{
    private const string AttributeType = "System.Attribute";

    private static readonly IReadOnlyDictionary<short, OperandType> OperandTypes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value, code => code.OperandType);

    // The attribute types that hash equal instances apart, as "Assembly: Type", sorted.
    public static IReadOnlyList<string> Find(IEnumerable<string> assemblyPaths)
    {
        var modules = assemblyPaths.Select(path => new Module(path)).ToList();
        try
        {
            var types = new Dictionary<string, (Module Module, TypeDefinitionHandle Handle)>(StringComparer.Ordinal);
            foreach (var module in modules)
            {
                foreach (var handle in module.Reader.TypeDefinitions)
                {
                    types.TryAdd(module.FullName(handle), (module, handle));
                }
            }

            var found = new List<string>();
            foreach (var module in modules)
            {
                foreach (var handle in module.Reader.TypeDefinitions)
                {
                    if (module.DeclaredMethod(handle, "Equals", 1) is null ||
                        !DerivesFromAttribute(types, module, handle) ||
                        HashesByValue(types, module, handle))
                    {
                        continue;
                    }

                    found.Add($"{module.Name}: {module.FullName(handle)}");
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }
        finally
        {
            foreach (var module in modules)
            {
                module.Dispose();
            }
        }
    }

    private static bool DerivesFromAttribute(
        Dictionary<string, (Module Module, TypeDefinitionHandle Handle)> types,
        Module module,
        TypeDefinitionHandle handle)
    {
        for (var baseName = module.BaseName(handle); baseName is not null;)
        {
            if (baseName == AttributeType)
            {
                return true;
            }

            if (!types.TryGetValue(baseName, out var next))
            {
                return false;
            }

            baseName = next.Module.BaseName(next.Handle);
        }

        return false;
    }

    // The GetHashCode the type runs, its own or the nearest base's below System.Attribute, exists and does not call
    // System.Attribute.GetHashCode.
    private static bool HashesByValue(
        Dictionary<string, (Module Module, TypeDefinitionHandle Handle)> types,
        Module module,
        TypeDefinitionHandle handle)
    {
        while (true)
        {
            if (module.DeclaredMethod(handle, "GetHashCode", 0) is { } method)
            {
                return !module.CallsAttributeGetHashCode(method);
            }

            var baseName = module.BaseName(handle);
            if (baseName is null or AttributeType || !types.TryGetValue(baseName, out var next))
            {
                return false;
            }

            (module, handle) = next;
        }
    }

    private sealed class Module : IDisposable
    {
        private readonly PEReader _pe;

        public Module(string path)
        {
            _pe = new PEReader(File.OpenRead(path));
            Reader = _pe.GetMetadataReader();
            Name = Reader.GetString(Reader.GetAssemblyDefinition().Name);
        }

        public MetadataReader Reader { get; }

        public string Name { get; }

        public string FullName(TypeDefinitionHandle handle)
        {
            var type = Reader.GetTypeDefinition(handle);
            var name = Reader.GetString(type.Name);
            var declaring = type.GetDeclaringType();
            if (!declaring.IsNil)
            {
                return FullName(declaring) + "+" + name;
            }

            var space = Reader.GetString(type.Namespace);
            return space.Length == 0 ? name : space + "." + name;
        }

        public string? BaseName(TypeDefinitionHandle handle)
        {
            var baseType = Reader.GetTypeDefinition(handle).BaseType;
            if (baseType.IsNil)
            {
                // System.Object, interfaces and <Module>.
                return null;
            }

            switch (baseType.Kind)
            {
                case HandleKind.TypeDefinition:
                    return FullName((TypeDefinitionHandle)baseType);
                case HandleKind.TypeReference:
                    var reference = Reader.GetTypeReference((TypeReferenceHandle)baseType);
                    var space = Reader.GetString(reference.Namespace);
                    var name = Reader.GetString(reference.Name);
                    return space.Length == 0 ? name : space + "." + name;
                default:
                    // A generic base instantiation: attributes do not derive from one.
                    return null;
            }
        }

        // The type's own virtual instance method of that name and parameter count.
        public MethodDefinitionHandle? DeclaredMethod(TypeDefinitionHandle handle, string name, int parameterCount)
        {
            foreach (var methodHandle in Reader.GetTypeDefinition(handle).GetMethods())
            {
                var method = Reader.GetMethodDefinition(methodHandle);
                if ((method.Attributes & MethodAttributes.Virtual) != 0 &&
                    (method.Attributes & MethodAttributes.Static) == 0 &&
                    Reader.StringComparer.Equals(method.Name, name) &&
                    method.DecodeSignature(SignatureCounter.Instance, null).ParameterTypes.Length == parameterCount)
                {
                    return methodHandle;
                }
            }

            return null;
        }

        public bool CallsAttributeGetHashCode(MethodDefinitionHandle handle)
        {
            var rva = Reader.GetMethodDefinition(handle).RelativeVirtualAddress;
            if (rva == 0)
            {
                return false;
            }

            var il = _pe.GetMethodBody(rva).GetILReader();
            while (il.RemainingBytes > 0)
            {
                short value = il.ReadByte();
                if (value == 0xFE)
                {
                    value = unchecked((short)(0xFE00 | il.ReadByte()));
                }

                var operand = OperandTypes[value];
                if (operand == OperandType.InlineMethod)
                {
                    var token = MetadataTokens.EntityHandle(il.ReadInt32());
                    if (IsAttributeGetHashCode(token))
                    {
                        return true;
                    }

                    continue;
                }

                Skip(ref il, operand);
            }

            return false;
        }

        public void Dispose() => _pe.Dispose();

        private bool IsAttributeGetHashCode(EntityHandle token)
        {
            switch (token.Kind)
            {
                case HandleKind.MemberReference:
                    var member = Reader.GetMemberReference((MemberReferenceHandle)token);
                    return Reader.StringComparer.Equals(member.Name, "GetHashCode") &&
                        member.Parent.Kind == HandleKind.TypeReference &&
                        TypeReferenceName((TypeReferenceHandle)member.Parent) == AttributeType;
                case HandleKind.MethodDefinition:
                    var method = Reader.GetMethodDefinition((MethodDefinitionHandle)token);
                    return Reader.StringComparer.Equals(method.Name, "GetHashCode") &&
                        FullName(method.GetDeclaringType()) == AttributeType;
                default:
                    return false;
            }
        }

        private string TypeReferenceName(TypeReferenceHandle handle)
        {
            var reference = Reader.GetTypeReference(handle);
            var space = Reader.GetString(reference.Namespace);
            var name = Reader.GetString(reference.Name);
            return space.Length == 0 ? name : space + "." + name;
        }

        private static void Skip(ref BlobReader il, OperandType operand)
        {
            switch (operand)
            {
                case OperandType.InlineNone:
                    return;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    il.Offset += 1;
                    return;
                case OperandType.InlineVar:
                    il.Offset += 2;
                    return;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    il.Offset += 8;
                    return;
                case OperandType.InlineSwitch:
                    var count = il.ReadInt32();
                    il.Offset += 4 * count;
                    return;
                default:
                    // InlineBrTarget, InlineField, InlineI, InlineSig, InlineString, InlineTok, InlineType,
                    // ShortInlineR: four bytes.
                    il.Offset += 4;
                    return;
            }
        }
    }

    // Decodes a signature only for its parameter count.
    private sealed class SignatureCounter : ISignatureTypeProvider<int, object?>
    {
        public static readonly SignatureCounter Instance = new();

        public int GetArrayType(int elementType, ArrayShape shape) => 0;
        public int GetByReferenceType(int elementType) => 0;
        public int GetFunctionPointerType(MethodSignature<int> signature) => 0;
        public int GetGenericInstantiation(int genericType, System.Collections.Immutable.ImmutableArray<int> typeArguments) => 0;
        public int GetGenericMethodParameter(object? genericContext, int index) => 0;
        public int GetGenericTypeParameter(object? genericContext, int index) => 0;
        public int GetModifiedType(int modifier, int unmodifiedType, bool isRequired) => 0;
        public int GetPinnedType(int elementType) => 0;
        public int GetPointerType(int elementType) => 0;
        public int GetPrimitiveType(PrimitiveTypeCode typeCode) => 0;
        public int GetSZArrayType(int elementType) => 0;
        public int GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => 0;
        public int GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => 0;
        public int GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => 0;
    }
}
