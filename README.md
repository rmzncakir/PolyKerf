# PolyKerf

[![Coverage](https://coveralls.io/repos/github/rmzncakir/PolyKerf/badge.svg?branch=main)](https://coveralls.io/github/rmzncakir/PolyKerf?branch=main)

Polygon clipping (union, difference, intersection), offsetting and triangulation for .NET.

```
dotnet add package PolyKerf --prerelease
```

Version 1.0.0-preview.2 is a preview: names and signatures may still change before 1.0.0. The [releases](https://github.com/rmzncakir/PolyKerf/releases) list what changed.

PolyKerf is a C# port of [Clipper2](https://github.com/PolyClipping/Clipper2), whose own C# version is no longer maintained. It is a separate project and is not affiliated with Clipper2 or its authors. The algorithms, and most of the code, are Clipper2's, by Angus Johnson and its contributors. PolyKerf translates them, and its tests check input by input that the results equal those of the C++ version.

It targets .NET 10, so a project needs .NET 10 or later to use it. Clipper2's former C# version targeted .NET Standard 2.0 and also ran on .NET Framework, which PolyKerf doesn't.

## Differences from Clipper2

Results match those of Clipper2's C++ version 3.0 point for point, as far as the [tests](#tests) reach, except for triangulation, two corrected errors and some of the cases under [Other behaviour](#other-behaviour). The names are close to those of its former C# version. The cases below are listed so that a project moving from that version knows what changes.

### Bad input

A coordinate or a distance that isn't a number, or is too large, throws an `ArgumentOutOfRangeException`, and so does a value outside its enum, such as `(JoinType)7`. That includes `new Point64(double, double)`, which turned a coordinate that isn't a number into 0. Coordinates, multiplied by 10 to the power of the kept decimals, can go up to 2^61 - 1, and so can the results of `InflatePaths` and `Minkowski`. If the engine fails, the functions of `Clipper` and `Minkowski` and `ClipperOffset.Execute` throw a `ClippingException`. `RamerDouglasPeucker` refuses a negative distance. Clipper2 gives an empty or wrong result in these cases.

### Triangulation

Clipper2 3.0 has none: its authors removed it because it wasn't ready for release. The one in version 2.0 reported success but covered the wrong area for 2.2% of 100,000 generated parts with holes, and never ended on some other input. `Triangulate` keeps its signature, but it is a constrained Delaunay triangulation of PolyKerf's own. Before it returns `Success`, an exact check with integers compares the triangles with the paths. For paths whose edges don't cross and that wind around their inside once, all the same way, which is what `Triangulate` asks for, a result that passes it has every point inside in exactly one triangle and every point outside in none. [docs/triangulation.md](https://github.com/rmzncakir/PolyKerf/blob/main/docs/triangulation.md) shows why. The check is code like the rest: it is tested, but not formally verified. Other paths also get `Success` when the check shows that two of their edges cross, or that they wind around some point twice or the wrong way, and the triangles then cover them as described below. Each triangle has a positive `Area`, whichever way the polygons are wound. The values of `TriangulateResult` start with a capital letter, like those of the other enums: `Success` in place of `success`.

After rounding, the result of `Union` can have edges that cross by up to two units of the last kept decimal, 0.0002 with 4 decimals. `Triangulate` leads one of them through the end of the other and leaves out slivers that rounding turned inside out. Where polygons still overlap or wind the wrong way, it covers that region once, or leaves it out, if every point of it is less than two units from an edge. Anything wider gives `PathsIntersect` and no triangles. Call `Union` on the paths first, or once more if they already come from one. That was needed for 2 of 400,000 random unions, and one more `Union` was enough for both. Beyond about 2^58, after scaling, the result of `Union` itself can cross much deeper, as in the original, and `Triangulate` refuses it.

The two units are measured from the edges as repaired, and a repair can move an edge by up to two units. So a region up to four units from an edge of the input can be covered once or left out. If a repair removes most of the area, what is left decides which way the polygons wind. Each of these happened once in 600,000 random inputs, both beyond 2^60.

### Thin holes and islands

The original can fill a triangular hole, or drop a triangular island, that touches the edge around it at a corner, if an edge of the input goes through it or rounding has moved another corner of that edge into it. That happened to 171 of 10,000,000 random inputs of crossing polygons with 4 decimals. In a small example the area became 406 instead of 351. PolyKerf keeps such a triangle if more of its area belongs there than not. With more than 50 edges through it, it does what the original does.

Far from the origin the same can happen to a larger hole. Past about 10^8, rounding or the original's test for crossings, made with doubles, can turn a corner that touches an edge of the same ring into a crossing, and the hole is then filled. In 1,000,000 random inputs with 4 decimals, scaled so that the coordinates reach 2·10^15, the area changed with the scale in 163 with the original and in none with PolyKerf. Scaled to 2·10^12 it was 10 and none, and to 2·10^8 it was 11 and one, which the original has too. A triangle more than 2^40 across and narrower than 2^20 is left to the original's rule.

Where two edges run on from the same point, the original can fill a narrow gap that ends between them there. PolyKerf keeps the gap if it is more than two units high, which rounding can't make. Beyond 2^51 the limit grows with the coordinates, as the rounding of crossings does.

### Other behaviour

- Coordinates come back from their decimals by division, so a point with no more than the kept decimals comes back unchanged.
- An offset's full circle gets at most 2^20 edges, however small the arc tolerance.
- `GetBounds` returns an empty rectangle at the origin if there are no points, and passes on a coordinate that isn't a number.
- An offset makes a circle around a single point if the join type is `Round`, and a square otherwise, as the C++ version does. Clipper2's former C# version went by the end type.
- The groups of an offset may be wound different ways, and each grows on its own outer side, as in the C++ version. Clipper2's former C# version can lose a group wound the other way: grow the square from 0,0 to 1000,1000 and, as a second group, the clockwise square from 2000,0 to 2100,100 by 10, and it returns only the large square.
- `RamerDouglasPeucker` leaves out the point before a repeated one, as the original does, so a closed path shouldn't repeat its first point at the end.

Ported but not public: open paths in clipping and `PolyTree` results. Not ported: Z coordinates, `RectClip`, the delta callback of offsets, and the small helpers besides `Area`, `GetBounds`, `TranslatePath(s)` and `RamerDouglasPeucker`, such as `PointInPolygon`, `SimplifyPaths` and `Ellipse`.

## Threads

The functions of `Clipper` and `Minkowski` keep nothing between calls and leave their input as it is, so several threads can call them at once, on the same paths too. An instance of `Clipper64`, `ClipperD` or `ClipperOffset` is for one thread at a time.

## Tests

`dotnet test` runs everything. The test inputs in `tests/data` come from Clipper2. Three more checks use random input:

- The results of clipping, offsetting and the other path functions must match those of the original C++ version point for point. Where a union or another clipping operation gives something else, an exact check with integers must show that PolyKerf's result is the right one. This needs the [C++ reference build](https://github.com/rmzncakir/PolyKerf/blob/main/tests/oracle/README.md) and is skipped without it.
- Triangles must cover their polygons exactly once. This is checked exactly, with integers only, by a check written apart from the one in the library.
- Areas must match a separate calculation made with [NetTopologySuite](https://github.com/NetTopologySuite/NetTopologySuite) (BSD-3-Clause), which only the tests depend on, as far as rounding can move the edges. That includes an input edge that goes there and back on one line: as in the original, it can come out as a sliver up to about one and a half units wide. In 5,000,000 random inputs with 4 decimals and 5,000,000 on a grid of whole units, no area was off by more.

`POLYKERF_RANDOM_SETS` (clipping), `POLYKERF_OFFSET_SETS` (offsetting), `POLYKERF_MINKOWSKI_SETS` (Minkowski sums and differences), `POLYKERF_TRIANGLE_SETS` (triangulation), `POLYKERF_AREA_SETS` (areas) and `POLYKERF_PARTS_SETS` (unions of the differences of convex parts) set how many random inputs are used.

## Speed

`bench/PolyKerf.Benchmarks` compares PolyKerf with the former C# version of Clipper2, 2.0.0, using [BenchmarkDotNet](https://github.com/dotnet/BenchmarkDotNet). Run it with `dotnet run -c Release --project bench/PolyKerf.Benchmarks -- --filter "*"`. It compares with that version because it is the one .NET projects could use. Clipper2's C++ version was as fast or faster in the four cases where the two were timed, up to about twice as fast, as in the one under [Many overlapping polygons](#many-overlapping-polygons). On an Intel Core i7-13620H with .NET 10.0.15, the mean times were:

| Case | Clipper2 2.0.0 | PolyKerf |
| --- | --- | --- |
| Minkowski difference of two gears of 50 points | 86.5 ms | 43.8 ms |
| Offset of 1,891 points in two groups by 2^42 | 1.86 s | 0.77 s |
| Offset of a gear of 200 points with four holes of 16 | 825 µs | 389 µs |
| Triangulation of the same gear | 190 µs | 103 µs |

The time of the triangulation includes the check of its result, about a tenth of it for this gear. The two offsets of 1,891 points don't give the same result, for the reasons under [Other behaviour](#other-behaviour). In the other cases the benchmark checks that both cover the same region.

### Many overlapping polygons

`Union` takes all edges through one sweep, and the edges that end up inside the result are tested against each other too. When many polygons overlap a lot, such as the differences of the convex parts of two shapes taken in pairs, that's most of them. Uniting them in small groups first, then the results in pairs, leaves far fewer edges for each step. For 4,900 convex polygons of 8 points on average, one call took 2.05 s, and 1.67 s with the C++ version. In steps it took 12 ms:

```csharp
static Paths64 UnionInSteps(Paths64 paths)
{
    List<Paths64> parts = paths.Chunk(4).Select(group => Clipper.Union(new Paths64(group), FillRule.NonZero)).ToList();

    while (parts.Count > 1)
    {
        var next = new List<Paths64>();

        for (int i = 0; i < parts.Count; i += 2)
            next.Add(i + 1 < parts.Count ? Clipper.Union(parts[i], parts[i + 1], FillRule.NonZero) : parts[i]);

        parts = next;
    }

    return parts.Count > 0 ? parts[0] : [];
}
```

This covers the same region as one call if each path is a polygon that doesn't cross itself and has a positive `Area`. A path wound the other way can cancel another in one call but not in steps. Each step rounds its result, so the points can differ slightly from those of one call.

## License

[Boost Software License 1.0](https://github.com/rmzncakir/PolyKerf/blob/main/LICENSE), the license of Clipper2. The copyright notices of the original source files are kept in the files derived from them.

The library has no dependencies. The tests use xunit.v3 (Apache-2.0), NetTopologySuite (BSD-3-Clause) and coverlet (MIT), and the benchmarks use BenchmarkDotNet (MIT) and the Clipper2 package 2.0.0 (Boost Software License 1.0).
