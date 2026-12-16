/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.offset.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;

namespace PolyKerf;

// Offsetting one path. The result still crosses itself, and the final union removes that.
public sealed partial class ClipperOffset
{
    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

    private static PointD GetUnitNormal(Point64 pt1, Point64 pt2)
    {
        if (pt1 == pt2) return default;

        double dx = pt2.X - pt1.X;
        double dy = pt2.Y - pt1.Y;
        double inverseHypot = 1.0 / Hypot(dx, dy);
        dx *= inverseHypot;
        dy *= inverseHypot;
        return new PointD(dy, -dx);
    }

    private static PointD GetAvgUnitVector(PointD vec1, PointD vec2)
    {
        double x = vec1.x + vec2.x;
        double y = vec1.y + vec2.y;
        double h = Hypot(x, y);

        if (h < 0.001) return default;

        double inverseHypot = 1 / h;
        return new PointD(x * inverseHypot, y * inverseHypot);
    }

    private static PointD GetPerpendicD(Point64 pt, PointD norm, double delta) =>
        new(pt.X + norm.x * delta, pt.Y + norm.y * delta);

    private static PointD ReflectPoint(PointD pt, PointD pivot) =>
        new(pivot.x + (pivot.x - pt.x), pivot.y + (pivot.y - pt.y));

    private static double CrossProduct(PointD a, PointD b) => a.y * b.x - b.y * a.x;

    private static double DotProduct(PointD a, PointD b) => a.x * b.x + a.y * b.y;

    // true when every vertex lies on one line, so the path encloses no area
    private static bool IsFlat(Path64 path)
    {
        // neighbours differ, so the first two points give the line
        for (int i = 2; i < path.Count; i++)
            if (Geometry.CrossProductSign(path[0], path[1], path[i]) != 0) return false;

        return true;
    }

    private void BuildNormals(Path64 path)
    {
        _norms.Clear();
        _norms.EnsureCapacity(path.Count);

        for (int i = 0; i < path.Count; i++) _norms.Add(GetUnitNormal(path[i], path[i + 1 == path.Count ? 0 : i + 1]));
    }

    private void Emit(PointD pt) => _pathOut.Add(new Point64(pt));

    private void Emit(double x, double y) => _pathOut.Add(new Point64(x, y));

    private void DoBevel(Path64 path, int j, int k)
    {
        if (j == k)
        {
            double absDelta = Math.Abs(_groupDelta);
            Emit(path[j].X - absDelta * _norms[j].x, path[j].Y - absDelta * _norms[j].y);
            Emit(path[j].X + absDelta * _norms[j].x, path[j].Y + absDelta * _norms[j].y);
        }
        else
        {
            Emit(GetPerpendicD(path[j], _norms[k], _groupDelta));
            Emit(GetPerpendicD(path[j], _norms[j], _groupDelta));
        }
    }

    private void DoSquare(Path64 path, int j, int k)
    {
        PointD vec = j == k
            ? new PointD(_norms[j].y, -_norms[j].x)
            : GetAvgUnitVector(new PointD(-_norms[k].y, _norms[k].x), new PointD(_norms[j].y, -_norms[j].x));
        double absDelta = Math.Abs(_groupDelta);

        // now offset the original vertex delta units along unit vector
        var ptQ = new PointD(path[j].X + absDelta * vec.x, path[j].Y + absDelta * vec.y);

        // get perpendicular vertices
        var pt1 = new PointD(ptQ.x + _groupDelta * vec.y, ptQ.y + _groupDelta * -vec.x);
        var pt2 = new PointD(ptQ.x + _groupDelta * -vec.y, ptQ.y + _groupDelta * vec.x);

        // get 2 vertices along one edge offset
        PointD pt3 = GetPerpendicD(path[k], _norms[k], _groupDelta);
        PointD pt4 = j == k
            ? new PointD(pt3.x + vec.x * _groupDelta, pt3.y + vec.y * _groupDelta)
            : GetPerpendicD(path[j], _norms[k], _groupDelta);

        if (!Geometry.GetLineIntersectPt(pt1, pt2, pt3, pt4, out PointD pt)) pt = ptQ;

        // get the second intersect point through reflection
        if (j == k)
        {
            Emit(ReflectPoint(pt, ptQ));
            Emit(pt);
        }
        else
        {
            Emit(pt);
            Emit(ReflectPoint(pt, ptQ));
        }
    }

    private void DoMiter(Path64 path, int j, int k, double cosA)
    {
        double q = _groupDelta / (cosA + 1);

        // a large miter limit can carry a sharp join's point past what Point64 holds, even with delta in range. The
        // conversion then gives the nearest value it does hold, which Execute refuses.
        Emit(path[j].X + (_norms[k].x + _norms[j].x) * q, path[j].Y + (_norms[k].y + _norms[j].y) * q);
    }

