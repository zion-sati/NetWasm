// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.PlatformGuards;
using static NetWasm.Compiler.Metadata.Tests.PlatformGuards.PlatformImages;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

public sealed class PlatformFalseCallFinderTests
{
    private static ImmutableDictionary<int, int> Find(byte[] image, byte[] bytes, params ExceptionRegion[] regions)
    {
        using var reader = new PEReader(new MemoryStream(image));
        return new PlatformFalseCallFinder().Find(Snapshot(reader.GetMetadataReader()), bytes,
            RawCilReaders.Create().Read(bytes), [.. regions]);
    }

    [Theory]
    [InlineData("get_IsDynamicCodeSupported")]
    [InlineData("get_IsDynamicCodeCompiled")]
    [InlineData("get_IsMultithreadingSupported")]
    public void ACapabilityNetWasmLacksIsFalse(string member)
    {
        var calls = Find(Image("NetWasm.CoreLib", member), [0x28, 1, 0, 0, 0x0a, 0x2a]);

        Assert.Equal(0, Assert.Single(calls).Value);
    }

    // Only RuntimeFeature's static, parameterless bool getters, by member reference, are capabilities.
    [Theory]
    [InlineData("get_IsSupported", "RuntimeFeature", 0)]
    [InlineData("get_IsDynamicCodeSupported", "OtherFeature", 0)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 1)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 2)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 3)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 4)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 5)]
    [InlineData("get_IsDynamicCodeSupported", "RuntimeFeature", 6)]
    public void OnlyRuntimeFeaturesBooleanGettersAreCapabilities(string member, string type, int shape) =>
        Assert.Empty(Find(Image("NetWasm.CoreLib", member, type, shape), [0x28, 1, 0, 0, 0x0a, 0x2a]));

    // Another instruction, another table's token, and nil or out-of-range tokens are not calls of a CoreLib member.
    [Theory]
    [InlineData(new byte[] { 0x2a })]
    [InlineData(new byte[] { 0x28, 1, 0, 0, 0x06, 0x2a })]
    [InlineData(new byte[] { 0x28, 0xff, 0xff, 0xff, 0xff, 0x2a })]
    [InlineData(new byte[] { 0x28, 0, 0, 0, 0x0a, 0x2a })]
    [InlineData(new byte[] { 0x28, 0xff, 0xff, 0xff, 0x0a, 0x2a })]
    public void OnlyACallByMemberReferenceIsRead(byte[] bytes) =>
        Assert.Empty(Find(Image("NetWasm.CoreLib"), bytes));

    [Fact]
    public void ASameNamedUserTypeProvesNothing() =>
        Assert.Empty(Find(Image("UserLibrary"), [0x28, 1, 0, 0, 0x0a, 0x2a]));

    public static TheoryData<string, int> OtherOperatingSystems => new()
    {
        { "IsWindows", 0 }, { "IsWindowsVersionAtLeast", 4 }, { "IsLinux", 0 }, { "IsFreeBSD", 0 },
        { "IsFreeBSDVersionAtLeast", 4 }, { "IsAndroid", 0 }, { "IsAndroidVersionAtLeast", 4 }, { "IsIOS", 0 },
        { "IsIOSVersionAtLeast", 3 }, { "IsMacOS", 0 }, { "IsMacOSVersionAtLeast", 3 }, { "IsMacCatalyst", 0 },
        { "IsMacCatalystVersionAtLeast", 3 }, { "IsTvOS", 0 }, { "IsTvOSVersionAtLeast", 3 }, { "IsWatchOS", 0 },
        { "IsWatchOSVersionAtLeast", 3 },
    };

    [Theory]
    [MemberData(nameof(OtherOperatingSystems))]
    public void EveryOtherOperatingSystemIsFalse(string check, int arguments)
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)0x16, arguments), 0x28, 1, 0, 0, 0x0a, 0x2a];

        var calls = Find(PlatformImage("NetWasm.CoreLib",
            new PlatformMember("System", "OperatingSystem", check, Int32Parameters: arguments)), bytes);

        Assert.Equal(arguments, calls[arguments]);
    }

    // The browser and WASI are decided when the program runs; a check of another shape, another type's member, or
    // another assembly's OperatingSystem, proves nothing.
    [Theory]
    [InlineData("NetWasm.CoreLib", "IsBrowser", 0, true)]
    [InlineData("NetWasm.CoreLib", "IsWasi", 0, true)]
    [InlineData("NetWasm.CoreLib", "IsOSPlatformVersionAtLeast", 4, true)]
    [InlineData("NetWasm.CoreLib", "IsWindows", 0, false)]
    [InlineData("NetWasm.CoreLib", "IsOSPlatform", 1, true)]
    [InlineData("UserLibrary", "IsWindows", 0, true)]
    public void RunTimePlatformsAndOtherShapesProveNothing(string owner, string check, int arguments, bool returnsBool)
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)0x16, arguments), 0x28, 1, 0, 0, 0x0a, 0x2a];

        Assert.Empty(Find(PlatformImage(owner,
            new PlatformMember("System", "OperatingSystem", check, Int32Parameters: arguments, ReturnsBool: returnsBool)),
            bytes));
    }

    [Theory]
    [InlineData("windows", true)]
    [InlineData("Linux", true)]
    [InlineData("WASI", false)]
    [InlineData("browser", false)]
    public void PlatformNamesOtherThanWasiAndTheBrowserAreFalse(string platform, bool proven)
    {
        var calls = Find(PlatformImageWithStrings("NetWasm.CoreLib",
            [new("System", "OperatingSystem", "IsOSPlatform", StringParameter: true)], [platform]),
            [0x72, 1, 0, 0, 0x70, 0x28, 1, 0, 0, 0x0a, 0x2a]);

        Assert.Equal(proven ? [1] : [], calls.Values.ToArray());
    }

    // A name the call does not load just before it, one another way in can replace (a branch, a handler, a filter), a
    // token that names no user string and a string past the heap all prove nothing.
    [Fact]
    public void APlatformNameMustBeLoadedJustBeforeTheTest()
    {
        var image = PlatformImageWithStrings("NetWasm.CoreLib",
            [new("System", "OperatingSystem", "IsOSPlatform", StringParameter: true)], ["windows"]);
        byte[] loaded = [0x72, 1, 0, 0, 0x70, 0x28, 1, 0, 0, 0x0a, 0x2a];

        Assert.Empty(Find(image, [0x72, 1, 0, 0, 0x70, 0x00, 0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Empty(Find(image, [0x2b, 5, 0x72, 1, 0, 0, 0x70, 0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Empty(Find(image, loaded, Region(ExceptionRegionKind.Catch, 0, 5, 5, 1)));
        Assert.Empty(Find(image, loaded, Region(ExceptionRegionKind.Filter, 0, 5, 10, 1, filter: 5)));
        Assert.Empty(Find(image, [0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Empty(Find(image, [0x14, 0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Empty(Find(image, [0x72, 1, 0, 0, 0x0a, 0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Empty(Find(image, [0x72, 0xf0, 0xff, 0xff, 0x70, 0x28, 1, 0, 0, 0x0a, 0x2a]));
        Assert.Single(Find(image, loaded));
    }

    // RuntimeInformation.IsOSPlatform of OSPlatform's Windows, Linux, OSX or FreeBSD property, read just before it, is
    // false; another property, or one of another type, proves nothing.
    [Theory]
    [InlineData("get_Windows", "OSPlatform", true)]
    [InlineData("get_Linux", "OSPlatform", true)]
    [InlineData("get_OSX", "OSPlatform", true)]
    [InlineData("get_FreeBSD", "OSPlatform", true)]
    [InlineData("get_Browser", "OSPlatform", false)]
    [InlineData("get_Windows", "OtherPlatform", false)]
    public void OtherOSPlatformPropertiesAreFalse(string property, string type, bool proven)
    {
        var image = PlatformImage("NetWasm.CoreLib",
            new PlatformMember("System.Runtime.InteropServices", "RuntimeInformation", "IsOSPlatform", OSPlatformParameter: true),
            new PlatformMember("System.Runtime.InteropServices", type, property, ReturnsOSPlatform: true));

        var calls = Find(image, [0x28, 2, 0, 0, 0x0a, 0x28, 1, 0, 0, 0x0a, 0x2a]);

        Assert.Equal(proven ? [1] : [], calls.Values.ToArray());
    }
}
