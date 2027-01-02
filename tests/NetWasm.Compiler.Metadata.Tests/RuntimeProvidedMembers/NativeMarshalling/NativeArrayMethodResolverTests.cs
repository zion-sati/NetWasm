// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeArrayMethodResolverTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    [Theory]
    [InlineData(nameof(NativeArrayElementForm.Blittable), "i8, BlittableArrayMarshaler`1<i8>")]
    [InlineData(nameof(NativeArrayElementForm.Boolean32), "bool, BoolMarshaler`1<i4>")]
    [InlineData(nameof(NativeArrayElementForm.Boolean8), "bool, BoolMarshaler`1<u1>")]
    [InlineData(nameof(NativeArrayElementForm.AnsiChar), "char, AnsiCharArrayMarshaler")]
    [InlineData(nameof(NativeArrayElementForm.Utf8String), "string, LPSTRArrayElementMarshaler")]
    [InlineData(nameof(NativeArrayElementForm.Utf16String), "string, LPWSTRMarshaler")]
    public void EachElementFormRunsCoreLibsConversionWithItsMarshaler(string form, string arguments)
    {
        var methods = ConversionStubs.Arrays().Resolve(CliTypeIdentity.Primitive("i8", CliValueKind.I8),
            Enum.Parse<NativeArrayElementForm>(form));

        Assert.Equal(
            [$"ConvertArraySpaceToNative<{arguments}>", $"ConvertArrayContentsToUnmanaged<{arguments}>",
                $"ConvertArrayContentsToManaged<{arguments}>", $"ClearArrayNative<{arguments}>"],
            new[] { methods.Space, methods.ToNative, methods.ToManaged, methods.Free }.Select(ConversionStubs.Call));
        // Only strings are pointers to memory of their own.
        Assert.Equal(form.EndsWith("String", StringComparison.Ordinal) ? $"FreeArrayContents<{arguments}>" : null,
            methods.FreeContents is { } free ? ConversionStubs.Call(free) : null);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var none = new None();

        Assert.Throws<ArgumentNullException>("methods", () => new NativeArrayMethodResolver(null!, none, Snapshot));
        Assert.Throws<ArgumentNullException>("types", () => new NativeArrayMethodResolver(none, null!, Snapshot));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeArrayMethodResolver(none, none, null!));
    }

    private sealed class None : INativeMarshallingMethodFinder, ITypeFinderFactory
    {
        public MethodInstanceModel Find(string typeName, string name, int? genericArity = null, int? parameterCount = null) =>
            throw new InvalidOperationException();

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => throw new InvalidOperationException();
    }
}
