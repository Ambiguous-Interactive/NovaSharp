namespace WallstopStudios.NovaSharp.Interpreter.Execution.Scopes
{
    using System;
    using System.Collections.Generic;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Statements;

    /// <summary>
    /// Represents a single lexical block during compilation and tracks the locals, labels, and gotos declared within it.
    /// </summary>
    /// <remarks>
    /// Lua 5.4 (§3.3.4 and §3.5) requires that blocks record the locals that are live when a <c>goto</c> crosses block
    /// boundaries. This helper mirrors that behaviour so the compiler can reject invalid jumps and emit correct lifetime data.
    /// </remarks>
    internal class BuildTimeScopeBlock
    {
        /// <summary>
        /// Gets the parent block, or <c>null</c> for the root function body.
        /// </summary>
        internal BuildTimeScopeBlock Parent { get; private set; }

        /// <summary>
        /// Gets the child blocks nested inside the current lexical region.
        /// </summary>
        internal List<BuildTimeScopeBlock> ChildNodes { get; private set; }

        /// <summary>
        /// Gets the runtime metadata produced for this block once locals are resolved.
        /// </summary>
        internal RuntimeScopeBlock ScopeBlock { get; private set; }

        private readonly Dictionary<string, SymbolRef> _definedNames = new(StringComparer.Ordinal);
        private readonly List<SymbolRef> _localsInOrder = new();
        private readonly List<SymbolRef> _toBeClosed = new();

        /// <summary>
        /// Renames the most recently declared symbol so a re-declaration in the same block can coexist (needed for goto validation).
        /// </summary>
        /// <param name="name">Original name of the local.</param>
        internal void Rename(string name)
        {
            if (!_definedNames.Remove(name, out SymbolRef sref))
            {
                return;
            }

            using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
            sb.Append('@');
            sb.Append(name);
            sb.Append('_');
            sb.Append(Guid.NewGuid().ToString("N"));
            _definedNames[sb.ToString()] = sref;
        }

        /// <summary>
        /// Initializes a block node and associates it with its parent.
        /// </summary>
        /// <param name="parent">Parent block, or <c>null</c> for the root frame.</param>
        internal BuildTimeScopeBlock(BuildTimeScopeBlock parent)
        {
            Parent = parent;
            ChildNodes = new List<BuildTimeScopeBlock>();
            ScopeBlock = new RuntimeScopeBlock();
        }

        /// <summary>
        /// Creates a child block and makes it the tail of the nested tree.
        /// </summary>
        /// <returns>The newly created block.</returns>
        internal BuildTimeScopeBlock AddChild()
        {
            BuildTimeScopeBlock block = new(this);
            ChildNodes.Add(block);
            return block;
        }

        /// <summary>
        /// Looks up a local by name within the current block only.
        /// </summary>
        /// <param name="name">Local name.</param>
        /// <returns>The matching symbol or <c>null</c>.</returns>
        internal SymbolRef Find(string name)
        {
            return _definedNames.GetOrDefault(name);
        }

        /// <summary>
        /// Declares a local inside the block, preserving insertion order so slots can be assigned deterministically.
        /// </summary>
        /// <param name="name">Local name.</param>
        /// <param name="attributes">Attributes assigned to the symbol.</param>
        /// <returns>The declared symbol.</returns>
        internal SymbolRef Define(string name, SymbolRefAttributes attributes)
        {
            SymbolRef l = SymbolRef.Local(name, -1, attributes);
            _definedNames.Add(name, l);
            _localsInOrder.Add(l);

            if ((attributes & SymbolRefAttributes.ToBeClosed) != 0)
            {
                _toBeClosed.Add(l);
            }

            return l;
        }

        /// <summary>
        /// Assigns stack slots to all locals in the block and propagates metadata to child blocks.
        /// </summary>
        /// <param name="buildTimeScopeFrame">Frame that owns the locals.</param>
        /// <returns>The highest slot index that remains live after visiting this block.</returns>
        internal int ResolveLRefs(BuildTimeScopeFrame buildTimeScopeFrame)
        {
            int firstVal = -1;
            int lastVal = -1;

            foreach (SymbolRef lref in _localsInOrder)
            {
                int pos = buildTimeScopeFrame.AllocVar(lref);

                if (firstVal < 0)
                {
                    firstVal = pos;
                }

                lastVal = pos;
            }

            ScopeBlock.From = firstVal;
            ScopeBlock.ToInclusive = ScopeBlock.To = lastVal;

            if (firstVal < 0)
            {
                ScopeBlock.From = buildTimeScopeFrame.GetPosForNextVar();
            }

            foreach (BuildTimeScopeBlock child in ChildNodes)
            {
                ScopeBlock.ToInclusive = Math.Max(
                    ScopeBlock.ToInclusive,
                    child.ResolveLRefs(buildTimeScopeFrame)
                );
            }

            if (_toBeClosed.Count > 0)
            {
                ScopeBlock.ToBeClosed = _toBeClosed.ToArray();
            }
            else
            {
                ScopeBlock.ToBeClosed = Array.Empty<SymbolRef>();
            }

            if (_localLabels != null)
            {
                foreach (LabelStatement label in _localLabels.Values)
                {
                    label.SetScope(ScopeBlock);
                }
            }

            return ScopeBlock.ToInclusive;
        }

        private List<GotoStatement> _pendingGotos;
        private Dictionary<string, LabelStatement> _localLabels;

        /// <summary>
        /// Labels declared since the block's last non-void statement. When the block's statement
        /// list then ends at anything but <c>until</c>, they are its last statements and lie
        /// outside the scope of the block's locals (Lua 5.4 §3.5; <c>createlabel</c> with
        /// <c>block_follow(ls, 0)</c> in every reference <c>lparser.c</c> from 5.2 on).
        /// </summary>
        private List<LabelStatement> _trailingLabels;

        /// <summary>
        /// Called when a non-void statement (anything but a label or <c>;</c>) has finished
        /// parsing in this block, so no earlier label can be among the block's last statements.
        /// </summary>
        internal void MarkNonVoidStatement()
        {
            _trailingLabels?.Clear();
        }

        /// <summary>
        /// Called when the block's statement list ends. Labels followed only by void statements
        /// are last in the block, unless <c>until</c> ends it: the loop condition still sees the
        /// block's locals, so those labels stay in their scope.
        /// </summary>
        /// <param name="endsAtUntil">Whether the statement list ends at <c>until</c>.</param>
        internal void EndStatementList(bool endsAtUntil)
        {
            if (_trailingLabels == null)
            {
                return;
            }

            if (!endsAtUntil)
            {
                foreach (LabelStatement label in _trailingLabels)
                {
                    label.MarkLastInBlock();
                }
            }

            _trailingLabels.Clear();
        }

        /// <summary>
        /// Registers a label so subsequent gotos can reference it, validating duplicates per Lua 5.4 §3.3.4.
        /// </summary>
        /// <param name="label">Label being declared.</param>
        /// <param name="version">Target Lua version for version-specific validation.</param>
        /// <exception cref="SyntaxErrorException">Thrown when a label is defined twice in the same scope.</exception>
        /// <remarks>
        /// In Lua 5.2/5.3, labels can be shadowed in nested blocks.
        /// In Lua 5.4+, labels cannot shadow visible labels anywhere in the function.
        /// See: https://www.lua.org/manual/5.4/manual.html#8 ("Goto labels cannot shadow visible labels")
        /// </remarks>
        internal void DefineLabel(LabelStatement label, LuaCompatibilityVersion version)
        {
            _localLabels ??= new Dictionary<string, LabelStatement>(StringComparer.Ordinal);

            // Check for duplicate in the current block (always an error)
            if (_localLabels.TryGetValue(label.Label, out LabelStatement existing))
            {
                throw new SyntaxErrorException(
                    label.NameToken,
                    "label '{0}' already defined on line {1}",
                    label.Label,
                    existing.SourceRef.FromLine
                );
            }

            // Lua 5.4+ prohibits shadowing visible labels in parent blocks
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                LabelStatement visibleLabel = FindLabelInParentBlocks(label.Label);
                if (visibleLabel != null)
                {
                    throw new SyntaxErrorException(
                        label.NameToken,
                        "label '{0}' already defined on line {1}",
                        label.Label,
                        visibleLabel.SourceRef.FromLine
                    );
                }
            }

            _localLabels.Add(label.Label, label);
            label.SetDeclaringBlock(this, _localsInOrder.Count);

            _trailingLabels ??= new List<LabelStatement>();
            _trailingLabels.Add(label);
        }

        /// <summary>
        /// Searches parent blocks for a label with the specified name.
        /// </summary>
        /// <param name="labelName">The label name to search for.</param>
        /// <returns>The first matching label found in a parent block, or <c>null</c> if none exists.</returns>
        private LabelStatement FindLabelInParentBlocks(string labelName)
        {
            for (BuildTimeScopeBlock parent = Parent; parent != null; parent = parent.Parent)
            {
                if (
                    parent._localLabels != null
                    && parent._localLabels.TryGetValue(labelName, out LabelStatement existing)
                )
                {
                    return existing;
                }
            }

            return null;
        }

        /// <summary>
        /// Records a <c>goto</c> encountered inside the block so it can be bound to a label after parsing finishes.
        /// </summary>
        /// <param name="gotostat">The jump statement.</param>
        internal void RegisterGoto(GotoStatement gotostat)
        {
            if (_pendingGotos == null)
            {
                _pendingGotos = new List<GotoStatement>();
            }

            gotostat.SetDeclaringBlock(this);

            _pendingGotos.Add(gotostat);
            gotostat.SetDefinedVars(_localsInOrder.Count);
        }

        /// <summary>
        /// Links pending gotos with their target labels or bubbles them up to the parent block when the label is not local.
        /// </summary>
        /// <param name="version">Target Lua version, which selects the scope error's wording.</param>
        /// <exception cref="SyntaxErrorException">Thrown when a goto skips over locals or when the label is missing.</exception>
        internal void ResolveGotos(LuaCompatibilityVersion version)
        {
            if (_pendingGotos == null)
            {
                return;
            }

            foreach (GotoStatement gotostat in _pendingGotos)
            {
                if (
                    _localLabels != null
                    && _localLabels.TryGetValue(gotostat.Label, out LabelStatement label)
                )
                {
                    if (label.LocalsInScope > gotostat.DefinedVarsCount)
                    {
                        // Like reference Lua, name the first local the jump would enter.
                        throw new SyntaxErrorException(
                            gotostat.GotoToken,
                            version >= LuaCompatibilityVersion.Lua55
                                ? "<goto {0}> at line {1} jumps into the scope of '{2}'"
                                : "<goto {0}> at line {1} jumps into the scope of local '{2}'",
                            gotostat.Label,
                            gotostat.GotoToken.fromLine,
                            _localsInOrder[gotostat.DefinedVarsCount].Name
                        );
                    }

                    label.RegisterGoto(gotostat);
                }
                else
                {
                    if (Parent == null)
                    {
                        throw new SyntaxErrorException(
                            gotostat.GotoToken,
                            "no visible label '{0}' for <goto> at line {1}",
                            gotostat.Label,
                            gotostat.GotoToken.fromLine
                        );
                    }

                    Parent.RegisterGoto(gotostat);
                }
            }

            _pendingGotos.Clear();
        }
    }
}
