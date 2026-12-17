# PolyKerf

Polygon clipping (union, difference, intersection), offsetting and triangulation for .NET.

**Status: early work, nothing to use yet.**

PolyKerf is a C# port of [Clipper2](https://github.com/PolyClipping/Clipper2), whose own C# version is no longer maintained. It is a separate project and is not affiliated with Clipper2 or its authors.

## Differences from Clipper2

Results match those of Clipper2's C++ version 3.0 point for point, as far as the [tests](#tests) reach, except for triangulation and two corrected errors. The names are close to those of its former C# version.

### Bad input

A coordinate or a distance that isn't a number, or is too large, throws an `ArgumentOutOfRangeException`, and so does a value outside its enum, such as `(JoinType)7`. That includes `new Point64(double, double)`, which turned a coordinate that isn't a number into 0. Coordinates, multiplied by 10 to the power of the kept decimals, can go up to 2^61 - 1, and so can the results of `InflatePaths` and `Minkowski`. If the engine fails, the functions of `Clipper` and `Minkowski` and `ClipperOffset.Execute` throw a `ClippingException`. `RamerDouglasPeucker` refuses a negative distance. Clipper2 gives an empty or wrong result in these cases.

### Triangulation

Clipper2 3.0 has none. The one in version 2.0 reported success but covered the wrong area for 2.2% of 100,000 generated parts with holes, and never ended on some other input. `Triangulate` keeps its signature, but it is a constrained Delaunay triangulation of PolyKerf's own. A result of `Success` has passed an exact check that the triangles cover the polygons once.

After rounding, the result of `Union` can have edges that cross by up to two units of the last kept decimal, 0.0002 with 4 decimals. `Triangulate` leads one of them through the end of the other and leaves out slivers that rounding turned inside out. Deeper crossings give `PathsIntersect` and no triangles. Call `Union` on the paths first, or once more if they already come from one. That was needed for 2 of 400,000 random unions, and one more `Union` was enough for both. Beyond about 2^58, after scaling, the result of `Union` itself can cross much deeper, as in the original, and `Triangulate` refuses it.

### Thin holes and islands

The original can fill a triangular hole, or drop a triangular island, that touches the edge around it at a corner, if an edge of the input goes through it or rounding has moved another corner of that edge into it. That happened to 172 of 10,000,000 random inputs of crossing polygons with 4 decimals. In a small example the area became 406 instead of 351. PolyKerf keeps such a triangle if more of its area belongs there than not. With more than 50 edges through it, it does what the original does.

Where two edges run on from the same point, the original can fill a narrow gap that ends between them there. PolyKerf keeps the gap if it is more than two units high, which rounding can't make. Beyond 2^51 the limit grows with the coordinates, as the rounding of crossings does.

### Other behaviour

- Coordinates come back from their decimals by division, so a point with no more than the kept decimals comes back unchanged.
- An offset's full circle gets at most 2^20 edges, however small the arc tolerance.
- `GetBounds` returns an empty rectangle at the origin if there are no points, and passes on a coordinate that isn't a number.
- An offset makes a circle around a single point if the join type is `Round`, and a square otherwise, as the C++ version does. Clipper2's former C# version went by the end type.
- The groups of an offset may be wound different ways, and each grows on its own outer side, as in the C++ version. Clipper2's former C# version can lose a group wound the other way: grow the square from 0,0 to 1000,1000 and, as a second group, the clockwise square from 2000,0 to 2100,100 by 10, and it returns only the large square.
- `RamerDouglasPeucker` leaves out the point before a repeated one, as the original does, so a closed path shouldn't repeat its first point at the end.

Not ported: open paths in clipping, `PolyTree` results, Z coordinates, `RectClip`, the delta callback of offsets, and the small helpers besides `Area`, `GetBounds`, `TranslatePath(s)` and `RamerDouglasPeucker`, such as `PointInPolygon`, `SimplifyPaths` and `Ellipse`.

## Tests

`dotnet test` runs everything. The test inputs in `tests/data` come from Clipper2. Three more checks use random input:

- The results of clipping, offsetting and the other path functions must match those of the original C++ version point for point. Where a union or another clipping operation gives something else, an exact check with integers must show that PolyKerf's result is the right one. This needs the [C++ reference build](tests/oracle/README.md) and is skipped without it.
- Triangles must cover their polygons exactly once. This is proved with integers only, without using the triangulation's own check.
- Areas must match a separate calculation made with [NetTopologySuite](https://github.com/NetTopologySuite/NetTopologySuite) (BSD-3-Clause), which only the tests depend on, as far as rounding can move the edges. That includes an input edge that goes there and back on one line: as in the original, it can come out as a sliver up to about one and a half units wide. In 5,000,000 random inputs with 4 decimals and 5,000,000 on a grid of whole units, no area was off by more.

`POLYKERF_RANDOM_SETS` (clipping), `POLYKERF_OFFSET_SETS` (offsetting), `POLYKERF_MINKOWSKI_SETS` (Minkowski sums and differences), `POLYKERF_TRIANGLE_SETS` (triangulation), `POLYKERF_AREA_SETS` (areas) and `POLYKERF_PARTS_SETS` (unions of the differences of convex parts) set how many random inputs are used.

## License

[Boost Software License 1.0](LICENSE), the license of Clipper2. The copyright notices of the original source files are kept in the files derived from them.
