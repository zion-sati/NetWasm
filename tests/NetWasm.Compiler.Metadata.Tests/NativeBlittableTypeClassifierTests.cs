// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class NativeBlittableTypeClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Native");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    [Fact]
    public void NumbersAndPointersAreAndConvertedScalarsAndClassesAreNot()
    {
        var program = new Program();

        Assert.True(program.IsBlittable(Int32));
        Assert.True(program.IsBlittable(CliTypeIdentity.UnmanagedPointer(Bool)));
        Assert.True(program.IsBlittable(CliTypeIdentity.FunctionPointer(new(0, 0, 0, new(CliValueKind.Void, [])))));
        Assert.False(program.IsBlittable(Bool));
        Assert.False(program.IsBlittable(CliTypeIdentity.Named(Assembly, "", "Class", false)));
    }

    [Fact]
    public void AStructIsWhenItsLayoutIsFixedAndEveryInstanceFieldIs()
    {
        var program = new Program();

        Assert.True(program.IsBlittable(program.Add("Pair", CliTypeLayoutKind.Sequential, (Int32, false), (Bool, true))));
        Assert.False(program.IsBlittable(program.Add("Flagged", CliTypeLayoutKind.Sequential, (Int32, false), (Bool, false))));
        Assert.False(program.IsBlittable(program.Add("Auto", CliTypeLayoutKind.Auto, (Int32, false))));
    }

    [Fact]
    public void AnEnumIsItsUnderlyingType()
    {
        var program = new Program();

        Assert.True(program.IsBlittable(program.AddEnum("Color", Int32)));
        Assert.False(program.IsBlittable(program.AddEnum("Odd", Bool)));
    }

    // Only malformed metadata has one; two fields of the same struct are no cycle.
    [Fact]
    public void AStructThatContainsItselfIsNot()
    {
        var program = new Program();
        var pair = program.Add("Pair", CliTypeLayoutKind.Sequential, (Int32, false));
        var cyclic = CliTypeIdentity.Named(Assembly, "", "Cyclic", true);

        Assert.True(program.IsBlittable(program.Add("Two", CliTypeLayoutKind.Sequential, (pair, false), (pair, false))));
        Assert.False(program.IsBlittable(program.Add("Cyclic", CliTypeLayoutKind.Sequential, (cyclic, false))));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Program();

        Assert.Throws<ArgumentNullException>("definitions", () => new NativeBlittableTypeClassifier(null!, program));
        Assert.Throws<ArgumentNullException>("fields", () => new NativeBlittableTypeClassifier(program, null!));
        Assert.Throws<ArgumentNullException>("type", () => program.IsBlittable(null!));
    }

    private sealed class Program : ITypeDefinitionResolver, IFieldRepository
    {
        private readonly Dictionary<CliTypeIdentity, TypeDefinitionModel> _types = [];
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];

        public bool IsBlittable(CliTypeIdentity type) => new NativeBlittableTypeClassifier(this, this).IsBlittable(type);

        public CliTypeIdentity Add(string name, CliTypeLayoutKind layout, params (CliTypeIdentity Type, bool IsStatic)[] fields)
        {
            var type = CliTypeIdentity.Named(Assembly, "", name, true);
            var key = new EntityKey(Assembly, 0x02000001 + _types.Count);
            var keys = ImmutableArray.CreateBuilder<EntityKey>();
            foreach (var (fieldType, isStatic) in fields)
            {
                var field = new EntityKey(Assembly, 0x04000001 + _fields.Count);
                _fields.Add(field, new(field, key, "F", fieldType.StackKind, isStatic) { SignatureType = fieldType });
                keys.Add(field);
            }
            _types.Add(type, new(key, "", name, true, keys.ToImmutable(), []) { LayoutKind = layout });
            return type;
        }

        public CliTypeIdentity AddEnum(string name, CliTypeIdentity underlying)
        {
            var type = Add(name, CliTypeLayoutKind.Auto);
            _types[type] = _types[type] with { IsEnum = true, EnumUnderlyingType = underlying };
            return type;
        }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => _types[type];

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];
    }
}