    private void DoRound(Path64 path, int j, int k, double angle)
    {
        int steps = (int)Math.Ceiling(_stepsPerRad * Math.Abs(angle)); // #448, #456
        Point64 pt = path[j];
        double x = _norms[k].x * _groupDelta;
        double y = _norms[k].y * _groupDelta;

        if (j == k) (x, y) = (-x, -y);

        Emit(pt.X + x, pt.Y + y);

        for (int i = 1; i < steps; i++) // ie 1 less than steps
        {
            (x, y) = (x * _stepCos - _stepSin * y, x * _stepSin + y * _stepCos);
            Emit(pt.X + x, pt.Y + y);
        }

        Emit(GetPerpendicD(path[j], _norms[j], _groupDelta));
    }

    private void OffsetPoint(OffsetGroup group, Path64 path, int j, int k)
    {
        // Let A = change in angle where edges join
        // A == 0: ie no change in angle (flat join)
        // A == PI: edges 'spike'
        // sin(A) < 0: right turning
        // cos(A) < 0: change in angle is more than 90 degree
        if (path[j] == path[k]) return;

        double sinA = Math.Clamp(CrossProduct(_norms[j], _norms[k]), -1.0, 1.0);
        double cosA = DotProduct(_norms[j], _norms[k]);

        // A closed path loops at near reversals too, as no join type reliably cancels an over-shrunk tip's inverted copy.
        // There its points give the turn, since at an exact reversal the normals' cross product can take either sign.
        bool isConcave = cosA > -0.999
            ? sinA * _groupDelta < 0
            : group.EndType == EndType.Polygon &&
                Geometry.CrossProductSign(path[k], path[j], path[j + 1 == path.Count ? 0 : j + 1]) * _groupDelta < 0;

        if (isConcave) // test for concavity first (#593)
        {
            // by far the simplest way to construct concave joins, especially those joining very
            // short segments, is to insert 3 points that produce negative regions. These regions
            // will be removed later by the finishing union operation. This is also the best way
            // to ensure that path reversals (ie over-shrunk paths) are removed.
            Emit(GetPerpendicD(path[j], _norms[k], _groupDelta));
            _pathOut.Add(path[j]); // (#405, #873, #916)
            Emit(GetPerpendicD(path[j], _norms[j], _groupDelta));
        }
        else if (cosA > 0.999 && _joinType != JoinType.Round)
        {
            // almost straight - less than 2.5 degree (#424, #482, #526 & #724)
            DoMiter(path, j, k, cosA);
        }
        else
        {
            switch (_joinType)
            {
                // miter unless the angle is sufficiently acute to exceed ML
                case JoinType.Miter when cosA > _tempLim - 1:
                    DoMiter(path, j, k, cosA);
                    break;
                case JoinType.Round:
                    DoRound(path, j, k, Math.Atan2(sinA, cosA));
                    break;
                case JoinType.Bevel:
                    DoBevel(path, j, k);
                    break;
                default:
                    DoSquare(path, j, k);
                    break;
            }
        }
    }

    private void OffsetPolygon(OffsetGroup group, Path64 path)
    {
        int n = path.Count;
        _pathOut = new Path64(n);

        if (group.OuterSign != 0 && _delta < 0 && _delta > -(1L << 44) && n >= 3)
        {
            OffsetPolygonCrossings(group, path);
        }
        else
        {
            for (int j = 0, k = n - 1; j < n; k = j, j++) OffsetPoint(group, path, j, k);
        }

        // a reversed group's outers come out negative, but the solution's outers are always positive
        if (group.IsReversed) _pathOut.Reverse();

        _solution.Add(_pathOut);
    }

    // Before rounding, both incident strips cover a concave join's loop, so dropping it leaves the region unchanged
    // unless another path's offset winds there. The reach sums stop two dropped loops relying on one strip.
    private void OffsetPolygonCrossings(OffsetGroup group, Path64 path)
    {
        int n = path.Count;
        double reachFirst = Reach(path, 0, n - 1);
        double reachK = Reach(path, n - 1, n - 2);
        double reachJ = reachFirst;

        for (int j = 0, k = n - 1; j < n; k = j, j++)
        {
            int next = j + 1 == n ? 0 : j + 1;
            double reachNext = next != 0 ? Reach(path, next, j) : reachFirst;

            if (reachJ > 0 && reachK + reachJ <= Math.Sqrt(Geometry.DistanceSqr(path[k], path[j])) &&
                reachJ + reachNext <= Math.Sqrt(Geometry.DistanceSqr(path[j], path[next])))
            {
                DoMiter(path, j, k, DotProduct(_norms[j], _norms[k]));
            }
            else
            {
                OffsetPoint(group, path, j, k);
            }

            reachK = reachJ;
            reachJ = reachNext;
        }
    }

