// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeStringBuilderMethodResolverTests
{
    [Theory]
    [InlineData(nameof(NativeStringBuilderForm.Utf16), "ConvertToNativeUni", "ConvertToManagedUni")]
    [InlineData(nameof(NativeStringBuilderForm.Utf8), "ConvertToNativeUtf8", "ConvertToManagedUtf8")]
    [InlineData(nameof(NativeStringBuilderForm.Ansi), "ConvertToNativeUtf8", "ConvertToManagedAnsi")]
    public void EachFormRunsCoreLibsConversion(string form, string toNative, string toManaged)
    {
        var methods = ConversionStubs.StringBuilders().Resolve(Enum.Parse<NativeStringBuilderForm>(form));

        Assert.Equal(toNative, methods.ToNative.Definition.Name);
        Assert.Equal(toManaged, methods.ToManaged.Definition.Name);
    }

    [Fact]
    public void ItsFinderIsRequired() =>
        Assert.Throws<ArgumentNullException>("methods", () => new NativeStringBuilderMethodResolver(null!));
}
