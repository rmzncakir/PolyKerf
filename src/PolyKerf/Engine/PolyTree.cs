/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2024                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)            *
*******************************************************************************/

using System.Collections;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>A node of a solution tree: a closed path, and as children the paths directly inside it.</summary>
internal abstract class PolyPath(PolyPath? parent) : IEnumerable<PolyPath>
{
    private readonly List<PolyPath> _children = [];

    public PolyPath? Parent { get; } = parent;

    public int Count => _children.Count;

    public int Level
    {
        get
        {
            int result = 0;

            for (PolyPath? p = Parent; p is not null; p = p.Parent) result++;

            return result;
        }
    }

    /// <summary>Whether the path is a hole. The root, at level 0, isn't one.</summary>
    public bool IsHole => Level is var level && level != 0 && (level & 1) == 0;

    public PolyPath this[int index] => _children[index];

    public PolyPath AddChild(Path64 path)
    {
        PolyPath child = NewChild(path);
        _children.Add(child);
        return child;
    }

    public void Clear() => _children.Clear();

    public IEnumerator<PolyPath> GetEnumerator() => _children.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    protected abstract PolyPath NewChild(Path64 path);
}

/// <summary>A solution tree with integer coordinates.</summary>
internal sealed class PolyTree64 : PolyPath
{
    public PolyTree64() : base(null) => Polygon = [];

    private PolyTree64(PolyPath parent, Path64 path) : base(parent) => Polygon = path;

    public Path64 Polygon { get; }

    protected override PolyPath NewChild(Path64 path) => new PolyTree64(this, path);
}

/// <summary>A solution tree with floating point coordinates.</summary>
internal sealed class PolyTreeD : PolyPath
{
    private DecimalScale _scale;

    public PolyTreeD() : base(null) => Polygon = [];

    private PolyTreeD(PolyTreeD parent, Path64 path) : base(parent)
    {
        _scale = parent._scale;
        Polygon = _scale.ToPathD(path);
    }

    public PathD Polygon { get; }

    public void Reset(DecimalScale scale)
    {
        Clear();
        _scale = scale;
    }

    protected override PolyPath NewChild(Path64 path) => new PolyTreeD(this, path);
}
