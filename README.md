# PolyKerf

Polygon clipping (union, difference, intersection), offsetting and triangulation for .NET.

**Status: early work, nothing to use yet.**

PolyKerf is a C# port of [Clipper2](https://github.com/PolyClipping/Clipper2), whose own C# version is no longer maintained. It is a separate project and is not affiliated with Clipper2 or its authors.

## Differences from Clipper2

Results match those of Clipper2's C++ version 3.0 point for point, as far as the [tests](#tests) reach, except for triangulation and two corrected errors. The names are close to those of its former C# version. These things differ:

**Bad input is refused instead of giving an empty or wrong result**

- A coordinate or a distance that isn't a number, or is too large, throws an `ArgumentOutOfRangeException`. Coordinates, multiplied by 10 to the power of the kept decimals, can go up to 2^61 - 1. That also holds for the results of `InflatePaths` and `Minkowski`.
- If the engine fails, the functions of `Clipper` and `Minkowski`, and `ClipperOffset.Execute`, throw a `ClippingException`.
- `RamerDouglasPeucker` refuses a negative distance.

**Triangulation is not a translation**

Clipper2 3.0 has none. That of version 2.0 reported success but covered the wrong area for 2.2% of 100,000 generated parts with holes, and never ended on some other input. So `Triangulate` has the same signature, but is a constrained Delaunay triangulation of PolyKerf's own:

- A result of `Success` has passed an exact check that the triangles cover the polygons once, apart from the next point.
- Edges may cross by up to two units of the last kept decimal, because the result of `Union` can have such edges after rounding. With 4 decimals that is 0.0002. One of the edges is then led through the end of the other, and slivers that rounding turned inside out are left out.
- Anything deeper gives `PathsIntersect` and no triangles. Call `Union` on the paths first, or once more if they already come from one. That was needed for 2 of 400,000 random unions, and one more `Union` was enough for both.
- Coordinates beyond about 2^58, multiplied by 10 to the power of the kept decimals, are the exception: there the result of `Union` itself can have edges that cross much deeper, as in the original, and `Triangulate` refuses them.

**Thin holes and islands aren't lost**

- The original can fill a triangular hole, or drop a triangular island, that touches the edge around it at a corner, if an edge of the input goes through it, or if rounding has moved another corner of that edge into it. That happened to 172 of 10,000,000 random inputs of crossing polygons with 4 decimals. In a small example the area became 406 instead of 351. PolyKerf keeps such a triangle if more of it is right with it than without it. With more than 50 edges through the triangle it does the same as the original.
- Where two edges run on from the same point, the original can fill a narrow gap that ends between them there. PolyKerf keeps the gap if it is more than two units high, so that rounding can't have made it. Beyond 2^51 the limit grows with the coordinates, as the rounding of crossings does.

**Other behaviour**

- Coordinates come back from their decimals by division, so a point that has no more than the kept decimals comes back unchanged.
- An offset's full circle gets at most 2^20 edges, however small the arc tolerance is.
- `GetBounds` returns an empty rectangle at the origin if there are no points, and passes on a coordinate that isn't a number.

**Left out**

- Open paths in clipping, `PolyTree` results, Z coordinates, `RectClip`, and the delta callback of offsets.

**Kept on purpose**

- `RamerDouglasPeucker` leaves out the point before a repeated one, so a closed path shouldn't repeat its first point at the end.

## Tests

`dotnet test` runs everything. The test inputs in `tests/data` come from Clipper2. Three more checks use random input:

- The results of clipping, offsetting and the other path functions must match those of the original C++ version point for point. Where a union or another clipping operation gives something else, a count with exact integers must show that PolyKerf is right there and the original isn't. This needs the [C++ reference build](tests/oracle/README.md) and is skipped without it.
- Triangles must cover their polygons exactly once. This is proved with integers only, without using the triangulation's own check.
- Areas must match a separate calculation made with [NetTopologySuite](https://github.com/NetTopologySuite/NetTopologySuite) (BSD-3-Clause), which only the tests depend on, as far as rounding can move the edges. That includes an input edge that goes there and back on one line: as in the original, it can come out as a sliver up to about one and a half units wide.

`POLYKERF_RANDOM_SETS` (clipping), `POLYKERF_OFFSET_SETS` (offsetting), `POLYKERF_MINKOWSKI_SETS` (Minkowski sums and differences), `POLYKERF_TRIANGLE_SETS` (triangulation), `POLYKERF_AREA_SETS` (areas) and `POLYKERF_PARTS_SETS` (unions of the differences of convex parts) set how many random inputs are used.

## License

[Boost Software License 1.0](LICENSE), the license of Clipper2. The copyright notices of the original source files are kept in the files derived from them.
