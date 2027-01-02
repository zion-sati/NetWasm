// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateFieldFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("Fields");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private readonly Program _program = new();

    [Fact]
    public void AStructureWithADelegateNativeCodeCanCallIsFound()
    {
        Assert.True(Finds(_program.Type(Int32, _program.Callable)));
        Assert.True(Finds(_program.Type(CliTypeIdentity.Modified(_program.Callable, Int32, isRequired: false))));
        Assert.False(Finds(_program.Type(Int32, _program.Uncallable)));
        Assert.False(Finds());
    }

    // Marshal's structure members convert the instance fields of types with a layout, and the core library's hold no delegate.
    [Fact]
    public void OnlyWhatAProgramCanMarshalCounts()
    {
        var type = _program.Type(_program.Callable);

        Assert.False(Finds(type with { LayoutKind = CliTypeLayoutKind.Auto }));
        Assert.False(Finds(type with { IsInterface = true }));
        Assert.False(Finds(type with { IsEnum = true }));
        Assert.False(Finds(type with { Key = new(new(CoreLibrary.Name), type.Key.MetadataToken) }));
        _program.MakeStatic();
        Assert.False(Finds(type));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("delegates", () => new NativeDelegateFieldFinder(null!, _program));
        Assert.Throws<ArgumentNullException>("fields", () => new NativeDelegateFieldFinder(_program, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeDelegateFieldFinder(_program, _program).Finds(null!));
    }

    private bool Finds(params TypeDefinitionModel[] types) =>
        new NativeDelegateFieldFinder(_program, _program).Finds(new([], Assembly, [.. types], [], []));

    // Two delegate types, and structures with fields of given types.
    private sealed class Program : INativeDelegateTypeFinder, IFieldRepository
    {
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];

        internal CliTypeIdentity Callable { get; } = CliTypeIdentity.Named(Assembly, "", "Callable", isValueType: false);
        internal CliTypeIdentity Uncallable { get; } = CliTypeIdentity.Named(Assembly, "", "Uncallable", isValueType: false);

        internal TypeDefinitionModel Type(params CliTypeIdentity[] fields)
        {
            var type = new EntityKey(Assembly, 0x02000001);
            var keys = fields.Select(field =>
            {
                var key = new EntityKey(Assembly, 0x04000001 + _fields.Count);
                _fields.Add(key, new(key, type, "field", field, false));
                return key;
            });
            return new(type, "", "Structure", true, [.. keys], []) { LayoutKind = CliTypeLayoutKind.Sequential };
        }

        internal void MakeStatic()
        {
            foreach (var (key, field) in _fields.ToArray())
                _fields[key] = field with { IsStatic = true };
        }

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];

        public MethodDefinitionModel? Find(CliTypeIdentity type)
        {
            var key = new EntityKey(Assembly, 0x06000001);
            return type.Equals(Callable) || type.Equals(Uncallable)
                ? new(key, key, "Invoke", false, new(CliValueKind.Void, []), 0) { NativeDelegateCallback = type.Equals(Callable) ? key : null }
                : null;
        }
    }
}
