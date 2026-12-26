// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class BranchLabel
    {
        private const int Unknown = int.MinValue;

        private int _stackDepth = Unknown;
        private int _continuationStackDepth = Unknown;
        private List<BranchFixup>? _forwardFixups;

        internal int LabelIndex { get; set; } = Unknown;

        internal bool HasRuntimeLabel => LabelIndex != Unknown;

        internal int TargetIndex { get; private set; } = Unknown;

        internal bool IsMarked => TargetIndex != Unknown;

        internal RuntimeLabel ToRuntimeLabel() => new(TargetIndex, _continuationStackDepth, _stackDepth);

        internal void Mark(InstructionList instructions)
        {
            if (IsMarked)
            {
                throw new InvalidOperationException(
                    "An interpreted branch label was marked more than once.");
            }

            TargetIndex = instructions.Count;
            _stackDepth = instructions.CurrentStackDepth;
            _continuationStackDepth = instructions.CurrentContinuationsDepth;
            if (_forwardFixups is null)
            {
                return;
            }

            foreach (var fixup in _forwardFixups)
            {
                Fixup(instructions, fixup);
            }
            _forwardFixups = null;
        }

        internal void AddBranch(
            InstructionList instructions,
            int instructionIndex,
            int targetStackDepth)
        {
            var fixup = new BranchFixup(instructionIndex, targetStackDepth);
            if (IsMarked)
            {
                Fixup(instructions, fixup);
                return;
            }

            _forwardFixups ??= new List<BranchFixup>();
            _forwardFixups.Add(fixup);
        }

        private void Fixup(InstructionList instructions, BranchFixup fixup)
        {
            if (fixup.TargetStackDepth != _stackDepth)
            {
                throw new InvalidOperationException(
                    "Interpreted control-flow paths have inconsistent stack depths.");
            }
            instructions.FixupBranch(
                fixup.InstructionIndex,
                TargetIndex - fixup.InstructionIndex);
        }

        private readonly struct BranchFixup(int instructionIndex, int targetStackDepth)
        {
            internal int InstructionIndex { get; } = instructionIndex;

            internal int TargetStackDepth { get; } = targetStackDepth;
        }
    }
}