    // how far each edge must reach past vertex j for its join to become the crossing, 0 if it can't
    private double Reach(Path64 path, int j, int k)
    {
        double sinA = CrossProduct(_norms[j], _norms[k]);
        double cosA = DotProduct(_norms[j], _norms[k]);

        if (sinA * _groupDelta >= 0 || cosA < 0) return 0.0;

        // only where rounding can move a tip across the other offset edge. Rounding the crossing can
        // still leave a sliver about a unit wide where a shape is shrunk past its width.
        if (Math.Abs(_groupDelta) * (1 - cosA) >= 2) return 0.0;

        // beyond this a double can't place the crossing, or the sweep its edges, to within a unit
        double limit = (1L << 52) - 2 * Math.Abs(_groupDelta);
        int next = j + 1 == path.Count ? 0 : j + 1;

        if (!IsWithin(path[k], limit) || !IsWithin(path[j], limit) || !IsWithin(path[next], limit)) return 0.0;

        return Math.Abs(_groupDelta * sinA) + 1.0; // a unit for rounding
    }

    private static bool IsWithin(Point64 pt, double limit) =>
        Math.Abs((double)pt.X) < limit && Math.Abs((double)pt.Y) < limit;

    private void OffsetOpenJoined(OffsetGroup group, Path64 path)
    {
        OffsetPolygon(group, path);
        var reversePath = new Path64(path);
        reversePath.Reverse();

        // rebuild normals
        _norms.Reverse();
        _norms.Add(_norms[0]);
        _norms.RemoveAt(0);

        for (int i = 0; i < _norms.Count; i++) _norms[i] = new PointD(-_norms[i].x, -_norms[i].y);

        OffsetPolygon(group, reversePath);
    }

    private void OffsetOpenPath(OffsetGroup group, Path64 path, EndType endType)
    {
        int highI = path.Count - 1;

        // do the line start cap
        DoCap(path, 0, endType);

        // offset the left side going forward
        for (int j = 1, k = 0; j < highI; k = j, j++) OffsetPoint(group, path, j, k);

        // reverse normals
        for (int i = highI; i > 0; i--) _norms[i] = new PointD(-_norms[i - 1].x, -_norms[i - 1].y);

        _norms[0] = _norms[highI];

        // do the line end cap
        DoCap(path, highI, endType);

        for (int j = highI - 1, k = highI; j > 0; k = j, j--) OffsetPoint(group, path, j, k);

        _solution.Add(_pathOut);
    }

    private void DoCap(Path64 path, int i, EndType endType)
    {
        switch (endType)
        {
            case EndType.Butt:
                DoBevel(path, i, i);
                break;
            case EndType.Round:
                DoRound(path, i, i, Math.PI);
                break;
            default:
                DoSquare(path, i, i);
                break;
        }
    }

    // builds a circle or a square around a single point
    private void OffsetSinglePoint(OffsetGroup group, Point64 pt)
    {
        // a point can only grow, so the caller's delta decides and not the group's orientation
        double radius = group.EndType == EndType.Polygon ? _delta : Math.Abs(_delta);

        if (radius < 1) return;

        if (group.JoinType == JoinType.Round)
        {
            AddCircle(pt, radius);
        }
        else
        {
            long d = (long)Math.Ceiling(radius);
            _pathOut.Add(new Point64(pt.X - d, pt.Y - d));
            _pathOut.Add(new Point64(pt.X + d, pt.Y - d));
            _pathOut.Add(new Point64(pt.X + d, pt.Y + d));
            _pathOut.Add(new Point64(pt.X - d, pt.Y + d));
        }

        _solution.Add(_pathOut);
    }

    private void AddCircle(Point64 center, double radius)
    {
        double steps = Math.Ceiling(_stepsPerRad * 2 * Math.PI); // #617

        // a half unit of accuracy needs this many steps, and one step keeps a tiny radius's single point
        if (steps <= 2) steps = Math.Max(1, Math.Floor(Math.PI * Math.Sqrt(radius)));

        steps = Math.Min(steps, MaxStepsPer360);
        double si = Math.Sin(2 * Math.PI / steps);
        double co = Math.Cos(2 * Math.PI / steps);
        double dx = co, dy = si;
        Emit(center.X + radius, center.Y);

        for (int i = 1; i < steps; i++)
        {
            Emit(center.X + radius * dx, center.Y + radius * dy);
            (dx, dy) = (dx * co - dy * si, dy * co + dx * si);
        }
    }
}
