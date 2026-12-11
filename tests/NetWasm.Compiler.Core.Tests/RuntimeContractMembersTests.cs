// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// A member the compiler's contract names is the one candidate that matches; a library without it, or with two, fails the
// build as a runtime contract naming the type and the member.
public sealed class RuntimeContractMembersTests
{
    [Fact]
    public void TheOneMatchingCandidateIsTheMember()
    {
        string[] methods = ["Equals", "GetValueHashCode", "ToString"];

        Assert.Equal("GetValueHashCode", methods.ContractMember(static name => name.StartsWith('G'), "System.Object", "GetValueHashCode"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AMissingOrRepeatedMemberFailsAsARuntimeContract(int copies)
    {
        string[] methods = ["GetNullReferenceException", .. Enumerable.Repeat("GetOverflowException", copies)];

        var error = Assert.Throws<CompilerException>(() => methods.ContractMember(
            static name => name == "GetOverflowException", "System.RuntimeExceptionHelpers", "GetOverflowException"));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Equal("System.RuntimeExceptionHelpers must define exactly one 'GetOverflowException'", error.Diagnostic.Message);
    }

    [Fact]
    public void TheMessageNamesTheShapeWhereOneIsGiven()
    {
        var error = Assert.Throws<CompilerException>(() => Array.Empty<string>().ContractMember(
            static _ => true, "System.Threading.Monitor", "Exit", "of 1 parameter(s)"));

        Assert.Equal("System.Threading.Monitor must define exactly one 'Exit' of 1 parameter(s)", error.Diagnostic.Message);
    }

    // A second match is enough to fail: the candidates after it are not read.
    [Fact]
    public void ASecondMatchStopsTheSearch()
    {
        var read = 0;
        IEnumerable<int> Candidates()
        {
            for (var index = 0; index < 4; index++)
            {
                read++;
                yield return 1;
            }
        }

        Assert.Throws<CompilerException>(() => Candidates().ContractMember(static value => value == 1, "T", "M"));
        Assert.Equal(2, read);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        string[] methods = ["M"];
        Assert.Throws<ArgumentNullException>(() => ((string[])null!).ContractMember(static _ => true, "T", "M"));
        Assert.Throws<ArgumentNullException>(() => methods.ContractMember(null!, "T", "M"));
        Assert.Throws<ArgumentException>(() => methods.ContractMember(static _ => true, " ", "M"));
        Assert.Throws<ArgumentException>(() => methods.ContractMember(static _ => true, "T", ""));
    }
}
