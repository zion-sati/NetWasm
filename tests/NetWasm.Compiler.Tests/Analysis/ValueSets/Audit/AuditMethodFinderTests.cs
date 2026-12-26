// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Audit;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Audit;

public sealed class AuditMethodFinderTests
{
    [Fact]
    public void FindsCoreLibsMethodOnce()
    {
        var core = new Core();
        var finder = new AuditMethodFinder(core, core, "Fail");
        var found = finder.Find();
        Assert.Equal((Core.Fail, "System.Runtime.CompilerServices.ValueSetAudit"), (found.Definition, found.DeclaringType.FullName));
        Assert.Same(found, finder.Find());
        Assert.Equal(1, core.Finds);
    }

    private sealed class Core : ITypeFinder, IMethodRepository
    {
        private static readonly MethodDefinitionModel Other = Method(91, "Other", Program, isStatic: true, NoResult).Definition;

        public static readonly MethodDefinitionModel Fail = Method(90, "Fail", Program, isStatic: true, NoResult, AnyObject).Definition;

        public int Finds { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Finds++;
            var split = fullName.LastIndexOf('.');
            return new(new(new("Values"), 0x02000020), fullName[..split], fullName[(split + 1)..], false, [], [Other.Key, Fail.Key]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => key == Fail.Key ? Fail : Other;
    }
}
